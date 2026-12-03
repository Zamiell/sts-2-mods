using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace VisibleEraser;

// Draws a circle under the mouse showing the area an eraser stroke covers, while the local player is erasing.
// Uses a plain Control with signal handlers because mod assemblies are built without Godot's source generators,
// so virtual overrides such as _Draw and _Process on a custom node subclass would never be called.
internal sealed class EraserPreview
{
    private const float FallbackViewportScale = 2f;
    private const float OutlineWidth = 2f;
    private static readonly Color FillColor = new(1f, 1f, 1f, 0.12f);
    private static readonly Color OutlineColor = new(1f, 1f, 1f, 0.9f);
    private static readonly Color ShadowColor = new(0f, 0f, 0f, 0.6f);

    private static readonly AccessTools.FieldRef<NMapDrawings, bool> Initialized =
        AccessTools.FieldRefAccess<NMapDrawings, bool>("_initialized");

    private static readonly AccessTools.FieldRef<NMapDrawings, PackedScene> LineEraseScene =
        AccessTools.FieldRefAccess<NMapDrawings, PackedScene>("_lineEraseScene");

    private readonly NMapDrawings _drawings;
    private readonly Control _overlay;
    private readonly float _eraserWidth;
    private SceneTree? _tree;

    private EraserPreview(NMapDrawings drawings, float eraserWidth)
    {
        _drawings = drawings;
        _eraserWidth = eraserWidth;
        _overlay = new Control
        {
            Name = "VisibleEraserPreview",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = 1,
            Visible = false,
        };
        // Godot culls a Control's drawing to its own rect, so a zero-size overlay would never be seen.
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.Draw += OnDraw;
        _overlay.TreeEntered += OnTreeEntered;
        _overlay.TreeExiting += OnTreeExiting;
    }

    internal static void Attach(NMapDrawings drawings)
    {
        // Eraser width in the drawing subviewport, after this mod's multiplier.
        var line = LineEraseScene(drawings).Instantiate<Line2D>();
        var width = line.Width * EraserSize.WidthMultiplier;
        line.Free();
        drawings.AddChild(new EraserPreview(drawings, width)._overlay);
    }

    private void OnTreeEntered()
    {
        _tree = _overlay.GetTree();
        _tree.ProcessFrame += OnProcessFrame;
    }

    private void OnTreeExiting()
    {
        if (_tree != null)
        {
            _tree.ProcessFrame -= OnProcessFrame;
            _tree = null;
        }
    }

    private void OnProcessFrame()
    {
        var show = ShouldShow();
        if (show)
        {
            _overlay.MoveToFront();
            _overlay.QueueRedraw();
        }
        else if (_overlay.Visible)
        {
            _overlay.QueueRedraw();
        }
        _overlay.Visible = show;
    }

    private bool ShouldShow()
    {
        if (!Initialized(_drawings) || !_drawings.IsVisibleInTree())
        {
            return false;
        }
        // Controller and keyboard erasing move their own cursor, not the mouse.
        if (NControllerManager.Instance?.IsUsingDirectionalNavigation == true)
        {
            return false;
        }
        return _drawings.GetLocalDrawingMode() == DrawingMode.Erasing;
    }

    private void OnDraw()
    {
        var radius = _eraserWidth * 0.5f * ViewportScale();
        var center = _overlay.GetLocalMousePosition();
        _overlay.DrawCircle(center, radius, FillColor, filled: true, antialiased: true);
        _overlay.DrawArc(center, radius + OutlineWidth, 0f, Mathf.Tau, 64, ShadowColor, OutlineWidth, antialiased: true);
        _overlay.DrawArc(center, radius, 0f, Mathf.Tau, 64, OutlineColor, OutlineWidth, antialiased: true);
    }

    // Lines are drawn into a lower-resolution subviewport that is stretched over the map; convert its units to ours.
    private float ViewportScale()
    {
        foreach (var child in _drawings.GetChildren())
        {
            if (child is Control playerDrawing
                && playerDrawing.GetNodeOrNull<SubViewport>("DrawViewport") is { } viewport
                && playerDrawing.GetNodeOrNull<Control>("DrawViewportTextureRect") is { } texture
                && viewport.Size.X > 0)
            {
                return texture.Size.X / viewport.Size.X;
            }
        }
        return FallbackViewportScale;
    }
}
