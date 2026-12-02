using ActTooltip;
using Godot;
using HarmonyLib;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

new Harmony("act-tooltip.behavior").PatchAll(typeof(BossTooltipPatch).Assembly);

var run = new RunState(0, "Underdocks");
var boss = new NTopBarBossIcon(run);
var original = new HoverTip("Waterfall Giant", "Fight [gold]Waterfall Giant[/gold].")
{
    Id = "custom-boss",
    IsSmart = true
};
Check(boss, original, "Act 1: Underdocks");
Check(boss, original, "Act 1: Underdocks");

run.CurrentActIndex = 2;
run.Act = new ActModel("Glory");
Check(boss, new HoverTip("Two bosses", "Fight the first boss, then the second."), "Act 3: Glory");

LocString.ActLabel = "Akt";
run.CurrentActIndex = 1;
run.Act = new ActModel("Localized act name");
Check(boss, original, "Akt 2: Localized act name");

IHoverTip unrelated = original;
if (!ReferenceEquals(unrelated, NHoverTipSet.CreateAndShow(new Control(), unrelated)))
{
    throw new Exception("Unrelated tooltip was replaced.");
}

IHoverTip otherKind = new OtherHoverTip();
if (!ReferenceEquals(otherKind, NHoverTipSet.CreateAndShow(boss, otherKind)))
{
    throw new Exception("Non-text tooltip was replaced.");
}

Console.WriteLine("PASS: Boss descriptions, repeat hovers, act changes, localization, and unrelated tooltips.");

static void Check(NTopBarBossIcon owner, HoverTip original, string suffix)
{
    var result = (HoverTip)NHoverTipSet.CreateAndShow(owner, original);
    if (result.Description != original.Description + "\n\n" + suffix
        || result.Title != original.Title
        || result.Id != original.Id
        || result.IsSmart != original.IsSmart)
    {
        throw new Exception($"Unexpected tooltip: {result}");
    }
}

sealed class OtherHoverTip : IHoverTip;
