using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace VisibleEraser;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        // Resolve the private game members up front so a game update fails at load, not on the map screen.
        RuntimeHelpers.RunClassConstructor(typeof(EraserPreview).TypeHandle);
        new Harmony("james.sts2.visible-eraser").PatchAll(typeof(ModEntry).Assembly);
    }
}
