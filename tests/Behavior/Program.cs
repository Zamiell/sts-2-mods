using System.Text;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Saves;
using RunCheckpoints;

new Harmony("run-checkpoints.behavior").PatchAll(typeof(CheckpointArchive).Assembly);
var root = Directory.CreateTempSubdirectory("run-checkpoints-tests-").FullName;
try
{
    var profile = Path.Combine(root, "profile1");
    var store = new GodotFileIo(Path.Combine(profile, "saves"));
    var archive = Path.Combine(profile, "run-checkpoints", "current_run");
    byte[] first = Encoding.UTF8.GetBytes(Save("FIRST"));
    store.WriteFile("current_run.save", first);
    Assert(Files(archive).Length == 1, "Sync save missing");
    Assert(File.ReadAllBytes(Files(archive).Single()).SequenceEqual(first), "Save bytes changed");
    store.WriteFile("current_run.save", first);
    Assert(Files(archive).Length == 2, "Repeated save overwrote a checkpoint");
    store.WriteFile("current_run.save", Save("STRING"));
    Assert(Files(archive).Length == 3, "String overload archived more than once");

    foreach (var name in new[] { "progress.save", "settings.save", "current_run.save.backup", "current_run.save.tmp", "123.run" })
    {
        store.WriteFile(name, first);
        await store.WriteFileAsync(name, first);
    }
    Assert(Files(archive).Length == 3, "Non-run saves were archived");

    var completion = new TaskCompletionSource();
    store.PendingWrite = completion.Task;
    var write = store.WriteFileAsync("current_run.save", Save("ASYNC"));
    Assert(!write.IsCompleted && Files(archive).Length == 3, "Async checkpoint written too early");
    completion.SetResult();
    await write;
    Assert(Files(archive).Length == 4, "Async checkpoint missing");

    store.FailSyncWrite = true;
    try
    {
        store.WriteFile("current_run.save", first);
        throw new Exception("Original sync failure was swallowed");
    }
    catch (IOException) { }
    store.FailSyncWrite = false;
    store.PendingWrite = Task.FromException(new IOException("Simulated async failure"));
    try
    {
        await store.WriteFileAsync("current_run.save", first);
        throw new Exception("Original async failure was swallowed");
    }
    catch (IOException) { }
    store.PendingWrite = Task.FromCanceled(new CancellationToken(canceled: true));
    try
    {
        await store.WriteFileAsync("current_run.save", first);
        throw new Exception("Original cancellation was swallowed");
    }
    catch (OperationCanceledException) { }
    Assert(Files(archive).Length == 4, "Failed/cancelled save created a checkpoint");

    // Completing a later save first must not replace the earlier write's snapshot.
    var older = new TaskCompletionSource();
    store.PendingWrite = older.Task;
    var olderWrite = store.WriteFileAsync("current_run.save", Save("OLDER"));
    store.PendingWrite = Task.CompletedTask;
    await store.WriteFileAsync("current_run.save", Save("NEWER"));
    older.SetResult();
    await olderWrite;
    var contents = Files(archive).Select(File.ReadAllText).ToArray();
    Assert(contents.Contains(Save("OLDER")) && contents.Contains(Save("NEWER")),
        "Overlapping writes lost their individual payloads");

    await store.WriteFileAsync("current_run_mp.save", first);
    Assert(Files(Path.Combine(profile, "run-checkpoints", "current_run_mp")).Length == 1,
        "Multiplayer save was not isolated");
    var secondProfile = Path.Combine(root, "profile2");
    var otherStore = new GodotFileIo(Path.Combine(secondProfile, "saves"));
    otherStore.WriteFile("current_run.save", first);
    Assert(Files(Path.Combine(secondProfile, "run-checkpoints", "current_run")).Length == 1,
        "Profile saves were mixed");

    var blocked = Path.Combine(root, "blocked-profile");
    Directory.CreateDirectory(blocked);
    File.WriteAllText(Path.Combine(blocked, "run-checkpoints"), "not a directory");
    var blockedStore = new GodotFileIo(Path.Combine(blocked, "saves"));
    blockedStore.WriteFile("current_run.save", first);
    await blockedStore.WriteFileAsync("current_run.save", first);
    Assert(Log.Errors.Count == 2 && blockedStore.LastWrite == first,
        "Archive failures must be logged without failing game saves");
    CheckCatalog(Path.Combine(root, "catalog"));
    CheckMaintenance(Path.Combine(root, "maintenance"));
    Assert(!Directory.EnumerateFiles(root, "*.tmp", SearchOption.AllDirectories).Any(),
        "Temporary checkpoint files leaked");
    Console.WriteLine("PASS: Exact bytes, sync/async writes, isolation, overlap, filtering, and failure handling.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static string[] Files(string directory) => Directory.Exists(directory)
    ? Directory.GetFiles(directory, "*.save", SearchOption.AllDirectories)
    : [];

static string Save(string seed, int hp = 70, long start = 123) =>
    $$"""{"start_time":{{start}},"rng":{"seed":"{{seed}}"},"players":[{"character_id":"CHARACTER.SILENT","current_hp":{{hp}}}]}""";

static void CheckCatalog(string directory)
{
    var store = new CheckpointStore(directory);
    byte[] Bytes(int hp) => Encoding.UTF8.GetBytes(Save("BRANCH", hp));
    var identity = CheckpointStore.Identify(Bytes(70));
    IReadOnlyList<CheckpointInfo> List() => store.List(identity, (_, error) => throw error);
    var first = store.Write(Bytes(70));
    var second = store.Write(Bytes(50));
    var abandonedFuture = store.Write(Bytes(30));
    var checkpoints = List();
    Assert(checkpoints.Count == 3 && checkpoints[0].Path == abandonedFuture, "Catalog is not newest first");
    var previous = store.Previous(checkpoints, identity, CheckpointStore.Fingerprint(Bytes(30)));
    Assert(previous?.Path == second, "Quick rewind did not skip current state");
    store.Write(Encoding.UTF8.GetBytes(Save("BRANCH", 70, start: 456)));
    Assert(List().Count == 3, "Runs sharing a seed were mixed");
    var selected = checkpoints.Single(item => item.Path == second);
    store.Write(Bytes(30), "Before rewind");
    store.MarkLoaded(selected);
    var reloaded = store.Write(Bytes(50));
    var journal = store.ReadJournal(identity);
    store.WriteJournal(identity, journal with { LoadedStateFingerprint = "live-after-load" });
    previous = store.Previous(List(), identity, "live-after-load");
    Assert(previous?.Path == first, "Quick rewind followed abandoned future or reload duplicate");
    Assert(List().Any(item => item.Path == abandonedFuture), "Rewind deleted the abandoned future");
    Assert(store.ReadJournal(identity).LastLoaded == Path.GetFileName(second), "Loaded marker was lost on save");
    Assert(store.ReadJournal(identity).Head == Path.GetFileName(reloaded), "Branch head did not advance");
    Assert(store.ReadJournal(identity).ProtectSave, "History cleanup protection was lost");
    Assert(List().Any(item => item.Label == "Before rewind"), "Before-rewind backup is not labeled");
    Assert(store.ReadVerified(selected).SequenceEqual(Bytes(50)), "Read changed original bytes");
    File.WriteAllBytes(second, Bytes(49));
    try
    {
        store.ReadVerified(selected);
        throw new Exception("Changed checkpoint accepted");
    }
    catch (InvalidDataException) { }
    var malformed = Path.Combine(store.RunDirectory(identity), "broken.save");
    File.WriteAllText(malformed, "{broken");
    var errors = 0;
    store.List(identity, (_, _) => errors++);
    Assert(errors == 1, "Corrupt checkpoint was not explicitly reported");
    var reordered = Encoding.UTF8.GetBytes(
        """{"num_reloads":9,"save_time":42,"run_time":55,"players":[{"current_hp":70,"character_id":"CHARACTER.SILENT"}],"rng":{"seed":"BRANCH"},"start_time":123}""");
    Assert(CheckpointStore.Fingerprint(Bytes(70)) == CheckpointStore.Fingerprint(reordered),
        "Time/reload counters or property ordering created a fake rewind destination");
}

static void CheckMaintenance(string directory)
{
    // A flat v1 archive: two runs, one checkpoint without a sidecar, one with ancestry.
    Directory.CreateDirectory(directory);
    byte[] Bytes(int hp, long start = 1) => Encoding.UTF8.GetBytes(Save("MIGRATE", hp, start));
    File.WriteAllBytes(Path.Combine(directory, "20240101T000000.0000000Z-a.save"), Bytes(70));
    File.SetLastWriteTimeUtc(Path.Combine(directory, "20240101T000000.0000000Z-a.save"), new DateTime(2024, 1, 1));
    File.WriteAllBytes(Path.Combine(directory, "20240101T000001.0000000Z-b.save"), Bytes(60));
    File.SetLastWriteTimeUtc(Path.Combine(directory, "20240101T000001.0000000Z-b.save"), new DateTime(2024, 1, 2));
    File.WriteAllText(Path.Combine(directory, "20240101T000001.0000000Z-b.save.json"),
        """{"Parent":"20240101T000000.0000000Z-a.save","Label":"Before rewind"}""");
    File.WriteAllBytes(Path.Combine(directory, "20240101T000002.0000000Z-c.save"), Bytes(50, start: 2));
    File.SetLastWriteTimeUtc(Path.Combine(directory, "20240101T000002.0000000Z-c.save"), new DateTime(2024, 1, 3));
    File.WriteAllText(Path.Combine(directory, "orphan.save.json"), "{}");
    File.WriteAllText(Path.Combine(directory, "corrupt.save"), "{broken");
    var store = new CheckpointStore(directory);
    var run = CheckpointStore.Identify(Bytes(70));
    var other = CheckpointStore.Identify(Bytes(50, start: 2));
    var errors = new List<string>();
    store.Maintain([run], (path, _) => errors.Add(Path.GetFileName(path)));
    Assert(errors.SequenceEqual(["corrupt.save"]), "Migration did not report exactly the corrupt file");
    Assert(!File.Exists(Path.Combine(directory, "orphan.save.json")), "Orphan sidecar was kept");
    Assert(Directory.GetFiles(directory, "*.save").Length == 0, "Readable checkpoints were not migrated");
    Assert(File.Exists(Path.Combine(directory, "unreadable", "corrupt.save")), "Corrupt checkpoint was not set aside");
    var listed = store.List(run, (_, error) => throw error);
    Assert(listed.Count == 2 && listed[0].Label == "Before rewind" && listed[0].Parent != null && !listed[0].Unlinked,
        "Migration lost sidecar ancestry");
    Assert(listed[1].Unlinked && listed[1].SavedUtc == new DateTime(2024, 1, 1), "Legacy checkpoint lost order or mtime");
    Assert(store.List(other, (_, error) => throw error).Count == 1, "Second run was not migrated separately");
    Assert(store.Previous(listed, run, CheckpointStore.Fingerprint(Bytes(60)))?.Path == listed[1].Path,
        "Quick rewind broke after migration");

    // Listing caches fingerprints, so later listings do not need the save bytes.
    File.WriteAllBytes(listed[1].Path, Bytes(10));
    File.SetLastWriteTimeUtc(listed[1].Path, listed[1].SavedUtc);
    Assert(store.List(run, (_, error) => throw error)[1].Fingerprint == listed[1].Fingerprint,
        "Fingerprint was not cached");
    store.SaveSummary(listed[1], new CheckpointSummary(1, "Somewhere", 10, 80, 99));
    Assert(store.List(run, (_, error) => throw error)[1].Summary?.Location == "Somewhere", "Summary was not cached");
    try
    {
        store.ReadVerified(listed[1]);
        throw new Exception("Cached fingerprint bypassed verification");
    }
    catch (InvalidDataException) { }

    // Pruning keeps the newest runs, the requested run, and protected runs.
    var runs = Enumerable.Range(10, CheckpointStore.KeptRuns + 3).Select(start =>
    {
        var path = store.Write(Bytes(70, start));
        File.SetLastWriteTimeUtc(path, new DateTime(2025, 1, 1).AddDays(start));
        return CheckpointStore.Identify(Bytes(70, start));
    }).ToArray();
    store.WriteJournal(runs[1], store.ReadJournal(runs[1]) with { ProtectSave = true });
    store.Maintain([run], (path, error) => throw error);
    bool Exists(RunIdentity identity) => Directory.Exists(store.RunDirectory(identity));
    Assert(Exists(run) && Exists(runs[1]) && !Exists(other) && !Exists(runs[0]) && !Exists(runs[2]),
        "Pruning kept or removed the wrong runs");
    Assert(runs[3..].All(Exists), "Pruning removed a recent run");
    Assert(store.ReadJournal(runs[0]).Head == null && store.ReadJournal(runs[1]).Head != null,
        "Pruning did not clean up journals correctly");
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new Exception(message);
    }
}
