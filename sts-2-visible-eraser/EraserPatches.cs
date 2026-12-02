using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace VisibleEraser;

internal static class EraserSize
{
    // Applied to every eraser line: live, remote, and loaded from a save, so erased areas stay consistent.
    internal const float WidthMultiplier = 2f;
}

[HarmonyPatch(typeof(NMapDrawings), "CreateLineForPlayer")]
internal static class EraserWidthPatch
{
    [HarmonyPostfix]
    internal static void Postfix(bool isErasing, Line2D __result)
    {
        if (isErasing)
        {
            __result.Width *= EraserSize.WidthMultiplier;
        }
    }
}

[HarmonyPatch(typeof(NMapDrawings), nameof(NMapDrawings._Ready))]
internal static class EraserPreviewAttachPatch
{
    [HarmonyPostfix]
    internal static void Postfix(NMapDrawings __instance)
    {
        EraserPreview.Attach(__instance);
    }
}
