using System.Runtime.CompilerServices;

namespace Godot
{
    public class Control;
}

namespace MegaCrit.Sts2.Core.Localization
{
    public sealed class LocString(string table, string key)
    {
        public static string ActLabel { get; set; } = "Act";
        private int _actNumber;

        public void Add(string key, int value)
        {
            if (key != "actNumber")
            {
                throw new ArgumentException($"Unexpected localization variable: {key}");
            }
            _actNumber = value;
        }

        public string GetFormattedText() => (table, key) switch
        {
            ("gameplay_ui", "ACT_NUMBER") => $"{ActLabel} {_actNumber}",
            ("acts", _) => key,
            _ => throw new InvalidOperationException($"Unexpected localization: {table}/{key}")
        };
    }
}

namespace MegaCrit.Sts2.Core.Models
{
    public sealed class ActModel(string name)
    {
        public Localization.LocString Title => new("acts", name);
    }
}

namespace MegaCrit.Sts2.Core.Runs
{
    public interface IRunState
    {
        int CurrentActIndex { get; }
        Models.ActModel Act { get; }
    }

    public sealed class RunState(int index, string name) : IRunState
    {
        public int CurrentActIndex { get; set; } = index;
        public Models.ActModel Act { get; set; } = new(name);
    }
}

namespace MegaCrit.sts2.Core.Nodes.TopBar
{
    public sealed class NTopBarBossIcon(Sts2.Core.Runs.IRunState runState) : Godot.Control
    {
        private readonly Sts2.Core.Runs.IRunState _runState = runState;
        public Sts2.Core.Runs.IRunState State => _runState;
    }
}

namespace MegaCrit.Sts2.Core.HoverTips
{
    public interface IHoverTip;

    public enum HoverTipAlignment { None }

    public record struct HoverTip(string title, string description) : IHoverTip
    {
        public string Title { get; private set; } = title;
        public string Description { get; private set; } = description;
        public string Id { get; set; } = "boss";
        public bool IsSmart { get; set; }
    }
}

namespace MegaCrit.Sts2.Core.Nodes.HoverTips
{
    public static class NHoverTipSet
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IEnumerable<Core.HoverTips.IHoverTip> CreateAndShow(
            Godot.Control owner,
            Core.HoverTips.IHoverTip hoverTip,
            Core.HoverTips.HoverTipAlignment alignment = Core.HoverTips.HoverTipAlignment.None)
            => CreateAndShow(owner, [hoverTip], alignment);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static IEnumerable<Core.HoverTips.IHoverTip> CreateAndShow(
            Godot.Control owner,
            IEnumerable<Core.HoverTips.IHoverTip> hoverTips,
            Core.HoverTips.HoverTipAlignment alignment = Core.HoverTips.HoverTipAlignment.None)
            => hoverTips;
    }
}
