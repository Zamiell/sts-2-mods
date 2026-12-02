using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using TaintedNumbers;

new Harmony("tainted-numbers.behavior").PatchAll(typeof(DescriptionPatch).Assembly);

var card = new CardModel { Affliction = new Tainted() };
var combat = card.CombatState!;
var enemy = new Creature { Monster = new MonsterModel() };
var attack = new AttackIntent(10);
enemy.Monster.NextMove.Intents.Add(attack);
combat.Enemies.Add(enemy);
Check(3);
Check(3); // Repeated renders must not accumulate suffixes.

attack.Repeats = 3;
Check(9);
enemy.Multiplier = 0.75m;
Check(6);

enemy.Monster.NextMove.Intents.Clear();
enemy.Monster.NextMove.Intents.Add(new AttackIntent(9, 3));
Check(9); // floor(12 * .75) - floor(9 * .75) = 3, not floor(3 * .75).

card.Owner.Creature.Tainted = 2;
Check(6);
card.Owner.Creature.Multiplier = 1.5m;
Check(9);
card.Owner.Creature.DamageCap = 1;
Check(0);
card.Owner.Creature.DamageCap = decimal.MaxValue;
card.Owner.Creature.Multiplier = 1;
card.Owner.Creature.Tainted = 0;

var secondEnemy = new Creature { Monster = new MonsterModel() };
secondEnemy.Monster.NextMove.Intents.Add(new AttackIntent(20, 2));
combat.Enemies.Add(secondEnemy);
Check(15);
secondEnemy.IsAlive = false;
Check(9);
enemy.Monster.NextMove.Intents.Clear();
enemy.Monster.NextMove.Intents.Add(new object());
Check(0);
enemy.Monster.NextMove.Intents.Add(new AttackIntent(-5));
Check(0);

card.Affliction.Amount = 5;
card.Affliction.DynamicExtraCardText = new LocString("Gain [red]5[/red] Tainted.");
card.Text = "Block.\n[purple]Gain [red]5[/red] Tainted.[/purple]\nRetain.";
enemy.Monster.NextMove.Intents.Clear();
enemy.Multiplier = 1;
enemy.Monster.NextMove.Intents.Add(new AttackIntent(10));
Check(5);

card.CombatState = null;
Unchanged();
card.CombatState = combat;
card.Owner.Creature.IsAlive = false;
Unchanged();
card.Owner.Creature.IsAlive = true;
card.Affliction = new AfflictionModel();
Unchanged();
card.Affliction = null;
Unchanged();
card.Affliction = new Tainted();
card.Text = "A different mod replaced the description.";
Unchanged();
if (Log.Warnings.Count != 2)
{
    throw new Exception("Missing Tainted text should report a warning for each render.");
}

// Strength loss (Piercing Wail and similar cards).
var wail = new StrengthLossCard
{
    TargetType = TargetType.AllEnemies,
    Text = "ALL enemies lose 6 Strength this turn.\nExhaust.",
};
wail.Keywords.Add(CardKeyword.Exhaust);
wail.DynamicVars.Add("StrengthLoss", new DynamicVar(6));
var first = new Creature { Monster = new MonsterModel() };
first.Monster.NextMove.Intents.Add(new AttackIntent(10, 2));
wail.CombatState!.Enemies.Add(first);
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\nExhaust.");
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\nExhaust."); // No accumulation.
var second = new Creature { Monster = new MonsterModel() };
second.Monster.NextMove.Intents.Add(new AttackIntent(4));
wail.CombatState.Enemies.Add(second);
Loss(wail, "ALL enemies lose 6 Strength this turn. (-16 damage)\nExhaust."); // Damage cannot go below 0.
second.Artifact = 1;
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\nExhaust.");
second.Artifact = 0;
second.IsAlive = false;
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\nExhaust.");
first.Multiplier = 0.75m;
Loss(wail, "ALL enemies lose 6 Strength this turn. (-8 damage)\nExhaust."); // 7x2 -> 3x2.
first.Multiplier = 1;
first.Strength = 3;
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\nExhaust.");
Equal(3, first.Strength);
first.Strength = 0;
wail.DynamicVars.Add("StrengthLoss", new DynamicVar(8)); // Upgraded.
Loss(wail, "ALL enemies lose 6 Strength this turn. (-16 damage)\nExhaust.");
wail.DynamicVars.Add("StrengthLoss", new DynamicVar(6));

wail.Affliction = new Tainted();
wail.Text = "ALL enemies lose 6 Strength this turn.\n[purple]Gain 3 Tainted.[/purple]\nExhaust.";
Loss(wail, "ALL enemies lose 6 Strength this turn. (-12 damage)\n[purple]Gain 3 Tainted. (+6 damage)[/purple]\nExhaust.");
wail.Affliction = null;
wail.Enchantment = new EnchantmentModel { DynamicExtraCardText = new LocString("Enchanted\ntwice.") };
wail.ReplayCount = 1;
wail.Keywords.Add(CardKeyword.Eternal);
wail.Text = "Line one.\nLine two.\n[purple]Enchanted\ntwice.[/purple]\nReplay 1.\nExhaust.\nEternal.";
Loss(wail, "Line one.\nLine two. (-12 damage)\n[purple]Enchanted\ntwice.[/purple]\nReplay 1.\nExhaust.\nEternal.");
wail.Enchantment = null;
wail.ReplayCount = 0;
wail.Keywords.Remove(CardKeyword.Eternal);
wail.Text = "ALL enemies lose 6 Strength this turn.\nExhaust.";

first.Monster.NextMove.Intents.Clear();
first.Monster.NextMove.Intents.Add(new object());
Loss(wail, "ALL enemies lose 6 Strength this turn. (-0 damage)\nExhaust.");
first.Monster.NextMove.Intents.Clear();
first.Monster.NextMove.Intents.Add(new AttackIntent(10, 2));

var shackles = new StrengthLossCard { TargetType = TargetType.AnyEnemy, Text = "Enemy loses 9 Strength this turn." };
shackles.DynamicVars.Add("StrengthLoss", new DynamicVar(9));
var shacklesCombat = shackles.CombatState!;
shacklesCombat.Enemies.Add(first);
Loss(shackles, "Enemy loses 9 Strength this turn. (-18 damage)"); // The only enemy needs no targeting.
second.IsAlive = true;
shacklesCombat.Enemies.Add(second);
Loss(shackles, "Enemy loses 9 Strength this turn.");
Equal("Enemy loses 9 Strength this turn. (-18 damage)", shackles.GetDescriptionForPile(PileType.Hand, first));
Equal("Enemy loses 9 Strength this turn. (-4 damage)", shackles.GetDescriptionForPile(PileType.Hand, second));
Equal(second, shackles.LastTarget);

var gaze = new StrengthLossCard { Text = "Attacked enemies lose 1 Strength." };
gaze.DynamicVars.Add("StrengthLoss", new DynamicVar(1));
Loss(gaze, gaze.Text);
var noVar = new StrengthLossCard { TargetType = TargetType.AllEnemies, Text = "Unrelated." };
Loss(noVar, noVar.Text);

// Permanent Strength loss (Malaise, Shared Fate, Resonance). Second enemy: 4 damage; first: 10x2.
var malaise = new Malaise { TargetType = TargetType.AnyEnemy, Text = "Enemy loses X Strength. Apply X Weak.\nExhaust." };
malaise.Keywords.Add(CardKeyword.Exhaust);
malaise.CombatState!.Enemies.Add(first);
malaise.Owner.PlayerCombatState!.Energy = 3;
Loss(malaise, "Enemy loses X Strength. Apply X Weak. (-6 damage)\nExhaust.");
malaise.IsUpgraded = true;
Loss(malaise, "Enemy loses X Strength. Apply X Weak. (-8 damage)\nExhaust.");
malaise.XBonus = 2;
Loss(malaise, "Enemy loses X Strength. Apply X Weak. (-12 damage)\nExhaust.");
malaise.Owner.PlayerCombatState.Energy = 0;
malaise.IsUpgraded = false;
malaise.XBonus = 0;
Loss(malaise, "Enemy loses X Strength. Apply X Weak. (-0 damage)\nExhaust.");
malaise.CombatState.Enemies.Add(second);
malaise.Owner.PlayerCombatState.Energy = 9;
Loss(malaise, malaise.Text);
Equal("Enemy loses X Strength. Apply X Weak. (-4 damage)\nExhaust.", malaise.GetDescriptionForPile(PileType.Hand, second));
second.Artifact = 1;
Equal("Enemy loses X Strength. Apply X Weak. (-0 damage)\nExhaust.", malaise.GetDescriptionForPile(PileType.Hand, second));
second.Artifact = 0;

var sharedFate = new SharedFate { TargetType = TargetType.AnyEnemy, Text = "Lose 2 Strength.\nEnemy loses 2 Strength.\nExhaust." };
sharedFate.Keywords.Add(CardKeyword.Exhaust);
sharedFate.DynamicVars.Add("EnemyStrengthLoss", new DynamicVar(3));
sharedFate.CombatState!.Enemies.Add(first);
Loss(sharedFate, "Lose 2 Strength.\nEnemy loses 2 Strength. (-6 damage)\nExhaust.");

var resonance = new Resonance { TargetType = TargetType.AllEnemies, Text = "Gain 1 Strength. ALL enemies lose 1 Strength." };
resonance.CombatState!.Enemies.Add(first);
resonance.CombatState.Enemies.Add(second);
Loss(resonance, "Gain 1 Strength. ALL enemies lose 1 Strength. (-3 damage)");

wail.Text = "A different mod replaced the description.";
Loss(wail, wail.Text);
if (Log.Warnings.Count != 4)
{
    throw new Exception("A missing description end should report a warning for each render.");
}

Console.WriteLine("PASS: Tainted single/multi-hit, Weak rounding, existing stacks, modifiers, caps, multiple enemies, live updates, text preservation, and unrelated cards.");
Console.WriteLine("PASS: Strength loss for all enemies and single targets, Artifact, zero-damage floor, Weak rounding, Tainted together, trailing lines, permanent loss (Malaise X, Shared Fate, Resonance), and unrelated cards.");

void Loss(CardModel lossCard, string expected)
{
    Equal(expected, lossCard.GetDescriptionForPile(PileType.Hand));
    Equal(expected, lossCard.GetDescriptionForUpgradePreview());
}

void Check(int expected)
{
    var stacks = card.Owner.Creature.Tainted;
    var expectedText = card.Text.Replace("[/purple]", $" (+{expected} damage)[/purple]", StringComparison.Ordinal);
    Equal(expectedText, card.GetDescriptionForPile(PileType.Hand));
    Equal(expectedText, card.GetDescriptionForUpgradePreview());
    Equal(stacks, card.Owner.Creature.Tainted);
}

void Unchanged()
{
    Equal(card.Text, card.GetDescriptionForPile(PileType.Hand));
    Equal(card.Text, card.GetDescriptionForUpgradePreview());
}

static void Equal<T>(T expected, T actual)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
    {
        throw new Exception($"Expected {expected}, got {actual}.");
    }
}
