using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace ActTooltip;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        RuntimeHelpers.RunClassConstructor(typeof(BossTooltipPatch).TypeHandle);
        new Harmony("james.sts2.act-tooltip").PatchAll(typeof(ModEntry).Assembly);
    }
}
