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

// The game caches its tip list on the icon and passes the same list on every hover.
var cached = new List<IHoverTip> { original };
Check(boss, cached, original, Header("Act 1", "Underdocks"));
Check(boss, cached, original, Header("Act 1", "Underdocks"));
if (!cached[0].Equals(original))
{
    throw new Exception("Cached tip list was modified.");
}

run.CurrentActIndex = 2;
run.Act = new ActModel("Glory");
var doubleBoss = new HoverTip("Two bosses", "Fight the first boss, then the second.");
Check(boss, [doubleBoss], doubleBoss, Header("Act 3", "Glory"));

LocString.ActLabel = "Akt";
run.CurrentActIndex = 1;
run.Act = new ActModel("Localized act name");
Check(boss, cached, original, Header("Akt 2", "Localized act name"));

// Single-tip overload forwards to the list overload.
var single = (HoverTip)NHoverTipSet.CreateAndShow(boss, (IHoverTip)original).Single();
if (single.Description != Header("Akt 2", "Localized act name") + "\n\n" + original.Description)
{
    throw new Exception($"Single-tip overload not annotated: {single}");
}

// Extra tips after the first (e.g. Dread mode) are passed through untouched.
var extra = new HoverTip("Extra", "Extra tip.");
var withExtra = NHoverTipSet.CreateAndShow(boss, new List<IHoverTip> { original, extra }).ToList();
if (withExtra.Count != 2 || !withExtra[1].Equals(extra))
{
    throw new Exception("Extra tips were changed.");
}

IHoverTip unrelated = original;
if (!NHoverTipSet.CreateAndShow(new Control(), unrelated).Single().Equals(original))
{
    throw new Exception("Unrelated tooltip was replaced.");
}

IHoverTip otherKind = new OtherHoverTip();
if (!ReferenceEquals(otherKind, NHoverTipSet.CreateAndShow(boss, otherKind).Single()))
{
    throw new Exception("Non-text tooltip was replaced.");
}

if (NHoverTipSet.CreateAndShow(boss, new List<IHoverTip>()).Any())
{
    throw new Exception("Empty tip list was changed.");
}

Console.WriteLine("PASS: Boss descriptions, cached lists, repeat hovers, act changes, localization, and unrelated tooltips.");

static string Header(string act, string name) => $"[b][gold]{act}:[/gold][/b] [blue]{name}[/blue]";

static void Check(NTopBarBossIcon owner, List<IHoverTip> tips, HoverTip original, string header)
{
    var result = (HoverTip)NHoverTipSet.CreateAndShow(owner, tips).Single();
    if (result.Description != header + "\n\n" + original.Description
        || result.Title != original.Title
        || result.Id != original.Id
        || result.IsSmart != original.IsSmart)
    {
        throw new Exception($"Unexpected tooltip: {result}");
    }
}

sealed class OtherHoverTip : IHoverTip;
