using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace NoConfirm;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        RuntimeHelpers.RunClassConstructor(typeof(AutoConfirmPatch).TypeHandle);
        new Harmony("james.sts2.no-confirm").PatchAll(typeof(ModEntry).Assembly);
    }
}
