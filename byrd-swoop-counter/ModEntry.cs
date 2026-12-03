using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace ByrdSwoopCounter;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        new Harmony("james.sts2.byrd-swoop-counter").PatchAll(typeof(ModEntry).Assembly);
    }
}
