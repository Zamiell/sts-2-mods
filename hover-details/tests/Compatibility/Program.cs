using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length != 2)
{
    throw new ArgumentException("Usage: Compatibility <game-data-directory> <HoverDetails.dll>");
}

var gameData = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(gameData, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};

var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
foreach (var typeName in new[] { "HoverDetails.WeakPreviewCalculator", "HoverDetails.WeakTooltip" })
{
    RuntimeHelpers.RunClassConstructor(mod.GetType(typeName, throwOnError: true)!.TypeHandle);
}

var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "0Harmony.dll"));
var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony", throwOnError: true)!;
var harmony = Activator.CreateInstance(harmonyType, "hover-details.compatibility")!;
harmonyType.GetMethod("PatchAll", [typeof(Assembly)])!.Invoke(harmony, [mod]);

var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "sts2.dll"));
var targetManager = game.GetType("MegaCrit.Sts2.Core.Nodes.Combat.NTargetManager", throwOnError: true)!;
foreach (var methodName in new[] { "OnCreatureHovered", "OnCreatureUnhovered", "FinishTargeting" })
{
    var method = targetManager.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"NTargetManager.{methodName} not found.");
    if (harmonyType.GetMethod("GetPatchInfo")!.Invoke(null, [method]) == null)
    {
        throw new InvalidOperationException($"Harmony did not patch NTargetManager.{methodName}.");
    }
}

Console.WriteLine("PASS: Private bindings and Harmony patches work against the installed game.");
