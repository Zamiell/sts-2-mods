using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length != 2)
{
    throw new ArgumentException("Usage: Compatibility <game-data-directory> <NoConfirm.dll>");
}

var gameData = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(gameData, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};

var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var patch = mod.GetType("NoConfirm.AutoConfirmPatch", throwOnError: true)!;
RuntimeHelpers.RunClassConstructor(patch.TypeHandle);

var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "0Harmony.dll"));
var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony", throwOnError: true)!;
var harmony = Activator.CreateInstance(harmonyType, "no-confirm.compatibility")!;
harmonyType.GetMethod("PatchAll", [typeof(Assembly)])!.Invoke(harmony, [mod]);

var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "sts2.dll"));
var hand = game.GetType("MegaCrit.Sts2.Core.Nodes.Combat.NPlayerHand", throwOnError: true)!;
foreach (var name in new[] { "SelectCardInSimpleMode", "SelectCardInUpgradeMode" })
{
    var target = hand.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException($"NPlayerHand.{name} not found.");
    if (harmonyType.GetMethod("GetPatchInfo")!.Invoke(null, [target]) == null)
    {
        throw new InvalidOperationException($"Harmony did not patch NPlayerHand.{name}.");
    }
}

Console.WriteLine("PASS: Private bindings and Harmony patches work against the installed game.");
