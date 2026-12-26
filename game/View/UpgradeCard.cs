using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The upgrades card (the Upgrades key on a building's card): the next tier first, then its slots, and every upgrade that goes on it with what it gives in green, what it costs in amber, what it is
/// made of, and the one button: fit it, or take it out. Words and buttons from Deck.UpgradeRows; the rows are built again only when they say something new.
/// </summary>
public sealed partial class UpgradeCard : ConsoleWindow
{
    public event Action<string>? Pressed;
    readonly VBoxContainer _rows = new() { CustomMinimumSize = new Vector2(W, 0) };
    readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    string _shown = "";
    const float W = 560;

    public UpgradeCard() : base("", closes: true, padding: 12)
    {
        Visible = false; CloseTip = "Close";
        SetAnchorsPreset(LayoutPreset.BottomRight);
        GrowHorizontal = GrowDirection.Begin; GrowVertical = GrowDirection.Begin;
        _rows.AddThemeConstantOverride("separation", 3);
        _scroll.AddChild(_rows);
        Put(_scroll);
        _rows.MinimumSizeChanged += () => Callable.From(Fit).CallDeferred();
    }

    public void Show(ColonySnapshot s, ForecastSnapshot? f, GameData data, BuildingSnap b, float roomH)
    {
        var rows = Deck.UpgradeRows(s, data, b);
        string slots = Deck.SlotWords(data, b);
        var next = Deck.Upgrade(s, data, b);
        var takes = next is { } n0 ? Deck.UpgradeMaterials(s, f, data, n0.To) : Array.Empty<(string Words, bool Here)>();
        string now = string.Join("|", takes.Select(x => x.Words)) + b.Id + slots + next?.To.Id + next?.No + next?.Cost + string.Join("|", rows.Select(r => $"{r.Def.Id}{r.Fitted}{r.Job}{r.No}{r.Verb}"));
        Title = b.Name + (slots.Length > 0 ? $": slots {slots}" : "");
        if (now != _shown)
        {
            _shown = now;
            foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
            if (next is { } up) Next(b, up.To, up.Cost, up.No, takes);
            foreach (var r in rows) Row(r);
        }
        _roomH = roomH;
        Fit();
    }

    float _roomH;

    /// <summary>As tall as its rows, up to the room over the console (again once the wrapped lines know their height).</summary>
    void Fit()
    {
        _scroll.CustomMinimumSize = new Vector2(W + 12, Mathf.Min(_rows.GetCombinedMinimumSize().Y, _roomH));
        Size = Vector2.Zero;
        OffsetRight = -14;
    }

    /// <summary>The next tier, before anything that is fitted: the whole building made better where it stands.</summary>
    void Next(BuildingSnap b, BuildingDef to, string cost, string? no, IReadOnlyList<(string Words, bool Here)> takes)
    {
        var head = new HBoxContainer();
        var name = Line($"Next tier: {to.Name}", 15, MetalPaint.Amber);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(name);
        var key = new Button { Text = "Build it", Disabled = no != null, TooltipText = no ?? "The crew build it over this one, which runs on meanwhile", FocusMode = FocusModeEnum.None };
        key.Pressed += () => Pressed?.Invoke("upgrade:" + b.Id);
        head.AddChild(key);
        _rows.AddChild(head);
        _rows.AddChild(Wrap(to.Blurb, MetalPaint.InkDim));
        _rows.AddChild(Wrap("Takes  " + cost, MetalPaint.InkDim));
        foreach (var (words, here) in takes) _rows.AddChild(Wrap(words, here ? MetalPaint.Green : MetalPaint.Ink));
        if (no != null) _rows.AddChild(Wrap(no, MetalPaint.Amber));
    }

    void Row(UpgradeRow r)
    {
        if (_rows.GetChildCount() > 0) _rows.AddChild(new HSeparator());
        var head = new HBoxContainer();
        var name = Line(r.Def.Label + (r.Def.Global ? "  · once, for the whole colony" : ""), 15, r.Fitted ? MetalPaint.Teal : MetalPaint.Ink);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(name);
        if (r.Fitted && r.Def.Global) head.AddChild(Line("On all of them", 13, MetalPaint.Teal));
        else if (r.Verb is { } verb && r.Press is { } press)
        {
            var key = new Button { Text = verb, Disabled = r.No != null && !r.Job, TooltipText = r.Job ? "The crew stop, and its parts go back to the stores" : r.No ?? (r.Fitted ? "The crew take it off; its parts go back to the stores" : "The crew carry the parts over and fit them. The building runs on"), FocusMode = FocusModeEnum.None };
            key.Pressed += () => Pressed?.Invoke(press);
            head.AddChild(key);
        }
        _rows.AddChild(head);
        _rows.AddChild(Wrap(r.Def.Blurb, MetalPaint.InkDim));
        _rows.AddChild(Wrap("Gives  " + string.Join(" · ", r.Gives), MetalPaint.Green));
        _rows.AddChild(r.Costs.Count > 0 ? Wrap("Costs  " + string.Join(" · ", r.Costs), MetalPaint.Amber) : Wrap("No catch, beyond its parts", MetalPaint.InkDim));
        if (!r.Fitted) _rows.AddChild(Wrap("Takes  " + r.Takes, MetalPaint.InkDim));
        if (r.No != null) _rows.AddChild(Wrap(r.No, MetalPaint.InkFaint));
    }

    static Label Line(string text, int size, Color ink)
    {
        var l = new Label { Text = text };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", ink);
        return l;
    }

    static Label Wrap(string text, Color ink)
    {
        var l = Line(text, 13, ink);
        l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(W, 0);
        return l;
    }
}
