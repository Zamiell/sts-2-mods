using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace NoConfirm;

// Hand selections (Survivor, Armaments, etc.) wait for the confirm button even when the choice is
// already complete. Grid selections finish automatically; give hand selections the same behavior.
[HarmonyPatch]
internal static class AutoConfirmPatch
{
    private static readonly AccessTools.FieldRef<NPlayerHand, CardSelectorPrefs> Prefs =
        AccessTools.FieldRefAccess<NPlayerHand, CardSelectorPrefs>("_prefs");

    private static readonly AccessTools.FieldRef<NPlayerHand, List<CardModel>> SelectedCards =
        AccessTools.FieldRefAccess<NPlayerHand, List<CardModel>>("_selectedCards");

    private static readonly AccessTools.FieldRef<NPlayerHand, TaskCompletionSource<IEnumerable<CardModel>>?> Completion =
        AccessTools.FieldRefAccess<NPlayerHand, TaskCompletionSource<IEnumerable<CardModel>>?>("_selectionCompletionSource");

    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(NPlayerHand), "SelectCardInSimpleMode");
        yield return AccessTools.Method(typeof(NPlayerHand), "SelectCardInUpgradeMode");
    }

    private static void Postfix(NPlayerHand __instance)
    {
        var prefs = Prefs(__instance);

        // "Any number" selections (min != max) and explicit opt-ins still need the button.
        if (prefs.RequireManualConfirmation)
        {
            return;
        }

        var selected = SelectedCards(__instance);
        if (selected.Count >= prefs.MaxSelect)
        {
            // Same result the confirm button produces.
            Completion(__instance)?.TrySetResult(selected.ToList());
        }
    }
}
