namespace MarsColony.View;

/// <summary>
/// The pad at the console's right end: nine rubber keys in three rows of worn metal. The first two rows are what can be done with the thing that is picked,
/// the last one never changes (roofs, camera, ice view). A key that cannot be pressed now is grey and says why in its hover; a place with no key is a
/// blank plate with its screws in.
/// </summary>
public sealed partial class KeyPad : Control
{
    public event Action<string>? KeyPressed;
    public const int Keys = 9, Fixed = 6;     // from Fixed on: the row that stays
    const float Frame = 3;
    readonly MetalStrip[] _rows = { new(), new(), new() };
    readonly RubberKey[] _keys = new RubberKey[Keys];
    readonly DeckKey?[] _now = new DeckKey?[Keys];
    int _font = 13;

    public KeyPad()
    {
        MouseFilter = MouseFilterEnum.Stop;
        foreach (var r in _rows) { r.Frame = Frame; AddChild(r); }
        for (int i = 0; i < Keys; i++)
        {
            int at = i;
            var k = _keys[i] = new RubberKey { Latches = false, Even = true, Visible = false };
            k.Pressed += () => { if (_now[at] is { Enabled: true } key) KeyPressed?.Invoke(key.Id); };
            k.RightPressed += () => { if (_now[at] is { Auto: { } go }) KeyPressed?.Invoke(go); };
            _rows[i / 3].AddKey(k);
        }
        Resized += Lay;
    }

    public void Show(IReadOnlyList<DeckKey?> keys)
    {
        bool moved = false;
        for (int i = 0; i < Keys; i++)
        {
            var key = i < keys.Count ? keys[i] : null;
            if (key == _now[i]) continue;
            moved |= key == null != (_now[i] == null);
            _now[i] = key;
            Face(i);
        }
        if (moved) Lay();
    }

    void Face(int i)
    {
        var k = _keys[i];
        k.Visible = _now[i] != null;
        if (_now[i] is not { } key) return;
        // two words on two lines where one is too narrow, as they are cut into the pad
        (string word, string? under, k.FontPx) = RubberKey.Cut(key.Label.ToUpperInvariant(), _font, k.Size.X - 8);
        bool still = i >= Fixed;
        k.PrintWord = still;
        k.Letter = key.Letter;
        k.Auto = key.Auto != null ? key.Lit : null;
        k.Disabled = !key.Enabled;
        k.Show(word, null, null, MetalPaint.Amber, still ? MetalPaint.InkDim : null, MetalPaint.Tip(key.Tip), under);
        k.Art = key.On is { } on ? (to, pad, down, ink) => Switch(to, pad, down, key, on) : null;
        k.Lit = key.Lit;
        k.MouseDefaultCursorShape = key.Enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        k.QueueRedraw();
    }

    /// <summary>The on and off of what is picked: a switch in the rubber, how it stands now under it.</summary>
    static void Switch(RubberKey k, Rect2 pad, float down, DeckKey key, bool on)
    {
        float high = Mathf.Round(Mathf.Clamp(pad.Size.Y * 0.40f, 14, 22)), wide = Mathf.Round(Mathf.Min(pad.Size.X - 24, high * 2.1f)), x = Mathf.Round(pad.GetCenter().X - wide / 2);
        int px = MetalPaint.FitSize(MetalPaint.Bold, "POWER OFF", k.FontPx, 8, pad.Size.X - 6);
        float top = Mathf.Round(pad.Position.Y + (pad.Size.Y - high - px - 3) / 2);
        SwitchPaint.Toggle(k, new Rect2(x, top, wide, high), on, 0, true);
        string word = key.Label.ToUpperInvariant();
        MetalPaint.Text(k, MetalPaint.Bold, new Vector2(Mathf.Round(pad.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, word, px) / 2), top + high + px + 2), word, px, on ? MetalPaint.Ink : MetalPaint.InkDim);
        int small = Math.Max(9, k.FontPx - 2);
        MetalPaint.Text(k, MetalPaint.Bold, new Vector2(pad.End.X - 4 - MetalPaint.Width(MetalPaint.Bold, key.Letter, small), pad.Position.Y + small + 1), key.Letter, small, MetalPaint.Amber);
    }

    /// <summary>About this wide, so that three keys alike fill it.</summary>
    public static float WideFor(float wide) { float side = 2 * MetalStrip.CapLight + 2; return side + 3 * Mathf.Round((wide - side) / 3); }

    void Lay()
    {
        const float gap = 1;
        float all = Size.Y - 2 * gap, high = Mathf.Floor(all / 3), cap = _rows[0].Cap, cell = Mathf.Floor((Size.X - 2 * cap - 2) / 3);
        _font = high < 44 ? 10 : high < 50 ? 11 : 13;
        for (int r = 0; r < 3; r++)
        {
            var strip = _rows[r];
            // the three of them end where the console's other parts do: a pixel left over goes to a row
            float top = Mathf.Round(all * r / 3) + r * gap;
            high = Mathf.Round(all * (r + 1) / 3) + r * gap - top;
            strip.Position = new Vector2(0, top); strip.Size = new Vector2(Size.X, high);
            List<Rect2> wells = new(), blanks = new();
            for (int c = 0; c < 3; c++)
            {
                var well = new Rect2(cap + c * (cell + 1) + Frame, Frame, cell - 2 * Frame, high - 2 * Frame);
                var k = _keys[r * 3 + c];
                (k.Position, k.Size) = (well.Position, well.Size);
                if (_now[r * 3 + c] != null) wells.Add(well); else blanks.Add(well.Grow(Frame));
                Face(r * 3 + c);
            }
            strip.Blanks = blanks;
            strip.Wells(wells);
            strip.QueueRedraw();
        }
    }
}
