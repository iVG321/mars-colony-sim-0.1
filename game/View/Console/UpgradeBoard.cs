using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The upgrades of the picked building as picture tiles, always on its card: the next tier first, twice as wide with a gold edge, then every upgrade that goes on it. Under each picture a strip
/// of lights: green, it is on; amber, it is picked; filling, the crew are at it; dark, not there. A press opens its plate (UpgradePlate). Sizes from data/console.json "upgrades".
/// It draws only when something on it changes.
/// </summary>
public sealed partial class UpgradeBoard : Control
{
    /// <summary>A tile was pressed: "tile:ID".</summary>
    public event Action<string>? Pressed;

    static readonly TileLook L = ConsoleLook.Tiles;
    static readonly CardLook G = ConsoleLook.Card;
    readonly List<RubberKey> _keys = new();
    readonly List<string> _said = new();
    UpgradeTiles? _all;
    string? _open;
    string _laid = "";
    /// <summary>Narrower tiles, where the card is short of room.</summary>
    public bool Tight { get; set; }

    public UpgradeBoard()
    {
        MouseFilter = MouseFilterEnum.Pass;
        Resized += Lay;
    }

    /// <summary>A tile's size for glass this high: two rows of them under the head.</summary>
    static Vector2 Tile(float inner, bool tight)
    {
        float high = Mathf.Floor((inner - G.First - L.Gap) / 2);
        return new Vector2(Mathf.Round(high * (tight ? L.Tight : L.Wide)), high);
    }
    static int Cells(UpgradeTiles all) => all.Tiles.Sum(t => t.Next ? 2 : 1);
    static int Across(UpgradeTiles all) => Math.Max(L.LeastAcross, (Cells(all) + 1) / 2);
    /// <summary>How wide all the tiles stand on glass this high.</summary>
    public static float Want(UpgradeTiles all, float inner, bool tight = false) => Across(all) * (Tile(inner, tight).X + L.Gap) - L.Gap;

    /// <summary>The middle of an open tile, from the left of the board; null: it is not here.</summary>
    public float? At(string id)
    {
        if (_all == null) return null;
        for (int i = 0; i < _all.Tiles.Count && i < _keys.Count; i++) if (_all.Tiles[i].Id == id) return _keys[i].Position.X + _keys[i].Size.X / 2;
        return null;
    }

    public void Show(UpgradeTiles all, string? open)
    {
        bool slots = _all == null || (_all.Used, _all.Slots) != (all.Used, all.Slots);
        (_all, _open) = (all, open);
        while (_keys.Count < all.Tiles.Count)
        {
            int at = _keys.Count;
            var k = new RubberKey { Latches = false };
            k.Pressed += () => { if (_all is { } a && at < a.Tiles.Count) Pressed?.Invoke("tile:" + a.Tiles[at].Id); };
            _keys.Add(k); _said.Add("");
            AddChild(k);
        }
        Lay();
        for (int i = 0; i < all.Tiles.Count; i++)
        {
            var t = all.Tiles[i];
            bool lit = t.Id == open;
            string says = $"{t.Id}|{t.State}|{Lamps(t)}|{lit}|{t.Note}|{t.Keys[0].No}";
            if (says == _said[i]) continue;
            _said[i] = says;
            _keys[i].TooltipText = MetalPaint.Tip(string.Join("\n", new[] { $"{t.Label}: {char.ToLowerInvariant(t.Note[0]) + t.Note[1..]}", t.Blurb, t.Keys[0].No ?? "" }.Where(x => x.Length > 0)));
            _keys[i].Screen = (on, well, s, h) => Paint(on, well, s, h, t, lit);
        }
        if (slots) QueueRedraw();
    }

    /// <summary>How many of its lights the crew have lit.</summary>
    static int Lamps(UpgradeTile t) => (int)Math.Floor(t.Done * L.Lamps + 1e-6);

    void Lay()
    {
        if (_all is not { } all) return;
        string laid = $"{Size}|{Tight}|{string.Join("", all.Tiles.Select(t => t.Next ? 'n' : '-'))}";
        if (laid == _laid) return;
        _laid = laid;
        var one = Tile(Size.Y, Tight);
        int across = Across(all), cell = 0;
        for (int i = 0; i < _keys.Count; i++)
        {
            var k = _keys[i];
            _said[i] = "";
            k.Visible = i < all.Tiles.Count;
            if (!k.Visible) continue;
            int wide = all.Tiles[i].Next ? 2 : 1;
            (k.Position, k.Size) = (Spot(cell, across, one), new Vector2(wide * (one.X + L.Gap) - L.Gap, one.Y));
            cell += wide;
        }
        QueueRedraw();
    }

    static Vector2 Spot(int cell, int across, Vector2 one) => new(cell % across * (one.X + L.Gap), G.First + cell / across * (one.Y + L.Gap));

    public override string _GetTooltip(Vector2 at)
        => at.Y < G.First && _all is { Slots: > 0 } a ? MetalPaint.Tip($"Slots: {a.Used} of {a.Slots} used. Some upgrades take a slot, and a used one is free again once its upgrade is taken out") : "";

    public override void _Draw()
    {
        if (_all is not { } all) return;
        float head = MetalPaint.Text(this, MetalPaint.Caps, new Vector2(0, G.Title), "UPGRADES", 11, MetalPaint.InkFaint);
        if (all.Slots > 0)
        {
            // a light a slot, amber once it is taken
            float light = Mathf.Clamp(Mathf.Floor((Size.X - head - 8) / all.Slots) - 3, 4, L.SlotWide), x = Size.X - all.Slots * (light + 3) + 3;
            for (int i = 0; i < all.Slots; i++) Lamp(this, new Rect2(x + i * (light + 3), G.Title - 6, light, 4), i < all.Used ? L.Picked : null);
            float w = MetalPaint.Width(MetalPaint.Caps, "SLOTS", 11);
            if (x - w - 6 > head + 10) MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x - w - 6, G.Title), "SLOTS", 11, MetalPaint.InkFaint);
        }
        // the places nothing goes in: blank plates, so the block of tiles is always whole
        var one = Tile(Size.Y, Tight);
        int across = Across(all);
        for (int c = Cells(all); c < across * 2; c++)
        {
            var r = new Rect2(Spot(c, across, one), one);
            DrawRect(r, new Color(1, 1, 1, 0.018f));
            DrawRect(r.Grow(-0.5f), new Color(1, 1, 1, 0.07f), false, 1);
            foreach (var at in new[] { new Vector2(6, 6), new Vector2(one.X - 6, 6), new Vector2(6, one.Y - 6), new Vector2(one.X - 6, one.Y - 6) }) DrawCircle(r.Position + at, 1.5f, new Color(1, 1, 1, 0.13f), true, -1, true);
        }
    }

    /// <summary>One light: dark, or lit with a little of it spilling over.</summary>
    static void Lamp(CanvasItem on, Rect2 r, Color? lit)
    {
        if (lit is not { } ink) { on.DrawRect(r, new Color(1, 1, 1, 0.15f)); return; }
        on.DrawRect(r.Grow(2), ink with { A = 0.13f });
        on.DrawRect(r.Grow(1), ink with { A = 0.25f });
        on.DrawRect(r, ink);
        on.DrawRect(new Rect2(r.Position + new Vector2(1, 1), new Vector2(r.Size.X - 2, 1)), ink.Lerp(Colors.White, 0.55f));
    }

    static void Paint(CanvasItem on, Rect2 well, float s, float hover, UpgradeTile t, bool open)
    {
        bool can = t.State is not (TileState.Blocked or TileState.Locked), job = t.State is TileState.Fitting or TileState.ComingOut;
        on.DrawRect(well, L.Screen.Lerp(Colors.White, 0.07f * hover));
        SunkDisplay.Backlight(on, well, 1.4f);
        // the picture over the strip of lights
        float foot = L.LampHigh + 5;
        var room = new Rect2(well.Position + new Vector2(3, 2 + s), well.Size - new Vector2(6, 3 + foot));
        var tint = !can ? L.DimTint : t.State == TileState.Fitted || job || open ? Colors.White : L.OpenTint;
        tint = tint.Lerp(Colors.White, can ? 0.6f * hover : open ? 0.5f : 0.25f * hover);
        if (t.Next)
        {
            var pic = new Rect2(well.Position + new Vector2(2, 2), new Vector2(1, 1) * Mathf.Min(well.Size.Y - 4, Mathf.Max(28, well.Size.X - 64)));   // a narrow tile gives the name its room
            UpgradePics.Draw(on, pic, t, tint);
            float x = pic.End.X + 6, wide = well.End.X - x - 5, y = well.Position.Y + 13 + s;
            bool two = well.Size.Y > 50;     // a low tile has room for its name only: the gold edge says the rest
            if (!two) y -= 14;
            else MetalPaint.Text(on, MetalPaint.Caps, new Vector2(x, y), job ? "BUILDING" : "NEXT TIER", MetalPaint.FitSize(MetalPaint.Caps, "NEXT TIER", 10, 8, wide), L.Gold with { A = can ? 1 : 0.75f });
            foreach (var line in MetalPaint.Wrap(MetalPaint.Bold, t.Label, L.NamePx, wide, 2)) MetalPaint.Text(on, MetalPaint.Bold, new Vector2(x, y += L.NamePx + 1), line, L.NamePx, can ? MetalPaint.Ink : MetalPaint.InkDim);
            Strip(new Rect2(x, well.End.Y - foot, wide, L.LampHigh));
        }
        else
        {
            float side = Mathf.Min(room.Size.X, room.Size.Y);
            UpgradePics.Draw(on, new Rect2((room.GetCenter() - new Vector2(side, side) / 2).Round(), new Vector2(side, side)), t, tint);
            Strip(new Rect2(well.Position.X + 5, well.End.Y - foot, well.Size.X - 10, L.LampHigh));
            if (job)
            {
                // a band across the picture says which way it goes
                var band = new Rect2(well.Position.X, well.End.Y - foot - 15, well.Size.X, 12);
                bool down = t.State == TileState.ComingOut;
                on.DrawRect(band, new Color(0.03f, 0.03f, 0.03f, 0.86f));
                string word = down ? "TAKING OUT" : "FITTING";
                int px = MetalPaint.FitSize(MetalPaint.Bold, word, 10, 7, band.Size.X - 4);
                MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(band.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, word, px) / 2), band.Position.Y + 9.5f), word, px, down ? L.Out : L.Fitting);
            }
        }
        if (t.State == TileState.Locked) MetalPaint.Padlock(on, new Vector2((t.Next ? well.Position.X + Mathf.Min(well.Size.Y, Mathf.Max(32, well.Size.X - 60)) : well.End.X) - 9, well.Position.Y + 9), MetalPaint.InkDim);
        // open: an amber edge; the next tier's is always gold
        var edge = open ? L.Picked : t.Next ? L.Gold with { A = can ? 0.75f : 0.45f } : new Color(1, 1, 1, (can ? 0.20f : 0.12f) + 0.35f * hover);
        if (open) on.DrawRect(well.Grow(1.5f), edge with { A = 0.25f }, false, 1);
        on.DrawRect(well.Grow(open ? -1 : -0.5f), edge, false, open ? 2 : 1);

        void Strip(Rect2 r)
        {
            int n = L.Lamps, done = Lamps(t);
            float x = r.Position.X, each = (r.Size.X - (n - 1) * 3) / n;
            for (int i = 0; i < n; i++)
            {
                float from = Mathf.Round(x + i * (each + 3)), to = Mathf.Round(x + i * (each + 3) + each);
                Color? ink = t.State switch
                {
                    TileState.Fitted => L.On,
                    TileState.Fitting => i <= done ? L.Fitting : null,        // the one they are at burns as well
                    TileState.ComingOut => i < n - done ? L.Out : null,
                    _ => open ? L.Picked : null,
                };
                Lamp(on, new Rect2(from, r.Position.Y, to - from, r.Size.Y), ink);
            }
        }
    }
}

/// <summary>The upgrades' pictures (game/art, by the path Advice gives). One without a file yet has its name on the tile, so it still says what it is.</summary>
public static class UpgradePics
{
    static readonly Dictionary<string, Texture2D?> _pics = new(StringComparer.Ordinal);
    /// <summary>A picture by its path under game/art, without .png; null: nobody has painted it yet.</summary>
    public static Texture2D? Of(string name)
    {
        if (_pics.TryGetValue(name, out var tex)) return tex;
        string path = $"res://art/{name}.png";
        if (ResourceLoader.Exists(path)) return _pics[name] = GD.Load<Texture2D>(path);
        // just painted and not imported yet: as the file is
        string file = ProjectSettings.GlobalizePath(path);
        return _pics[name] = name.Length > 0 && System.IO.File.Exists(file) && Image.LoadFromFile(file) is { } raw && raw.GenerateMipmaps() == Error.Ok ? ImageTexture.CreateFromImage(raw) : null;
    }

    public static void Draw(CanvasItem on, Rect2 at, UpgradeTile t, Color tint)
    {
        if (Of(t.Picture) is { } tex) { on.DrawTextureRect(tex, at, false, tint); return; }
        if (t.Next) return;    // its name stands beside the picture
        int px = 10;
        var lines = MetalPaint.Wrap(MetalPaint.Bold, t.Label, px, at.Size.X + 8, 3);
        float y = at.GetCenter().Y - lines.Count * (px + 1) / 2f + px - 1;
        foreach (var line in lines) { MetalPaint.Text(on, MetalPaint.Bold, new Vector2(Mathf.Round(at.GetCenter().X - MetalPaint.Width(MetalPaint.Bold, line, px) / 2), y), line, px, MetalPaint.Ink * tint); y += px + 1; }
    }
}
