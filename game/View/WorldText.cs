namespace MarsColony.View;

/// <summary>A label on the map: the words and the point they hang over. Draws nothing itself; WorldText draws every one.</summary>
public sealed partial class WorldTag : Node3D
{
    public string Text = "";
    public Color Modulate = Colors.White;
    /// <summary>Who keeps their spot when two want it: higher stays, lower moves up.</summary>
    public int Priority;
    /// <summary>A plate behind the words and a line down to the thing: for a tag that stands over a building.</summary>
    public bool Stem;
    /// <summary>A small plate lying on the thing itself, with a dot of its colour (the dot alone when crowded): a quiet word where nothing is wrong.</summary>
    public bool Chip;
    /// <summary>This many small figures after the words: who is at work there.</summary>
    public int People;
    internal static readonly List<WorldTag> All = new();
    public override void _EnterTree() => All.Add(this);
    public override void _ExitTree() => All.Remove(this);
}

/// <summary>
/// All the words over the map, drawn flat on the screen under the console: one small size at any zoom or lens (the console's type),
/// and never on top of each other. A label that would cover another moves up above it (the old game's nudge); a chip shrinks to its dot.
/// </summary>
public sealed partial class WorldText : CanvasLayer
{
    public const int FontPx = 14, ChipPx = 12;
    const float ChipDotPx = 12;   // the room the dot takes at the chip's left
    const float DotPx = 5;        // a chip with no room for its words: its dot and a dark rim (radius)
    const int OutlinePx = 5;
    const float GapPx = 2;
    const float FigurePx = 10;    // a figure's room after the words

    static readonly StyleBoxFlat ChipPlate = new() { BgColor = new Color(0.055f, 0.07f, 0.085f, 0.66f), CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 };

    readonly Control _sheet = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    readonly List<WorldTag> _shown = new();
    readonly List<Rect2> _taken = new();
    readonly List<(string Text, Color Colour, Rect2 Box, Vector2? Foot, bool Chip, int People)> _placed = new();

    /// <summary>The dials over rooms that are opening: placed first, the words keep off them.</summary>
    public HatchDials? Dials;
    /// <summary>The ice on the map: placed last, clear of the words.</summary>
    public IceTags? Ice;
    /// <summary>Where the ice tags may stand (the map between the console's strips), HALE-9's corner, and the pointer while it is on the map.</summary>
    public (Rect2 Free, Rect2 Corner, Vector2? Pointer) IceRoom;
    /// <summary>How far the camera looks from (m).</summary>
    public float ViewM;

    public WorldText()
    {
        Layer = -1;               // under the console (layer 1) and the line of news (layer 0)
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
            Dials?.Place(cam, view.GetVisibleRect(), ViewM, delta, _taken);
            foreach (var t in WorldTag.All)
                if (t.GetViewport() == view && t.Text.Length > 0 && t.IsVisibleInTree() && !cam.IsPositionBehind(t.GlobalPosition)) _shown.Add(t);
            _shown.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            var screen = view.GetVisibleRect();
            foreach (var t in _shown)
            {
                var at = cam.UnprojectPosition(t.GlobalPosition);
                var size = MetalPaint.Face.GetMultilineStringSize(t.Text, HorizontalAlignment.Left, -1, t.Chip ? ChipPx : FontPx);
                var box = new Rect2(at.X - size.X / 2, at.Y - size.Y, size.X, size.Y);
                if (t.Stem) box = new Rect2(box.Position.X - 7, box.Position.Y - 16, box.Size.X + 14 + (t.People > 0 ? t.People * FigurePx + 4 : 0), box.Size.Y + 4);
                if (t.Chip) box = new Rect2(at.X - (size.X + ChipDotPx + 10) / 2, at.Y - size.Y / 2 - 1, size.X + ChipDotPx + 10, size.Y + 2);
                if (!screen.Intersects(box)) continue;
                string text = t.Text;
                if (t.Chip && Covers(box))   // no room for the words from this far out: only the dot, still on its building
                {
                    text = "";
                    box = new Rect2(at.X - DotPx, at.Y - DotPx, DotPx * 2, DotPx * 2);
                }
                for (int i = 0; i < _taken.Count && !t.Chip; i++)
                {
                    if (!box.Intersects(_taken[i].Grow(GapPx))) continue;
                    box.Position = new Vector2(box.Position.X, _taken[i].Position.Y - box.Size.Y - GapPx - 0.5f);
                    i = -1;   // the new spot may touch an earlier one
                }
                _taken.Add(box);
                _placed.Add((text, t.Modulate, box, t.Stem ? at : null, t.Chip, t.People));
            }
            Ice?.Place(cam, screen.Size, IceRoom.Free, IceRoom.Corner, _taken, IceRoom.Pointer);
        }
        _sheet.QueueRedraw();
    }

    readonly Dictionary<Color, StyleBoxFlat> _bodies = new();
    StyleBoxFlat Body(Color c) => _bodies.TryGetValue(c, out var b) ? b : _bodies[c] = new StyleBoxFlat { BgColor = c, CornerRadiusTopLeft = 3, CornerRadiusTopRight = 3 };

    bool Covers(Rect2 box)
    {
        foreach (var r in _taken) if (box.Intersects(r.Grow(GapPx))) return true;
        return false;
    }

    void Paint()
    {
        var ink = new Color(0, 0, 0, 0.85f);
        Ice?.Paint(_sheet);
        Dials?.Paint(_sheet);
        foreach (var (_, colour, box, foot, _, _) in _placed)
            if (foot is { } ft) _sheet.DrawLine(new Vector2(ft.X, box.End.Y), ft, colour with { A = 0.6f }, 1.5f);
        foreach (var (text, colour, box, foot, chip, people) in _placed)
        {
            if (chip && text.Length == 0)
            {
                _sheet.DrawCircle(box.GetCenter(), DotPx, ChipPlate.BgColor, antialiased: true);
                _sheet.DrawCircle(box.GetCenter(), 3, colour, antialiased: true);
                continue;
            }
            if (chip)
            {
                _sheet.DrawStyleBox(ChipPlate, box);
                _sheet.DrawCircle(new Vector2(box.Position.X + 9, box.GetCenter().Y), 3, colour, antialiased: true);
                MetalPaint.Text(_sheet, MetalPaint.Face, box.Position + new Vector2(5 + ChipDotPx, MetalPaint.Face.GetAscent(ChipPx) + 1), text, ChipPx, MetalPaint.Ink with { A = 0.9f });
                continue;
            }
            if (foot != null)
            {
                _sheet.DrawRect(box, new Color(0.055f, 0.07f, 0.085f, 0.82f));
                _sheet.DrawRect(new Rect2(box.Position.X, box.Position.Y, 3, box.Size.Y), colour);
                MetalPaint.Text(_sheet, MetalPaint.Face, box.Position + new Vector2(8, MetalPaint.Face.GetAscent(FontPx) + 2), text, FontPx, colour);
                for (int k = 0; k < people; k++)
                {
                    // a head and shoulders, in the ink of the words
                    var at = new Vector2(box.End.X - 3 - (people - k - 0.5f) * FigurePx, box.GetCenter().Y);
                    _sheet.DrawCircle(at + new Vector2(0, -4), 2.6f, colour, antialiased: true);
                    _sheet.DrawStyleBox(Body(colour), new Rect2(at + new Vector2(-3.7f, -0.6f), 7.4f, 6.6f));
                }
                continue;
            }
            var baseline = box.Position + new Vector2(0, MetalPaint.Face.GetAscent(FontPx));
            _sheet.DrawMultilineStringOutline(MetalPaint.Face, baseline, text, HorizontalAlignment.Center, box.Size.X, FontPx, -1, OutlinePx, ink);
            _sheet.DrawMultilineString(MetalPaint.Face, baseline, text, HorizontalAlignment.Center, box.Size.X, FontPx, -1, colour);
        }
    }
}
