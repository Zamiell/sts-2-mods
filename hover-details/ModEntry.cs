using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace HoverDetails;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        // Resolve the private game members up front so a game update fails at load, not mid-combat.
        RuntimeHelpers.RunClassConstructor(typeof(WeakPreviewCalculator).TypeHandle);
        RuntimeHelpers.RunClassConstructor(typeof(WeakTooltip).TypeHandle);
        new Harmony("james.sts2.hover-details").PatchAll(typeof(ModEntry).Assembly);
    }
}
