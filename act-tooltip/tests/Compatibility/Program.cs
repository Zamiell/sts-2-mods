using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

if (args.Length != 2)
{
    throw new ArgumentException("Usage: Compatibility <game-data-directory> <ActTooltip.dll>");
}

var gameData = Path.GetFullPath(args[0]);
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(gameData, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};

var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var patch = mod.GetType("ActTooltip.BossTooltipPatch", throwOnError: true)!;
RuntimeHelpers.RunClassConstructor(patch.TypeHandle);

var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "0Harmony.dll"));
var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony", throwOnError: true)!;
var harmony = Activator.CreateInstance(harmonyType, "act-tooltip.compatibility")!;
harmonyType.GetMethod("PatchAll", [typeof(Assembly)])!.Invoke(harmony, [mod]);

var game = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(gameData, "sts2.dll"));
var target = game.GetType("MegaCrit.Sts2.Core.Nodes.HoverTips.NHoverTipSet", throwOnError: true)!
    .GetMethods(BindingFlags.Public | BindingFlags.Static)
    .Single(method => method.Name == "CreateAndShow"
        && method.GetParameters()[1].ParameterType.FullName?.StartsWith("System.Collections.Generic.IEnumerable`1[[MegaCrit.Sts2.Core.HoverTips.IHoverTip") == true);
if (harmonyType.GetMethod("GetPatchInfo")!.Invoke(null, [target]) == null)
{
    throw new InvalidOperationException("Harmony did not patch the list CreateAndShow overload.");
}

Console.WriteLine("PASS: Private bindings and Harmony patch work against the installed game.");
