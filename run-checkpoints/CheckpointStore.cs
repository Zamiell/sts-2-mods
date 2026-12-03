using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RunCheckpoints;

internal sealed record RunIdentity(long StartTime, string Seed, string Character)
{
    public string Key => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes($"{StartTime}\n{Seed}\n{Character}")));

    public static RunIdentity FromJson(JsonElement root) => new(
        root.GetProperty("start_time").GetInt64(),
        root.GetProperty("rng").GetProperty("seed").GetString()
            ?? throw new InvalidDataException("Save has no seed."),
        root.GetProperty("players")[0].GetProperty("character_id").GetString()
            ?? throw new InvalidDataException("Save has no character."));
}

internal sealed record CheckpointInfo(
    string Path, RunIdentity Run, string Fingerprint, DateTime SavedUtc, string? Parent, string? Label,
    bool Unlinked = false, CheckpointSummary? Summary = null);

/// <summary>Picker row data cached in the sidecar so listing does not deserialize every save.</summary>
internal sealed record CheckpointSummary(int Version, string Location, int Hp, int MaxHp, int Gold);

/// <summary>
/// Sidecar metadata. Unlinked marks v1.0 archives that had no ancestry; Fingerprint and Summary are caches.
/// </summary>
internal sealed record CheckpointLink(string? Parent, string? Label, string? Fingerprint = null,
    bool Unlinked = false, CheckpointSummary? Summary = null);
internal sealed record RewindJournal(string? Head = null, string? LastLoaded = null,
    bool ProtectSave = false, string? LoadedStateFingerprint = null);

internal sealed class CheckpointStore(string directory)
{
    public string DirectoryPath { get; } = Path.GetFullPath(directory);

    public static string DirectoryForSave(string source) => Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(source)!, "..", "run-checkpoints", Path.GetFileNameWithoutExtension(source)));

    public static RunIdentity Identify(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        return RunIdentity.FromJson(document.RootElement);
    }

    public static string Fingerprint(byte[] bytes)
    {
        var root = JsonNode.Parse(bytes) as JsonObject
            ?? throw new InvalidDataException("Checkpoint must contain a JSON object.");
        // Loading and wall-clock time do not make a new rewind destination.
        foreach (var name in new[] { "save_time", "run_time", "num_reloads" })
        {
            root.Remove(name);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(root))));
    }

    private static string Canonical(JsonNode? node) => node switch
    {
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => JsonSerializer.Serialize(pair.Key) + ":" + Canonical(pair.Value))) + "}",
        JsonArray array => "[" + string.Join(",", array.Select(Canonical)) + "]",
        _ => node?.ToJsonString() ?? "null"
    };

    /// <summary>Checkpoints of runs other than the most recent ones are deleted during maintenance.</summary>
    public const int KeptRuns = 10;
    private static readonly object MaintenanceLock = new();

    // A short prefix keeps Windows paths under MAX_PATH; ReadVerified still checks the full identity.
    public string RunDirectory(RunIdentity run) => Path.Combine(DirectoryPath, run.Key[..16]);

    /// <summary>Resolves a journal or sidecar file name, including archives not yet migrated.</summary>
    public string PathFor(RunIdentity run, string filename)
    {
        var path = Path.Combine(RunDirectory(run), filename);
        var legacy = Path.Combine(DirectoryPath, filename);
        return !File.Exists(path) && File.Exists(legacy) ? legacy : path;
    }

    public string Write(byte[] bytes, string? label = null)
    {
        var run = Identify(bytes);
        var journal = ReadJournal(run);
        var filename = $"{DateTime.UtcNow:yyyyMMdd'T'HHmmss.fffffff'Z'}-{Guid.NewGuid():N}.save";
        var destination = Path.Combine(RunDirectory(run), filename);
        AtomicWrite(destination, bytes);
        // The fingerprint is filled in lazily by List, keeping game saves fast.
        WriteJson(destination + ".json", new CheckpointLink(journal.Head, label));
        WriteJournal(run, journal with { Head = filename });
        return destination;
    }

    /// <summary>Lists one run's checkpoints, newest first, reading only sidecars once they are cached.</summary>
    public IReadOnlyList<CheckpointInfo> List(RunIdentity run, Action<string, Exception> onError)
    {
        var directory = RunDirectory(run);
        if (!Directory.Exists(directory))
        {
            return [];
        }
        var result = new List<CheckpointInfo>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.save"))
        {
            try
            {
                var link = ReadLink(path);
                if (link?.Fingerprint == null)
                {
                    var bytes = File.ReadAllBytes(path);
                    if (Identify(bytes) != run)
                    {
                        throw new InvalidDataException("Checkpoint belongs to a different run.");
                    }
                    link = (link ?? new CheckpointLink(null, null, Unlinked: true)) with { Fingerprint = Fingerprint(bytes) };
                    TryWriteLink(path, link);
                }
                result.Add(new(path, run, link.Fingerprint!, File.GetLastWriteTimeUtc(path),
                    link.Parent, link.Label, link.Unlinked, link.Summary));
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                onError(path, exception);
            }
        }
        return result.OrderByDescending(item => item.SavedUtc)
            .ThenByDescending(item => item.Path, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Caches picker data; failure only means it is recomputed next time.</summary>
    public void SaveSummary(CheckpointInfo checkpoint, CheckpointSummary summary)
    {
        try
        {
            var link = ReadLink(checkpoint.Path)
                ?? new CheckpointLink(null, null, checkpoint.Fingerprint, Unlinked: true);
            TryWriteLink(checkpoint.Path, link with { Summary = summary });
        }
        catch (Exception exception) when (IsFileError(exception))
        {
        }
    }

    /// <summary>Migrates flat v1 archives into per-run folders, then prunes old runs.</summary>
    public void Maintain(IEnumerable<RunIdentity> keep, Action<string, Exception> onError)
    {
        lock (MaintenanceLock)
        {
            if (!Directory.Exists(DirectoryPath))
            {
                return;
            }
            Migrate(onError);
            Prune(keep, onError);
        }
    }

    private void Migrate(Action<string, Exception> onError)
    {
        foreach (var path in Directory.EnumerateFiles(DirectoryPath, "*.save").ToArray())
        {
            try
            {
                var run = Identify(File.ReadAllBytes(path));
                var link = ReadLink(path) ?? new CheckpointLink(null, null, Unlinked: true);
                var destination = Path.Combine(RunDirectory(run), Path.GetFileName(path));
                // Sidecar first: an interrupted move leaves at most an orphan sidecar, never lost ancestry.
                WriteJson(destination + ".json", link);
                File.Move(path, destination);
                File.Delete(path + ".json");
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                onError(path, exception);
                if (exception is not (IOException or UnauthorizedAccessException))
                {
                    // Set corrupt files aside so they are reported once, not on every picker open.
                    TryQuarantine(path);
                }
            }
        }
        foreach (var sidecar in Directory.EnumerateFiles(DirectoryPath, "*.save.json").ToArray())
        {
            if (!File.Exists(sidecar[..^".json".Length]))
            {
                File.Delete(sidecar);
            }
        }
    }

    private void TryQuarantine(string path)
    {
        try
        {
            var destination = Path.Combine(DirectoryPath, "unreadable", Path.GetFileName(path));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Move(path, destination);
            if (File.Exists(path + ".json"))
            {
                File.Move(path + ".json", destination + ".json");
            }
        }
        catch (Exception exception) when (IsFileError(exception))
        {
        }
    }

    private void Prune(IEnumerable<RunIdentity> keep, Action<string, Exception> onError)
    {
        var kept = keep.Select(RunDirectory).ToHashSet(StringComparer.Ordinal);
        var runs = Directory.EnumerateDirectories(DirectoryPath)
            .Where(directory => IsRunDirectoryName(Path.GetFileName(directory)))
            .Select(directory => (Path: directory, Newest: Directory.EnumerateFiles(directory, "*.save")
                .Select(File.GetLastWriteTimeUtc).DefaultIfEmpty(Directory.GetLastWriteTimeUtc(directory)).Max()))
            .OrderByDescending(run => run.Newest)
            .Skip(KeptRuns);
        foreach (var (directory, _) in runs)
        {
            if (kept.Contains(directory))
            {
                continue;
            }
            try
            {
                var journals = Directory.Exists(StateDirectory)
                    ? Directory.GetFiles(StateDirectory, Path.GetFileName(directory) + "*.json") : [];
                // A restored save that survived its run's end must keep its checkpoints.
                if (journals.Any(journal => JsonSerializer.Deserialize<RewindJournal>(File.ReadAllText(journal))?.ProtectSave == true))
                {
                    continue;
                }
                Directory.Delete(directory, recursive: true);
                foreach (var journal in journals)
                {
                    File.Delete(journal);
                }
            }
            catch (Exception exception) when (IsFileError(exception))
            {
                onError(directory, exception);
            }
        }
    }

    private static bool IsRunDirectoryName(string name) =>
        name.Length == 16 && name.All(char.IsAsciiHexDigitUpper);

    private static CheckpointLink? ReadLink(string path) => File.Exists(path + ".json")
        ? JsonSerializer.Deserialize<CheckpointLink>(File.ReadAllText(path + ".json"))
            ?? throw new InvalidDataException("Empty checkpoint metadata.")
        : null;

    private static void TryWriteLink(string path, CheckpointLink link)
    {
        try
        {
            WriteJson(path + ".json", link);
        }
        catch (Exception exception) when (IsFileError(exception))
        {
            // Only a cache: the next listing recomputes it.
        }
    }

    public CheckpointInfo? Previous(IReadOnlyList<CheckpointInfo> checkpoints, RunIdentity run, string currentFingerprint)
    {
        var journal = ReadJournal(run);
        var head = journal.Head;
        if (journal.LoadedStateFingerprint == currentFingerprint && journal.LastLoaded != null)
        {
            currentFingerprint = checkpoints.FirstOrDefault(item =>
                Path.GetFileName(item.Path) == journal.LastLoaded)?.Fingerprint ?? currentFingerprint;
        }
        var current = head == null ? checkpoints.FirstOrDefault()
            : checkpoints.FirstOrDefault(item => Path.GetFileName(item.Path) == head);
        var visited = new HashSet<string>();
        while (current != null && visited.Add(current.Path))
        {
            if (current.Fingerprint != currentFingerprint)
            {
                return current;
            }
            if (current.Parent != null)
            {
                current = checkpoints.FirstOrDefault(item => Path.GetFileName(item.Path) == current.Parent);
            }
            else
            {
                // Archives from v1.0 have no parent metadata.
                current = !current.Unlinked ? null
                    : checkpoints.SkipWhile(item => item != current).Skip(1).FirstOrDefault();
            }
        }
        return null;
    }

    public RewindJournal ReadJournal(RunIdentity run)
    {
        var path = JournalPath(run);
        return File.Exists(path)
            ? JsonSerializer.Deserialize<RewindJournal>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Empty rewind journal.")
            : new();
    }

    public void WriteJournal(RunIdentity run, RewindJournal journal) => WriteJson(JournalPath(run), journal);

    public void MarkLoaded(CheckpointInfo checkpoint) => WriteJournal(checkpoint.Run,
        new(Path.GetFileName(checkpoint.Path), Path.GetFileName(checkpoint.Path), ProtectSave: true));

    public byte[] ReadVerified(CheckpointInfo checkpoint)
    {
        if (Path.GetDirectoryName(Path.GetFullPath(checkpoint.Path)) != RunDirectory(checkpoint.Run))
        {
            throw new InvalidDataException("Checkpoint is outside this profile's archive.");
        }
        var bytes = File.ReadAllBytes(checkpoint.Path);
        if (Identify(bytes) != checkpoint.Run || Fingerprint(bytes) != checkpoint.Fingerprint)
        {
            throw new InvalidDataException("Checkpoint changed after the picker was opened. Open it again.");
        }
        return bytes;
    }

    private string StateDirectory => Path.Combine(DirectoryPath, "state");

    private string JournalPath(RunIdentity run) => Path.Combine(StateDirectory, run.Key + ".json");

    internal static bool IsFileError(Exception exception) => exception is IOException
        or UnauthorizedAccessException or JsonException or InvalidOperationException
        or KeyNotFoundException or IndexOutOfRangeException or FormatException;

    private static void WriteJson<T>(string path, T value) => AtomicWrite(path, JsonSerializer.SerializeToUtf8Bytes(value));

    internal static void AtomicWrite(string destination, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
