using Godot;
using HarmonyLib;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Runs;

namespace ActTooltip;

[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.CreateAndShow),
    [typeof(Control), typeof(IHoverTip), typeof(HoverTipAlignment)])]
internal static class BossTooltipPatch
{
    private static readonly AccessTools.FieldRef<NTopBarBossIcon, IRunState> RunState =
        AccessTools.FieldRefAccess<NTopBarBossIcon, IRunState>("_runState");

    // Update the value-type payload without replacing its title, icon, or other metadata.
    private static readonly AccessTools.StructFieldRef<HoverTip, string> Description =
        AccessTools.StructFieldRefAccess<HoverTip, string>("<Description>k__BackingField");

    private static void Prefix(Control owner, ref IHoverTip hoverTip)
    {
        if (owner is not NTopBarBossIcon bossIcon || hoverTip is not HoverTip tip)
        {
            return;
        }

        var runState = RunState(bossIcon);
        var actNumber = new LocString("gameplay_ui", "ACT_NUMBER");
        actNumber.Add("actNumber", runState.CurrentActIndex + 1);
        Description(ref tip) += $"\n\n{actNumber.GetFormattedText()}: {runState.Act.Title.GetFormattedText()}";
        hoverTip = tip;
    }
}
