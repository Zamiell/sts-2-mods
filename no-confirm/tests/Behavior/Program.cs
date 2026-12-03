using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using NoConfirm;

new Harmony("no-confirm.behavior").PatchAll(typeof(AutoConfirmPatch).Assembly);

var hand = new NPlayerHand();
var strike = new CardModel("Strike");
var defend = new CardModel("Defend");

// Survivor: discard exactly 1.
var survivor = hand.BeginSelection(new CardSelectorPrefs(1));
hand.ClickSimple(strike);
Expect(survivor, [strike], "Survivor-style selection");

// Armaments: upgrade exactly 1.
var armaments = hand.BeginSelection(new CardSelectorPrefs(1));
hand.ClickUpgrade(defend);
Expect(armaments, [defend], "Armaments-style selection");

// Choose 2: completes only after the second card.
var two = hand.BeginSelection(new CardSelectorPrefs(2));
hand.ClickSimple(strike);
ExpectPending(two, "Two-card selection after one card");
hand.ClickSimple(defend);
Expect(two, [strike, defend], "Two-card selection");

// "Any number" (e.g. Gambling Chip) still needs the confirm button.
var any = hand.BeginSelection(new CardSelectorPrefs(0, 999999999));
hand.ClickSimple(strike);
ExpectPending(any, "Any-number selection");

// Explicit manual confirmation is respected.
var manual = hand.BeginSelection(new CardSelectorPrefs(1) { RequireManualConfirmation = true });
hand.ClickSimple(strike);
ExpectPending(manual, "Manual-confirmation selection");

Console.WriteLine("PASS: Fixed-count hand selections confirm automatically; others still wait.");

static void Expect(Task<IEnumerable<CardModel>> task, CardModel[] expected, string label)
{
    if (!task.IsCompletedSuccessfully || !task.Result.SequenceEqual(expected))
    {
        throw new Exception($"{label}: expected [{string.Join(", ", expected.Select(c => c.ToString()))}].");
    }
}

static void ExpectPending(Task task, string label)
{
    if (task.IsCompleted)
    {
        throw new Exception($"{label}: completed without confirmation.");
    }
}
