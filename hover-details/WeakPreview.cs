using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;

namespace HoverDetails;

internal enum WeakOutcome
{
    Prevents,
    NotAttacking,
    AlreadyWeak,
    BlockedByArtifact,
}

internal readonly record struct WeakPreview(WeakOutcome Outcome, int DamageBefore, int DamageAfter)
{
    internal int Prevented => DamageBefore - DamageAfter;
}

// Works out how much of an enemy's intended attack damage Weak would prevent this turn.
internal static class WeakPreviewCalculator
{
    private static readonly AccessTools.FieldRef<Creature, List<PowerModel>> Powers =
        AccessTools.FieldRefAccess<Creature, List<PowerModel>>("_powers");

    private static readonly AccessTools.FieldRef<PowerModel, Creature?> PowerOwner =
        AccessTools.FieldRefAccess<PowerModel, Creature?>("_owner");

    // A card or potion counts as applying Weak to its target when it targets one enemy and its tooltips explain Weak.
    // Debilitate explains Weak but applies Debilitate instead.
    internal static bool AppliesWeakToTarget(AbstractModel? source) => source switch
    {
        CardModel card => card.TargetType == TargetType.AnyEnemy
            && card is not Debilitate
            && MentionsWeak(card.HoverTips),
        PotionModel potion => potion.TargetType == TargetType.AnyEnemy && MentionsWeak(potion.HoverTips),
        _ => false,
    };

    private static bool MentionsWeak(IEnumerable<IHoverTip> tips)
    {
        var weakId = ModelDb.Power<WeakPower>().Id.ToString();
        return tips.Any(tip => tip is HoverTip hoverTip && hoverTip.Id == weakId);
    }

    // Returns null when the enemy's intent is hidden, so the preview never reveals it.
    internal static WeakPreview? Calculate(Creature enemy)
    {
        var intents = enemy.Monster?.NextMove?.Intents;
        if (intents == null || enemy.CombatState == null || intents.Any(i => i is HiddenIntent or UnknownIntent))
        {
            return null;
        }

        var attacks = intents.OfType<AttackIntent>().ToList();
        if (attacks.Count == 0)
        {
            return new WeakPreview(WeakOutcome.NotAttacking, 0, 0);
        }

        var targets = enemy.CombatState.Players.Select(p => p.Creature).ToList();
        int TotalDamage() => attacks.Sum(a => a.GetTotalDamage(targets, enemy));

        var before = TotalDamage();
        if (enemy.HasPower<WeakPower>())
        {
            // The damage shown already includes the existing Weak; more stacks only make it last longer.
            return new WeakPreview(WeakOutcome.AlreadyWeak, before, before);
        }
        if (enemy.HasPower<ArtifactPower>())
        {
            return new WeakPreview(WeakOutcome.BlockedByArtifact, before, before);
        }

        // Add a Weak to the enemy for the duration of the calculation, without the events a real application fires,
        // so every damage hook (Paper Krane, Debilitate, caps, and so on) is applied exactly as the game would.
        var weak = ModelDb.Power<WeakPower>().ToMutable();
        PowerOwner(weak) = enemy;
        var powers = Powers(enemy);
        powers.Add(weak);
        try
        {
            return new WeakPreview(WeakOutcome.Prevents, before, TotalDamage());
        }
        finally
        {
            powers.Remove(weak);
        }
    }
}
