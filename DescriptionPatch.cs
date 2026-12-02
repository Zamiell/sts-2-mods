using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace TaintedNumbers;

/// <summary>
/// Adds incoming-damage previews to card descriptions: "(+X damage)" on the Tainted line of Tainted cards, and
/// "(-X damage)" after the main text of cards that make enemies lose Strength (Piercing Wail, Malaise, etc.).
/// </summary>
[HarmonyPatch]
internal static class DescriptionPatch
{
    private const string StrengthLossKey = "StrengthLoss";

    // Card type -> the temporary Strength-down power the card applies, or null if it applies none.
    private static readonly Dictionary<Type, PowerModel?> TemporaryStrengthLossPowers = [];

    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForPile),
            [typeof(PileType), typeof(Creature)]);
        yield return AccessTools.Method(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview));
    }

    private static void Postfix(CardModel __instance, object[] __args, ref string __result)
    {
        if (__instance.CombatState is not { } combat
            || __instance.Owner?.Creature is not { IsAlive: true } player)
        {
            return;
        }

        // Both insertion points are found in the original text. The Tainted line comes after the main text, so
        // inserting there first leaves the main text's end index valid.
        var target = __args.Length > 1 ? __args[1] as Creature : null;
        var strengthLoss = StrengthLossInsertion(__instance, combat, player, target, __result);
        var tainted = TaintedInsertion(__instance, combat, player, __result);
        foreach (var (index, text) in new[] { tainted, strengthLoss }.OfType<(int, string)>())
        {
            __result = __result.Insert(index, text);
        }
    }

    private static (int, string)? TaintedInsertion(CardModel card, ICombatState combat, Creature player,
        string description)
    {
        if (card.Affliction is not Tainted tainted)
        {
            return null;
        }

        var extraText = tainted.DynamicExtraCardText!.GetFormattedText();
        var line = $"[purple]{extraText}[/purple]";
        var index = description.LastIndexOf(line, StringComparison.Ordinal);
        if (index < 0)
        {
            Log.Warn("Tainted Numbers could not find the Tainted line in the card description.");
            return null;
        }

        var extraDamage = combat.Enemies.Where(enemy => enemy.IsAlive)
            .Sum(enemy => ExtraDamage(combat, player, enemy, tainted.Amount));
        return (index + "[purple]".Length + extraText.Length, $" ({extraDamage:+0;-0;+0} damage)");
    }

    private static (int, string)? StrengthLossInsertion(CardModel card, ICombatState combat, Creature player,
        Creature? target, string description)
    {
        if (StrengthLoss(card, combat, player) is not var (power, strengthLoss))
        {
            return null;
        }

        var hittable = combat.HittableEnemies;
        IEnumerable<Creature> enemies;
        switch (card.TargetType)
        {
            case TargetType.AllEnemies:
                enemies = hittable;
                break;
            case TargetType.AnyEnemy when target != null:
                enemies = hittable.Where(enemy => enemy == target);
                break;
            case TargetType.AnyEnemy when hittable.Count == 1:
                enemies = hittable;
                break;
            default:
                // A single-target card with several possible targets shows a preview only while targeting.
                return null;
        }

        var reducedDamage = 0;
        foreach (var enemy in enemies)
        {
            // Effects such as Artifact can block the debuff. Never change live powers for a preview.
            var loss = Hook.ModifyPowerAmountReceived(combat, power, enemy, strengthLoss, player, out _);
            reducedDamage += ExtraDamage(combat, player, enemy, power is StrengthPower ? loss : -loss);
        }

        if (MainDescriptionEnd(card, description) is not { } index)
        {
            Log.Warn("Tainted Numbers could not find the end of the card description.");
            return null;
        }

        return (index, $" ({reducedDamage:+0;-0;-0} damage)");
    }

    /// <summary>
    /// The power the card applies to enemies to lower their Strength, and the amount it applies: positive for a
    /// temporary Strength-down power, negative for Strength itself.
    /// </summary>
    private static (PowerModel, decimal)? StrengthLoss(CardModel card, ICombatState combat, Creature player)
    {
        if (card.DynamicVars.TryGetValue(StrengthLossKey, out var temporaryLoss))
        {
            return TemporaryStrengthLossPower(card) is { } power ? (power, temporaryLoss.BaseValue) : null;
        }

        // Permanent Strength loss is applied directly, so each card's amount matches its OnPlay.
        decimal? permanentLoss = card switch
        {
            Malaise => Hook.ModifyXValue(combat, card, card.Owner.PlayerCombatState?.Energy ?? 0)
                + (card.IsUpgraded ? 1 : 0),
            SharedFate => card.DynamicVars["EnemyStrengthLoss"].BaseValue,
            Resonance => 1,
            _ => null,
        };
        return permanentLoss is { } amount ? (ModelDb.Power<StrengthPower>(), -amount) : null;
    }

    private static PowerModel? TemporaryStrengthLossPower(CardModel card)
    {
        if (!TemporaryStrengthLossPowers.TryGetValue(card.GetType(), out var power))
        {
            power = ModelDb.AllPowers.OfType<TemporaryStrengthPower>().FirstOrDefault(candidate =>
                candidate.Type == PowerType.Debuff && candidate.OriginModel.GetType() == card.GetType());
            TemporaryStrengthLossPowers[card.GetType()] = power;
        }

        return power;
    }

    /// <summary>
    /// The index just after the card's own text, before the lines the game appends: enchantment and affliction text,
    /// Replay, and trailing keywords such as Exhaust.
    /// </summary>
    private static int? MainDescriptionEnd(CardModel card, string description)
    {
        var trailingLines = CardKeywordOrder.afterDescription.Intersect(card.Keywords).Count()
            + (card.GetEnchantedReplayCount() > 0 ? 1 : 0);
        foreach (var extraText in new[] { card.Enchantment?.DynamicExtraCardText, card.Affliction?.DynamicExtraCardText })
        {
            if (extraText != null)
            {
                trailingLines += 1 + extraText.GetFormattedText().Count(c => c == '\n');
            }
        }

        var index = description.Length;
        for (var i = 0; i < trailingLines; i++)
        {
            index = index > 0 ? description.LastIndexOf('\n', index - 1) : -1;
            if (index < 0)
            {
                return null;
            }
        }

        return index;
    }

    /// <summary>
    /// The change in <paramref name="enemy"/>'s total intended attack damage against <paramref name="player"/> if each
    /// hit's base damage changed by <paramref name="additive"/>. Tainted and Strength are both additive modifiers,
    /// applied before Weak, Vulnerable and other multipliers, with rounding per hit.
    /// </summary>
    private static int ExtraDamage(ICombatState combat, Creature player, Creature enemy, decimal additive)
    {
        if (enemy.Monster is not { } monster)
        {
            return 0;
        }

        var extraDamage = 0;
        foreach (var attack in monster.NextMove.Intents.OfType<AttackIntent>())
        {
            var damage = attack.DamageCalc!();
            extraDamage += (PreviewDamage(damage + additive) - PreviewDamage(damage)) * attack.Repeats;
        }

        return extraDamage;

        int PreviewDamage(decimal baseDamage) => (int)Hook.ModifyDamage(
            combat.RunState, combat, player, enemy, baseDamage, ValueProp.Move,
            null, null, ModifyDamageHookType.All, CardPreviewMode.None, out _);
    }
}
