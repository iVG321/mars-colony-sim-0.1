namespace MarsColony.View;

/// <summary>A label on the map: the words and the point they hang over. Draws nothing itself; WorldText draws every one.</summary>
public sealed partial class WorldTag : Node3D
{
    public string Text = "";
    public Color Modulate = Colors.White;
    /// <summary>Who keeps their spot when two want it: higher stays, lower moves up.</summary>
    public int Priority;
    internal static readonly List<WorldTag> All = new();
    public override void _EnterTree() => All.Add(this);
    public override void _ExitTree() => All.Remove(this);
}

/// <summary>
/// All the words over the map, drawn flat on the screen under the console: one small size at any zoom or lens (the console's type),
/// and never on top of each other. A label that would cover another moves up above it (the old game's nudge).
/// </summary>
public sealed partial class WorldText : CanvasLayer
{
    public const int FontPx = 14;
    const int OutlinePx = 5;
    const float GapPx = 2;

    readonly Control _sheet = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly List<WorldTag> _shown = new();
    readonly List<Rect2> _taken = new();
    readonly List<(string Text, Color Colour, Rect2 Box)> _placed = new();

    public WorldText()
    {
        Layer = 0;                // under the console (layer 1)
        ProcessPriority = 1000;   // after the camera and the tags have moved this frame
    }

    public override void _Ready()
    {
        AddChild(_sheet);
        _sheet.Draw += Paint;
    }

    public override void _Process(double delta)
    {
        _placed.Clear();
        _taken.Clear();
        _shown.Clear();
        var view = GetViewport();
        var cam = view.GetCamera3D();
        if (cam != null)
        {
            foreach (var t in WorldTag.All)
                if (t.GetViewport() == view && t.Text.Length > 0 && t.IsVisibleInTree() && !cam.IsPositionBehind(t.GlobalPosition)) _shown.Add(t);
            _shown.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            var screen = view.GetVisibleRect();
            foreach (var t in _shown)
            {
                var at = cam.UnprojectPosition(t.GlobalPosition);
                var size = MetalPaint.Face.GetMultilineStringSize(t.Text, HorizontalAlignment.Left, -1, FontPx);
                var box = new Rect2(at.X - size.X / 2, at.Y - size.Y, size.X, size.Y);
                if (!screen.Intersects(box)) continue;
                for (int i = 0; i < _taken.Count; i++)
                {
                    if (!box.Intersects(_taken[i].Grow(GapPx))) continue;
                    box.Position = new Vector2(box.Position.X, _taken[i].Position.Y - box.Size.Y - GapPx - 0.5f);
                    i = -1;   // the new spot may touch an earlier one
                }
                _taken.Add(box);
                _placed.Add((t.Text, t.Modulate, box));
            }
        }
        _sheet.QueueRedraw();
    }

    void Paint()
    {
        var ink = new Color(0, 0, 0, 0.85f);
        foreach (var (text, colour, box) in _placed)
        {
            var baseline = box.Position + new Vector2(0, MetalPaint.Face.GetAscent(FontPx));
            _sheet.DrawMultilineStringOutline(MetalPaint.Face, baseline, text, HorizontalAlignment.Center, box.Size.X, FontPx, -1, OutlinePx, ink);
            _sheet.DrawMultilineString(MetalPaint.Face, baseline, text, HorizontalAlignment.Center, box.Size.X, FontPx, -1, colour);
        }
    }
}
