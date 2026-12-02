using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length != 2)
{
    throw new ArgumentException("Usage: Compatibility <game-data-directory> <VisibleEraser.dll>");
}

var gameData = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(gameData, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};

var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var preview = mod.GetType("VisibleEraser.EraserPreview", throwOnError: true)!;
RuntimeHelpers.RunClassConstructor(preview.TypeHandle);

var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "0Harmony.dll"));
var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony", throwOnError: true)!;
var harmony = Activator.CreateInstance(harmonyType, "visible-eraser.compatibility-check")!;
harmonyType.GetMethod("PatchAll", [typeof(Assembly)])!.Invoke(harmony, [mod]);
var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "sts2.dll"));
var drawings = game.GetType("MegaCrit.Sts2.Core.Nodes.Screens.Map.NMapDrawings", throwOnError: true)!;
foreach (var methodName in new[] { "CreateLineForPlayer", "_Ready" })
{
    var method = drawings.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)!;
    if (harmonyType.GetMethod("GetPatchInfo")!.Invoke(null, [method]) == null)
    {
        throw new InvalidOperationException($"Harmony did not patch NMapDrawings.{methodName}.");
    }
}
Console.WriteLine("PASS: Private bindings and eraser patches work against the installed game.");
