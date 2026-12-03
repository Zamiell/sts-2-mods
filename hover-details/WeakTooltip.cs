using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Multiplayer.Game.PeerInput;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace HoverDetails;

// Shows the Weak preview on an enemy while the local player aims a Weak-applying card or potion at it.
internal static class WeakTooltip
{
    private static readonly AccessTools.FieldRef<HoveredModelTracker, CardModel?> SelectedCard =
        AccessTools.FieldRefAccess<HoveredModelTracker, CardModel?>("_localSelectedCard");

    private static readonly AccessTools.FieldRef<HoveredModelTracker, PotionModel?> SelectedPotion =
        AccessTools.FieldRefAccess<HoveredModelTracker, PotionModel?>("_localSelectedPotion");

    private static readonly Func<NTargetManager, Node?> HoveredNode =
        AccessTools.MethodDelegate<Func<NTargetManager, Node?>>(
            AccessTools.PropertyGetter(typeof(NTargetManager), "HoveredNode"));

    private static Control? _owner;
    private static NHoverTipSet? _tip;

    internal static void Show(NTargetManager manager, NCreature creature)
    {
        Hide();
        // The game refuses some hovers, such as creatures that cannot be targeted.
        if (HoveredNode(manager) != creature || !creature.Entity.IsEnemy)
        {
            return;
        }
        var tracker = RunManager.Instance.HoveredModelTracker;
        AbstractModel? source = (AbstractModel?)SelectedPotion(tracker) ?? SelectedCard(tracker);
        if (!WeakPreviewCalculator.AppliesWeakToTarget(source)
            || WeakPreviewCalculator.Calculate(creature.Entity) is not { } preview)
        {
            return;
        }

        var tip = new HoverTip(ModelDb.Power<WeakPower>(), Describe(preview), isSmart: false);
        // Targeting blocks hover tips so the creature's usual tips stay hidden; let this one through.
        var blocked = NHoverTipSet.shouldBlockHoverTips;
        NHoverTipSet.shouldBlockHoverTips = false;
        try
        {
            _tip = NHoverTipSet.CreateAndShow(creature.Hitbox, tip, HoverTip.GetHoverTipAlignment(creature, 0.5f));
            _owner = creature.Hitbox;
        }
        finally
        {
            NHoverTipSet.shouldBlockHoverTips = blocked;
        }
    }

    internal static void Hide()
    {
        // Leave the owner alone if something else has since replaced this tip with its own.
        if (_owner != null && GodotObject.IsInstanceValid(_owner)
            && _tip != null && GodotObject.IsInstanceValid(_tip) && !_tip.IsQueuedForDeletion())
        {
            NHoverTipSet.Remove(_owner);
        }
        _owner = null;
        _tip = null;
    }

    internal static string Describe(WeakPreview preview) => preview.Outcome switch
    {
        WeakOutcome.NotAttacking => "Not attacking this turn. Weak prevents no damage.",
        WeakOutcome.AlreadyWeak => "Already Weak. Its attack is already reduced, so this prevents no more damage this turn.",
        WeakOutcome.BlockedByArtifact => "Artifact will block the Weak. Prevents no damage.",
        _ => $"Prevents {preview.Prevented} damage this turn: {preview.DamageBefore} down to {preview.DamageAfter}.",
    };
}

[HarmonyPatch(typeof(NTargetManager), "OnCreatureHovered")]
internal static class CreatureHoveredPatch
{
    private static void Postfix(NTargetManager __instance, NCreature creature) => WeakTooltip.Show(__instance, creature);
}

[HarmonyPatch(typeof(NTargetManager), "OnCreatureUnhovered")]
internal static class CreatureUnhoveredPatch
{
    private static void Postfix() => WeakTooltip.Hide();
}

[HarmonyPatch(typeof(NTargetManager), "FinishTargeting")]
internal static class FinishTargetingPatch
{
    private static void Prefix() => WeakTooltip.Hide();
}
