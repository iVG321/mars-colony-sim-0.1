using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>One thing to press on the console: its id, its words, its key letter, its hover, whether it works now and whether it is lit.</summary>
public sealed record DeckKey(string Id, string Label, string Letter, string Tip, bool Enabled = true, bool Lit = false, string? Auto = null) { public bool? On { get; init; } }   // On: it is a switch, and this is how it stands. // Auto: what a right click sends (it goes on by itself); its lamp burns while it does

/// <summary>
/// The bottom strip of the console: one solid machine across the bottom, one height whatever is open (data/console.json). Left: the map and its overlay keys.
/// Middle: the tabs and what they show, or the card of what is picked. Right: the pad of what can be done with it. HALE-9 speaks in his own corner (HaleCard.cs).
/// Nothing here grows a row per colonist or building: the metal redraws on a resize, the words at the HUD's refresh rate.
/// </summary>
public sealed partial class ConsoleDeck : Control
{
    public event Action<string>? KeyPressed;     // a key's id (the pad, the card's keys, the map's keys)
    public event Action<string>? TabPressed;     // colony, goals, build...
    public event Action<string>? NeedPressed;    // a row's building id
    public event Action<Vector2>? MapPressed;    // the minimap: a world x, y (north) to look at

    public MiniMap Map { get; } = new();
    readonly KeyRow _mapKeys = new();
    readonly KeyPad _pad = new();
    readonly DeckBody _body = new();
    Vector2 _laidFor;
    Rect2 _mapWell;

    public float DeckH { get; private set; } = 212;
    public float TotalH => DeckH;

    public DeckBody Body => _body;

    public ConsoleDeck()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureRepeat = TextureRepeatEnum.Enabled;
        Theme = MetalPaint.ConsoleTheme(13);
    }

    public override void _Ready()
    {
        AddChild(Map);
        Map.Pressed += xy => MapPressed?.Invoke(xy);
        _mapKeys.Show(new[] { ("power", "POWER", "Power overlay (P): what each building makes or draws"), ("air", "AIR", "Air overlay (O): each room's O₂ and CO₂"), ("fit", "FIT", "Frame the whole colony") }
            .Select(k => new KeyFace(k.Item1, k.Item2, null, null, MetalPaint.Amber, null, k.Item3)).ToList());
        _mapKeys.Picked += id => KeyPressed?.Invoke(id);
        AddChild(_mapKeys);
        AddChild(_pad);
        _pad.KeyPressed += id => KeyPressed?.Invoke(id);
        AddChild(_body);      // last: the build card it floats over the strip is over the map and the pad too
        _body.TabPressed += t => TabPressed?.Invoke(t);
        _body.NeedPressed += id => NeedPressed?.Invoke(id);
        _body.KeyPressed += id => KeyPressed?.Invoke(id);
        GetViewport().SizeChanged += Relayout;
        Relayout();
    }

    const float Trim = 8, Foot = 4, Post = 12;   // the hazard stripes along the top, the metal under everything, and between the three parts

    void Relayout()
    {
        var view = GetViewportRect().Size;
        if (view == _laidFor) return;
        _laidFor = view;
        DeckH = ConsoleLook.DeckHigh(view);
        AnchorLeft = 0; AnchorRight = 1; AnchorTop = 1; AnchorBottom = 1;
        OffsetLeft = 0; OffsetRight = 0; OffsetTop = -DeckH; OffsetBottom = 0;
        float high = DeckH - Trim - 2 - Foot, y = Trim + 2;
        // the map and the pad go by the height; a narrow window takes from both alike
        float squeeze = Mathf.Clamp(view.X / 1200f, 0.72f, 1);
        float mapW = Mathf.Round(high * 1.08f * squeeze), padW = KeyPad.WideFor(high * 1.15f * Mathf.Max(squeeze, 0.98f));
        float keyH = Mathf.Round(Mathf.Clamp(high * 0.18f, 22, 30));
        _mapWell = new Rect2(5, y, mapW, high - keyH - 2);
        (Map.Position, Map.Size) = (_mapWell.Position + new Vector2(4, 4), _mapWell.Size - new Vector2(8, 8));
        _mapKeys.Position = new Vector2(5, y + high - keyH);
        _mapKeys.Size = new Vector2(mapW, keyH);
        _mapKeys.LayEven(mapW, keyH, 3, keyH < 26 ? 10 : 12);     // three keys alike, as wide as the map
        (_pad.Position, _pad.Size) = (new Vector2(view.X - padW - 5, y), new Vector2(padW, high));
        float cx = 5 + mapW + Post, cw = view.X - padW - 5 - Post - cx;
        (_body.Position, _body.Size) = (new Vector2(cx, y), new Vector2(cw, high));
        _body.Small = view.X < 1500;
        _body.Arrange();
        QueueRedraw();
    }

    public override void _Draw()
    {
        var all = new Rect2(Vector2.Zero, Size);
        MetalPaint.Plate(this, MetalPaint.Chamfer(all, 0), MetalPaint.Steel.Darkened(0.25f), 2f);
        MetalPaint.Hazard(this, new Rect2(0, 1, Size.X, Trim - 2), 9f, 0.8f);
        // the map's worn frame
        DrawRect(_mapWell.Grow(0.5f), new Color(0.02f, 0.02f, 0.02f, 0.85f));
        WornMetal.Plate(this, MetalPaint.Chamfer(_mapWell, 2), new Color(0.62f, 0.605f, 0.585f), new Vector2(3300, 10), 0.8f);
        DrawRect(_mapWell.Grow(-3), new Color(0.02f, 0.02f, 0.02f));
        // the bay the middle lies in, and the posts beside it
        var bay = new Rect2(_body.Position - new Vector2(4, 1), _body.Size + new Vector2(8, 3));
        DrawRect(bay, new Color(0.055f, 0.062f, 0.070f));
        SunkDisplay.Backlight(this, bay);
        DrawLine(bay.Position, new Vector2(bay.End.X, bay.Position.Y), new Color(0, 0, 0, 0.8f), 1.5f);
        foreach (float x in new[] { bay.Position.X - 4, bay.End.X + 4 })
        {
            DrawLine(new Vector2(x, Trim + 4), new Vector2(x, Size.Y - 4), new Color(0, 0, 0, 0.6f), 2f);
            DrawLine(new Vector2(x + 1.5f, Trim + 4), new Vector2(x + 1.5f, Size.Y - 4), new Color(1, 1, 1, 0.10f), 1f);
        }
    }

    public void ShowKeys(IReadOnlyList<DeckKey?> keys) => _pad.Show(keys);

    public void ShowOverlay(string? on) => _mapKeys.Hold(on, false);

    /// <summary>The screen area the deck covers, for keeping world clicks and the camera's frame out from under it.</summary>
    public float TopEdgeY => GetViewportRect().Size.Y - TotalH;
}
