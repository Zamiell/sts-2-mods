using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace MegaCrit.Sts2.Core.Entities.Cards
{
    public enum PileType { None, Hand }
    public enum CardPreviewMode { None }
    public enum TargetType { Self, AnyEnemy, AllEnemies }
    public enum CardKeyword { Exhaust, Eternal, Retain }

    public static class CardKeywordOrder
    {
        public static readonly CardKeyword[] afterDescription = [CardKeyword.Exhaust, CardKeyword.Eternal];
    }
}

namespace MegaCrit.Sts2.Core.Entities.Powers
{
    public enum PowerType { Buff, Debuff }
}

namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature
    {
        public bool IsAlive { get; set; } = true;
        public bool IsHittable => IsAlive;
        public MonsterModel? Monster { get; set; }
        public decimal Multiplier { get; set; } = 1m;
        public int Tainted { get; set; }
        public int Strength { get; set; }
        public int Artifact { get; set; }
        public decimal DamageCap { get; set; } = decimal.MaxValue;
    }
}

namespace MegaCrit.Sts2.Core.Combat
{
    public interface ICombatState
    {
        object RunState { get; }
        IReadOnlyList<Creature> Enemies { get; }
        IReadOnlyList<Creature> HittableEnemies { get; }
    }

    public sealed class CombatState : ICombatState
    {
        public object RunState { get; } = new();
        public List<Creature> Enemies { get; } = [];
        IReadOnlyList<Creature> ICombatState.Enemies => Enemies;
        public IReadOnlyList<Creature> HittableEnemies => Enemies.Where(e => e.IsHittable).ToList();
    }
}

namespace MegaCrit.Sts2.Core.Localization.DynamicVars
{
    public sealed class DynamicVar(decimal baseValue)
    {
        public decimal BaseValue { get; set; } = baseValue;
    }

    public sealed class DynamicVarSet
    {
        private readonly Dictionary<string, DynamicVar> _vars = [];
        public void Add(string key, DynamicVar value) => _vars[key] = value;
        public DynamicVar this[string key] => _vars[key];
        public bool TryGetValue(string key, [MaybeNullWhen(false)] out DynamicVar value) => _vars.TryGetValue(key, out value);
    }
}

namespace MegaCrit.Sts2.Core.Models
{
    public sealed class Player
    {
        public Creature Creature { get; } = new();
        public PlayerCombatState? PlayerCombatState { get; set; } = new();
    }

    public sealed class PlayerCombatState
    {
        public int Energy { get; set; }
    }

    public sealed class MonsterModel
    {
        public MoveState NextMove { get; } = new();
    }

    public sealed class MoveState
    {
        public List<object> Intents { get; } = [];
    }

    public abstract class AbstractModel;

    public class CardModel : AbstractModel
    {
        public AfflictionModel? Affliction { get; set; }
        public EnchantmentModel? Enchantment { get; set; }
        public CombatState? CombatState { get; set; } = new();
        public Player Owner { get; } = new();
        public DynamicVarSet DynamicVars { get; } = new();
        public TargetType TargetType { get; set; } = TargetType.Self;
        public HashSet<CardKeyword> Keywords { get; } = [];
        public int ReplayCount { get; set; }
        public bool IsUpgraded { get; set; }
        public int XBonus { get; set; } // Stands in for Chemical X.
        public string Text { get; set; } = "Gain 5 Block.\n[purple]Gain 3 Tainted.[/purple]\nRetain.";
        public Creature? LastTarget { get; private set; }

        public int GetEnchantedReplayCount() => ReplayCount;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string GetDescriptionForPile(PileType pileType, Creature? target = null)
        {
            LastTarget = target;
            return Text;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public string GetDescriptionForUpgradePreview() => Text;
    }

    public sealed class StrengthLossCard : CardModel;

    public class AfflictionModel
    {
        public int Amount { get; set; } = 3;
        public LocString? DynamicExtraCardText { get; set; } = new("Gain 3 Tainted.");
    }

    public sealed class EnchantmentModel
    {
        public LocString? DynamicExtraCardText { get; set; }
    }

    public sealed class LocString(string text)
    {
        public string GetFormattedText() => text;
    }

    public abstract class PowerModel : AbstractModel
    {
        public abstract PowerType Type { get; }
    }

    public static class ModelDb
    {
        public static List<PowerModel> AllPowers { get; } = [new StrengthLossCardPower(), new StrengthPower()];
        public static T Power<T>() where T : PowerModel => AllPowers.OfType<T>().Single();
    }
}

namespace MegaCrit.Sts2.Core.Models.Powers
{
    public abstract class TemporaryStrengthPower : PowerModel
    {
        public abstract AbstractModel OriginModel { get; }
        public override PowerType Type => PowerType.Debuff;
    }

    public sealed class StrengthPower : PowerModel
    {
        public override PowerType Type => PowerType.Buff;
    }

    public sealed class StrengthLossCardPower : TemporaryStrengthPower
    {
        public override AbstractModel OriginModel { get; } = new StrengthLossCard();
    }
}

namespace MegaCrit.Sts2.Core.Models.Cards
{
    public sealed class Malaise : CardModel;
    public sealed class SharedFate : CardModel;
    public sealed class Resonance : CardModel;
}

namespace MegaCrit.Sts2.Core.Models.Afflictions
{
    public sealed class Tainted : AfflictionModel;
}

namespace MegaCrit.Sts2.Core.MonsterMoves.Intents
{
    public sealed class AttackIntent(decimal damage, int repeats = 1)
    {
        public Func<decimal>? DamageCalc { get; } = () => damage;
        public int Repeats { get; set; } = repeats;
    }
}

namespace MegaCrit.Sts2.Core.ValueProps
{
    public enum ValueProp { Move }
}

namespace MegaCrit.Sts2.Core.Hooks
{
    public enum ModifyDamageHookType { All }

    public static class Hook
    {
        public static decimal ModifyDamage(object runState, ICombatState combatState,
            Creature target, Creature dealer, decimal damage, ValueProp props,
            CardModel? cardSource, object? cardPlay, ModifyDamageHookType hookType,
            CardPreviewMode previewMode, out IEnumerable<object> modifiers)
        {
            if (runState != combatState.RunState || !combatState.Enemies.Contains(dealer)
                || target.Monster != null || cardSource != null || cardPlay != null)
            {
                throw new Exception("Wrong damage preview context.");
            }
            modifiers = [];
            return Math.Max(0, Math.Min(target.DamageCap,
                (damage + target.Tainted + dealer.Strength) * dealer.Multiplier * target.Multiplier));
        }

        public static decimal ModifyPowerAmountReceived(ICombatState combatState, PowerModel canonicalPower,
            Creature target, decimal amount, Creature? giver, out IEnumerable<AbstractModel> modifiers)
        {
            if (canonicalPower is not (StrengthLossCardPower or StrengthPower) || target.Monster == null
                || giver?.Monster != null || (canonicalPower is StrengthPower) != amount <= 0)
            {
                throw new Exception("Wrong power preview context.");
            }
            modifiers = [];
            return target.Artifact > 0 ? 0 : amount;
        }

        public static int ModifyXValue(ICombatState combatState, CardModel card, int originalValue) =>
            originalValue + card.XBonus;
    }
}

namespace MegaCrit.Sts2.Core.Logging
{
    public static class Log
    {
        public static List<string> Warnings { get; } = [];
        public static void Warn(string message) => Warnings.Add(message);
    }
}
