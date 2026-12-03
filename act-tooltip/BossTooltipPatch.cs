using Godot;
using HarmonyLib;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace ActTooltip;

// The boss icon shows its tips through the list overload; the single-tip overload forwards to it.
[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.CreateAndShow),
    [typeof(Control), typeof(IEnumerable<IHoverTip>), typeof(HoverTipAlignment)])]
internal static class BossTooltipPatch
{
    private static readonly AccessTools.FieldRef<NTopBarBossIcon, IRunState> RunState =
        AccessTools.FieldRefAccess<NTopBarBossIcon, IRunState>("_runState");

    // Update the value-type payload without replacing its title, icon, or other metadata.
    private static readonly AccessTools.StructFieldRef<HoverTip, string> Description =
        AccessTools.StructFieldRefAccess<HoverTip, string>("<Description>k__BackingField");

    private static void Prefix(Control owner, ref IEnumerable<IHoverTip> hoverTips)
    {
        if (owner is not NTopBarBossIcon bossIcon)
        {
            return;
        }

        // Copy so the icon's cached tip list is never modified.
        var tips = hoverTips.ToList();
        var index = tips.FindIndex(t => t is HoverTip);
        if (index < 0)
        {
            return;
        }

        var tip = (HoverTip)tips[index];
        var runState = RunState(bossIcon);
        var actNumber = new LocString("gameplay_ui", "ACT_NUMBER");
        actNumber.Add("actNumber", runState.CurrentActIndex + 1);
        // Same header style the game uses elsewhere (e.g. achievements, ascension panel).
        var header = $"[b][gold]{actNumber.GetFormattedText()}:[/gold][/b] [blue]{runState.Act.Title.GetFormattedText()}[/blue]";
        Description(ref tip) = $"{header}\n\n{tip.Description}";
        tips[index] = tip;
        hoverTips = tips;
    }
}
