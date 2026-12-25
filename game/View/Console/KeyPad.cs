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
        string word = key.Label.ToUpperInvariant();
        float room = k.Size.X - 10;
        k.FontPx = _font;
        string? under = null;
        if (MetalPaint.Width(MetalPaint.Bold, word, _font) > room && word.IndexOf(' ') > 0)
        {
            var two = MetalPaint.Wrap(MetalPaint.Bold, word, _font, room, 2);
            (word, under) = (two[0], two.Count > 1 ? two[1] : null);
        }
        k.FontPx = Math.Min(MetalPaint.FitSize(MetalPaint.Bold, word, _font, 9, room), under == null ? _font : MetalPaint.FitSize(MetalPaint.Bold, under, _font, 9, room));
        bool still = i >= Fixed;
        k.PrintWord = still;
        k.Letter = key.Letter;
        k.Disabled = !key.Enabled;
        k.Show(word, null, null, MetalPaint.Amber, still ? MetalPaint.InkDim : null, MetalPaint.Tip(key.Tip), under);
        k.Lit = key.Lit;
        k.MouseDefaultCursorShape = key.Enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        k.QueueRedraw();
    }

    void Lay()
    {
        const float gap = 1;
        float high = Mathf.Floor((Size.Y - 2 * gap) / 3), cap = _rows[0].Cap, cell = Mathf.Floor((Size.X - 2 * cap - 2) / 3);
        _font = high < 44 ? 10 : high < 50 ? 11 : 13;
        for (int r = 0; r < 3; r++)
        {
            var strip = _rows[r];
            strip.Position = new Vector2(0, r * (high + gap)); strip.Size = new Vector2(Size.X, high);
            var wells = new List<Rect2>();
            for (int c = 0; c < 3; c++)
            {
                var well = new Rect2(cap + c * (cell + 1) + Frame, Frame, cell - 2 * Frame, high - 2 * Frame);
                var k = _keys[r * 3 + c];
                (k.Position, k.Size) = (well.Position, well.Size);
                if (_now[r * 3 + c] != null) wells.Add(well);
                Face(r * 3 + c);
            }
            strip.Wells(wells);
            strip.QueueRedraw();
        }
    }
}
