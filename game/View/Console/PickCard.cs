using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The card of whatever is picked, the same for a building, a person, a rover and a site: its picture, its name and state, two keys, up to three panels
/// sunk into the metal, and the tiles of its upgrades. A panel longer than the console is high scrolls. The words and the panels come from Advice (DeckCard).
/// </summary>
public sealed partial class PickCard : Control
{
    public event Action<string>? KeyPressed;
    public event Action<string>? Picked;

    static readonly CardLook G = ConsoleLook.Card;
    const int Most = 3;
    const float TableWide = 186;
    readonly MetalStrip _keyStrip = new() { Frame = 3 };
    readonly CardMetal _metal = new() { ShowBehindParent = true };
    /// <summary>From one glass to the next: the frame of each and a line between them.</summary>
    static readonly float Gap = 2 * G.Frame + 1;
    readonly RubberKey[] _keys = { new() { Latches = false, Even = true, LetterBeside = true }, new() { Latches = false, Even = true, LetterBeside = true } };
    readonly DeckKey?[] _now = new DeckKey?[2];
    readonly Panel[] _panels = new Panel[Most];
    readonly UpgradeBoard _fits = new() { Visible = false };
    readonly Control _fitGlass = new() { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
    readonly PriorityGate _gate = new() { Visible = false };
    DeckCard? _card;
    Texture2D? _thumb, _face;
    string? _thumbPath;
    string _laid = "", _of = "";
    bool _lone;
    IReadOnlyList<DeckPanel> _shown = Array.Empty<DeckPanel>();
    bool Small => Size.X < 1100;

    public Func<int, Texture2D?>? FaceOf { set { foreach (var p in _panels) p.Columns.FaceOf = value; } }
    /// <summary>Where the picked building's places are, from the left of the card; null: it has none.</summary>
    public float? SeatsAt => _panels.Where(p => p.Visible && p.Columns.SeatsAt != null).Select(p => (float?)(p.Position.X + p.Columns.SeatsAt!.Value)).FirstOrDefault();

    /// <summary>The middle of an upgrade's tile, from the left of the card; null: it has no such tile.</summary>
    public float? TileAt(string id) => _fits.Visible && _fits.At(id) is { } x ? _fits.Position.X + x : null;

    public PickCard()
    {
        MouseFilter = MouseFilterEnum.Pass;
        AddChild(_metal);
        AddChild(_keyStrip);
        for (int i = 0; i < _keys.Length; i++)
        {
            int at = i;
            _keys[i].Pressed += () => { if (_now[at] is { Enabled: true } k) KeyPressed?.Invoke(k.Id); };
            _keyStrip.AddKey(_keys[i]);
        }
        for (int i = 0; i < Most; i++)
        {
            var p = _panels[i] = new Panel { Visible = false };
            p.Columns.Picked += id => Picked?.Invoke(id);
            p.Columns.KeyPressed += id => KeyPressed?.Invoke(id);
            AddChild(p);
        }
        _fitGlass.Draw += () => SunkDisplay.Glass(_fitGlass, new Rect2(Vector2.Zero, _fitGlass.Size));
        AddChild(_fitGlass);
        AddChild(_fits);
        AddChild(_metal.Over);
        _fits.Pressed += id => KeyPressed?.Invoke(id);
        AddChild(_gate);
        _gate.Put += band => KeyPressed?.Invoke("level:" + band);
        Resized += () => { _laid = ""; Lay(); };
    }

    public void Show(DeckCard card, string? thumb, IReadOnlyList<DeckKey?> keys, Texture2D? face = null, string? tile = null)
    {
        _card = card;
        _lone = keys.Count == 1;
        // a small window has no room for three narrow lists beside the upgrades: the last two stand under each other
        _shown = Small && card.Upgrades != null && card.Panels.Count == 3 && card.Panels.All(p => p.Columns.All(c => c.Tiles == null && c.Seats == null))
            ? new[] { card.Panels[0], new DeckPanel(card.Panels[1].Columns.Concat(card.Panels[2].Columns).ToList(), 1.2) } : card.Panels;
        _face = face;
        if (thumb != _thumbPath)
        {
            _thumbPath = thumb;
            _thumb = thumb != null && ResourceLoader.Exists(thumb) ? GD.Load<Texture2D>(thumb) : null;
        }
        for (int i = 0; i < _keys.Length; i++) _now[i] = i < keys.Count ? keys[i] : null;
        foreach (var p in _panels) p.Columns.Small = Small;
        if (_of != card.Kind + ":" + card.Title) { Array.Clear(_need); _close = false; }
        // words that grew past their glass: the widths are shared out again, and never taken back while this card is up
        else if (_roomy && _shown.Select((p, i) => i >= Most || !_panels[i].Visible || !Lists(p) || _panels[i].Columns.Fits(p.Columns, _panels[i].Size.X - 2 * G.Side, ListHigh)).Contains(false)) _laid = "";
        Lay();
        for (int i = 0; i < _keys.Length; i++)
        {
            var k = _keys[i];
            if (_now[i] is not { } key) continue;
            k.Disabled = !key.Enabled;
            // two lines only where the key is high enough for them
            string label = key.Label.ToUpperInvariant();
            int px = Small ? 11 : 13;
            (string word, string? under, k.FontPx) = k.Size.Y >= 2 * px + 2 ? RubberKey.Cut(label, px, k.Size.X - 12) : (label, null, MetalPaint.FitSize(MetalPaint.Bold, label, px, 8, k.Size.X - 8));
            // the letter stands beside the word or not at all: it is in the hover too
            k.Letter = key.Letter.Length > 0 && (k.Size.X - MetalPaint.Width(MetalPaint.Bold, word, k.FontPx)) / 2 < MetalPaint.Width(MetalPaint.Bold, key.Letter, k.FontPx) + 11 ? "" : key.Letter;
            k.Show(word, null, null, MetalPaint.Amber, null, MetalPaint.Tip(key.Tip), under);
            k.Lit = key.Lit;
            k.QueueRedraw();
        }
        string of = card.Kind + ":" + card.Title;
        for (int i = 0; i < Most; i++) if (i < _shown.Count) _panels[i].Show(_shown[i].Columns, Small, of != _of);
        _gate.Visible = card.Lever != null;
        if (card.Lever is { } lever) { _gate.Small = Small; _gate.Narrow = Words.Wide < 160; _gate.Show(lever, of != _of); PlaceGate(); }
        _of = of;
        if (card.Upgrades is { } ups) _fits.Show(ups, tile);
        _metal.Wear(card.Scratched, card.Dusty);
        _keyStrip.Worn = _metal.Scratch;
        foreach (var p in _panels) p.Columns.Worn = _metal.Scratch;
        TooltipText = MetalPaint.Tip(string.Join("\n", new[] { card.Title + ": " + card.Status, card.Why, card.Sub }.Where(t => t.Length > 0)));
        QueueRedraw();
    }

    /// <summary>A window with no room for both leaves the picture out: what it says comes first.</summary>
    float Pic => Size.X < 640 || _tight ? 0 : Size.Y;
    bool _tight;     // a plant with many tiles and its upgrades in a small window: the same
    float HeadW => _tight ? 176 : Mathf.Round(Mathf.Clamp(Size.X * 0.262f, Pic > 0 ? Pic + 150 : 176, 400));
    /// <summary>The words and the keys under them begin and end here.</summary>
    (float X, float Wide) Words { get { float x = Pic + G.Head, w = HeadW - G.Head - x; return (x, w - (w + 1) % 2); } }
    /// <summary>The two keys stand in the same row as the keys in the panels: the same height, the same foot.</summary>
    Rect2 KeyRow { get { float high = ItemBoard.KeyRow(Panel.Inner(Size.Y - 6)).High; var (x, w) = Words; return new Rect2(x, Size.Y - 3 - G.Foot - high, w, high); } }

    /// <summary>By the size of the console and by how many panels and keys there are, never by what they say.</summary>
    void Lay()
    {
        if (_card is not { } card) return;
        string key = $"{Size}|{string.Join(",", _shown.Select(p => $"{p.Wide}/{string.Join(".", p.Columns.Select(c => c.Rows.Count))}/{p.Columns.Any(c => c.Mid.Length > 0)}{Seated(p)}{p.Columns[0].Tiles?.Count}"))}|{_now[0] != null}|{_now[1] != null}|{_lone}|{(card.Upgrades is { } u0 ? UpgradeBoard.Want(u0, Panel.Inner(Size.Y - 6)) : 0)}";
        if (key == _laid) return;
        _laid = key;
        Share(card);
        // still too long: the picture stands behind the words and gives the lists its room
        if (!_roomy && !_tight && !_close && Size.X >= 640 && card.Upgrades != null) { _close = true; Share(card); }
    }
    bool _close;
    const float Places = 150;     // what places for people can be read at beside a plant's tiles

    void Share(DeckCard card)
    {
        float ups = card.Upgrades is { } fits ? UpgradeBoard.Want(fits, Panel.Inner(Size.Y - 6)) + 2 * G.Side : 0;
        _tight = false;
        if (ups > 0 && _shown.Count > 0 && _shown[0].Columns[0].Tiles is { } much) _tight = Size.X - HeadW - 2 * G.Frame - ups - 2 * Gap < ItemBoard.Least(much.Count) + 2 * G.Side + _shown.Skip(1).Select(p => Mathf.Min(Seated(p), Places)).DefaultIfEmpty(0).Max();
        _tight |= _close && ups > 0;
        if (_tight) ups = UpgradeBoard.Want(card.Upgrades!, Panel.Inner(Size.Y - 6), true) + 2 * G.Side;
        _fits.Tight = _tight;
        var row = KeyRow;
        float h = row.Size.Y, cap = _keyStrip.Cap, cell = _lone ? row.Size.X : (row.Size.X - 1) / 2;     // the width of the words is odd: two keys and a pixel between them; an only key has all of it
        int n = _now.Count(k => k != null);
        _keyStrip.Visible = n > 0;
        (_keyStrip.Position, _keyStrip.Size) = (row.Position - new Vector2(cap, 0), row.Size + new Vector2(2 * cap, 0));
        var wells = new List<Rect2>();
        for (int i = 0; i < _keys.Length; i++)
        {
            _keys[i].Visible = _now[i] != null;
            var well = new Rect2(cap + i * (cell + 1) + 3, 3, cell - 6, h - 6);
            (_keys[i].Position, _keys[i].Size) = (well.Position, well.Size);
            if (_now[i] != null) wells.Add(well);
        }
        _keyStrip.Wells(wells);
        _keyStrip.QueueRedraw();
        float px = HeadW, pw = Size.X - px, all = _shown.Take(Most).Sum(p => (float)p.Wide);
        _metal.Size = Size;
        int count = Math.Min(Most, _shown.Count);
        // the upgrades' tiles stand at the right end, as wide as they are; the panels share what is left
        _fits.Visible = _fitGlass.Visible = card.Upgrades != null;
        float whole = pw;
        if (ups > 0) pw -= ups + Gap;
        float room = pw - 2 * G.Frame - (count - 1) * Gap, at = G.Frame;
        // a small window has no room for a table, people and a third list beside the upgrades: that one is on the full card (M) too
        if (Small && ups > 0 && count == 3 && _shown[0].Columns[0].Tiles == null && _shown.Any(p => Seated(p) > 0)) (count, room) = (2, room + Gap);
        // a table with three columns keeps the width it can be read at; the others share what is left as they ask
        bool Table(int i) => _shown[i].Columns.Any(c => c.Mid.Length > 0);
        // and places for people take what their keys need
        var own = new float[count];
        for (int i = 0; i < count; i++) own[i] = Mathf.Min(Seated(_shown[i]), room * (count == 1 ? 1 : 0.62f));
        // a plant's tiles: as wide as they want, the people beside them too, and the last panel what it can be read at
        if (count > 0 && _shown[0].Columns[0].Tiles is { } tiles)
        {
            // no room for all three: the last one, how the building is, is on the full card (M) too, and a sliver of it says nothing
            float must = ItemBoard.Least(tiles.Count) + 2 * G.Side + own.Skip(1).Sum();
            if (count == 3 && own[1] > 0 && room - must < 104) (count, room) = (2, room + Gap);
            float rest = 0, seats = count > 1 ? own[1] > 0 ? Mathf.Min(own[1], room * (count > 2 ? 0.36f : 0.45f)) : Small ? G.LastWideSmall + 2 * G.Side : 170 : 0;
            // what the places leave is shared evenly: the last panel as wide as a tile, or what its columns are read at
            float glass = 2 * G.Side, left = room - seats;
            if (count > 2) rest = Mathf.Max(_shown[2].Columns.Count * (Small ? G.LastWideSmall : G.LastWide) + glass, left / (tiles.Count + 1));
            own[0] = count == 1 ? 0 : ItemBoard.Wide(tiles.Count, left - rest - glass, _tight) + glass;
            if (count > 1 && own[1] > 0) own[1] = Mathf.Min(own[1], Mathf.Max(Places, room - own[0] - (count > 2 ? Small ? G.LastWideSmall + glass : 170 : 0)));
        }
        float free = room - own.Sum(), sharing = Enumerable.Range(0, count).Where(i => own[i] == 0).Sum(i => (float)_shown[i].Wide);
        for (int i = 0; i < count; i++) if (own[i] == 0 && Table(i) && free * (float)_shown[i].Wide / sharing < TableWide) own[i] = Mathf.Min(TableWide, free / Math.Max(1, own.Count(o => o == 0)) * 1.2f);
        float tables = own.Sum(), others = Enumerable.Range(0, count).Where(i => own[i] == 0).Sum(i => (float)_shown[i].Wide);
        float Part(int i) => own[i] > 0 ? Mathf.Floor(own[i]) : Mathf.Floor((room - tables) * (float)_shown[i].Wide / others);
        wells.Clear();
        var wides = new float[count];
        for (int i = 0; i < count; i++)
        {
            float wide = i == count - 1 ? pw - G.Frame - at : Part(i);
            // a plant with little to say does not stretch over the whole console: the rest is a blank plate
            if (i == count - 1 && _shown[0].Columns[0].Tiles != null && i > 0 && own[i] == 0 && G.LastMost * _shown[i].Columns.Count + 2 * G.Side is var most && wide > most + 60) wide = most;
            // nor does a card's only panel: what its places, its tiles or its columns can use
            if (count == 1) wide = Mathf.Min(wide, 2 * G.Side + (own[0] > 0 ? own[0] : _shown[0].Columns[0].Tiles is { } few ? ItemBoard.Wide(few.Count, room - 2 * G.Side) : Mathf.Max(G.LoneMost * _shown[0].Columns.Count, G.LastMost * Mathf.Ceil(_shown[0].Columns.Max(c => c.Rows.Count) / Mathf.Max(1, Panel.Inner(Size.Y - 6) / (Small ? 17 : 19))))));
            wides[i] = wide;
            at += wide + Gap;
        }
        MakeRoom(wides);
        at = G.Frame;
        for (int i = 0; i < Most; i++)
        {
            _panels[i].Visible = i < count;
            if (i >= count) continue;
            var well = new Rect2(at, 3, wides[i], Size.Y - 6);
            wells.Add(well);
            (_panels[i].Position, _panels[i].Size) = (new Vector2(px + at, 3), well.Size);
            at += wides[i] + Gap;
        }
        if (ups > 0)
        {
            var well = new Rect2(whole - G.Frame - ups, 3, ups, Size.Y - 6);
            wells.Add(well);
            (_fitGlass.Position, _fitGlass.Size) = (new Vector2(px, 0) + well.Position, well.Size);
            (_fits.Position, _fits.Size) = (_fitGlass.Position + new Vector2(G.Side, G.Top), new Vector2(ups - 2 * G.Side, Panel.Inner(well.Size.Y)));
        }
        float side = G.Frame - G.Out;     // the picture's glass begins and ends where the panels' does
        _metal.Holes(Pic > 0 ? new Rect2(side, side, Pic - 2 * side, Pic - 2 * side) : Behind ? new Rect2(side, side, HeadW - 2 * side - 1, Size.Y - 2 * side) : default, wells.Select(w => new Rect2(w.Position + new Vector2(px, 0), w.Size)).ToList());
    }

    readonly float[] _need = new float[Most];
    bool _roomy;     // every list fits on its glass
    static bool Lists(DeckPanel p) => p.Columns.All(c => c.Seats == null && c.Tiles == null);
    float ListHigh => Size.Y - 6 - G.Top - 2;

    /// <summary>Every list as wide as it takes to show all its rows at once: what it lacks comes from the panels beside it that have some to spare. Where that is not
    /// enough the lines stand a little closer on the whole card, and only a list that is still too long scrolls.</summary>
    void MakeRoom(float[] wides)
    {
        float high = ListHigh;
        // first with every row on a line of its own, then with some of them broken in two; closer lines only after that
        foreach (var (dense, whole) in new[] { (false, true), (false, false), (true, true), (true, false) })
        {
            bool last = dense && !whole;
            var need = new float[wides.Length];
            bool all = true;
            for (int i = 0; i < wides.Length; i++)
            {
                var p = _shown[i];
                var cols = _panels[i].Columns;
                cols.Dense = dense;
                if (!Lists(p)) { need[i] = p.Columns[0].Tiles is { } t ? Mathf.Min(wides[i], ItemBoard.Least(t.Count) + 2 * G.Side) : wides[i]; continue; }
                float w = p.Columns.Any(c => c.Mid.Length > 0) ? 176 : 100;
                while (w < 620 && !(cols.Fits(p.Columns, w - 2 * G.Side, high) && (!whole || cols.OneLine(p.Columns, w - 2 * G.Side)))) w += 12;
                if (w >= 620) { all = false; w = wides[i]; }
                need[i] = _need[i] = Mathf.Max(w, _need[i]);
            }
            float lack = Enumerable.Range(0, need.Length).Sum(i => Mathf.Max(0, need[i] - wides[i])), spare = Enumerable.Range(0, need.Length).Sum(i => Mathf.Max(0, wides[i] - need[i]));
            _roomy = all && lack <= spare;
            if (!_roomy && !last) { Array.Clear(_need); continue; }
            if (lack <= 0) return;
            float share = Mathf.Min(1, spare / lack), total = wides.Sum();
            for (int i = 0; i < wides.Length; i++) wides[i] = Mathf.Floor(wides[i] < need[i] ? wides[i] + (need[i] - wides[i]) * share : spare > 0 ? wides[i] - (wides[i] - need[i]) * lack * share / spare : wides[i]);
            wides[^1] += total - wides.Sum();
            return;
        }
    }

    /// <summary>What a panel with places in it needs: their keys, and a readable width for whatever stands beside them. 0: it has none.</summary>
    float Seated(DeckPanel p) => p.Columns.FirstOrDefault(c => c.Seats != null)?.Seats is not { } s ? 0
        : SeatBoard.Want(s, Panel.Inner(Size.Y - 6)) + 2 * G.Side + p.Columns.Where(c => c.Seats == null).Sum(c => c.Rows.Any(r => r.Keys != null) ? Small ? RowKeys.Width + 16 : 230 : Small ? 150 : 200);

    /// <summary>At the right end of the words, under the priority's name, beside the state.</summary>
    void PlaceGate()
    {
        var (x, room) = Words;
        _gate.Size = new Vector2(Mathf.Min(_gate.Wide, room), _gate.High);
        _gate.Position = new Vector2(x + room - _gate.Size.X - 1, 3 + G.Top + G.Title + 5);
    }

    public override void _Draw()
    {
        if (_card is not { } card) return;
        float pic = Pic;
        if (pic > 0) Picture(card, pic);
        else if (Behind) Backdrop(card);
        var (x, room) = Words;
        float y = 3 + G.Top + G.Title, floor = (_keyStrip.Visible ? KeyRow.Position.Y : Size.Y) - 4;
        int fs = Small ? 12 : 14;
        // a long name leaves the level of its lever its place
        float named = _gate.Visible && card.Lever != null ? room - MetalPaint.Width(MetalPaint.Bold, _gate.Word, fs - 1) - 10 : room;
        int size = MetalPaint.FitSize(MetalPaint.Bold, card.Title, Small ? 16 : 19, 13, named);
        string title = MetalPaint.Fit(MetalPaint.Bold, card.Title, size, named);
        float end = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), title, size, MetalPaint.Ink);
        // the notes stand at the right end of the name's line and the state's, where there is room; all of them are in the hover
        var notes = new Queue<string>(card.Notes.Where(n => n.Length > 0));
        void Note(float after, float line)
        {
            if (notes.Count == 0) return;
            // all of it, or what stands before the first comma
            foreach (var note in new[] { notes.Peek(), notes.Peek().Split(',')[0] })
            {
                float w = MetalPaint.Width(MetalPaint.Face, note, fs - 1);
                if (after + 12 + w > x + room) continue;
                notes.Dequeue();
                MetalPaint.Text(this, MetalPaint.Face, new Vector2(x + room - w, line), note, fs - 1, MetalPaint.InkDim);
                return;
            }
        }
        float left = room;
        if (_gate.Visible && card.Lever is { } lever)
        {
            // whose priority it is and the level it stands at, over the lever; a long name leaves room for the level alone
            string word = _gate.Word;
            float ww = MetalPaint.Width(MetalPaint.Bold, word, fs - 1), hw = MetalPaint.Width(MetalPaint.Face, lever.Head, fs - 2), right = x + room - 1;
            if (end + 8 + ww <= right) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(right - ww, y), word, fs - 1, lever.Locked ? MetalPaint.InkDim : MetalPaint.Amber);
            if (end + 14 + ww + 5 + hw <= right) MetalPaint.Text(this, MetalPaint.Face, new Vector2(right - ww - 5 - hw, y), lever.Head, fs - 2, MetalPaint.InkDim);
            left = room - _gate.Size.X - 8;
        }
        Note(end, y);
        y += fs + (Small ? 4 : 6);
        var ink = MetalPaint.ToneInk(card.StatusTone, MetalPaint.InkDim);
        SwitchPaint.Jewel(this, new Vector2(x + 5, Mathf.Round(y - fs * 0.36f)), 4.6f, ink);
        int sfs = MetalPaint.FitSize(MetalPaint.Bold, Cap(card.Status), fs, 10, left - 15);
        end = MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x + 15, y), MetalPaint.Fit(MetalPaint.Bold, Cap(card.Status), sfs, left - 15), sfs, card.StatusTone == Tone.Calm ? MetalPaint.Ink : ink.Lightened(0.15f));
        Note(end, y);
        if (_gate.Visible) y = Mathf.Max(y, _gate.Position.Y + _gate.Size.Y - 1);
        // why, as many lines as stand over the keys
        string why = card.Why.StartsWith(card.Status, StringComparison.OrdinalIgnoreCase) ? Cap(card.Why[card.Status.Length..].TrimStart(' ', '.', ':', ',')) : card.Why;
        int most = Math.Min((int)((floor - y) / (fs + 2)), 3);
        if (why.Length > 0 && most > 0)
            foreach (var line in MetalPaint.Wrap(MetalPaint.Face, why, fs - 1, room, most)) { y += fs + 2; most--; MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), line, fs - 1, card.StatusTone >= Tone.Warning ? ink : Behind ? MetalPaint.Ink : MetalPaint.InkDim); }
        // a note there was no room for up there: under the why, where a line is left
        foreach (var note in notes)
        {
            if (most-- <= 0) break;
            string says = MetalPaint.Width(MetalPaint.Face, note, fs - 1) <= room ? note : note.Split(',')[0];
            MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y += fs + 2), MetalPaint.Fit(MetalPaint.Face, says, fs - 1, room), fs - 1, MetalPaint.InkDim);
        }
    }

    /// <summary>A plant with so many tiles that its picture has no place of its own: it stands behind the words, dark under them and clear between them and the keys.</summary>
    bool Behind => _tight && Size.X >= 640 && _face == null && _thumb != null;

    void Backdrop(DeckCard card)
    {
        var glass = new Rect2(0, 0, HeadW - 1, Size.Y).Grow(G.Out - G.Frame);
        var ts = _thumb!.GetSize();
        // the middle of it, as wide as the glass is, and the lower part where the building stands on its ground
        float high = ts.X * glass.Size.Y / glass.Size.X, top = Mathf.Max(0, (ts.Y - high) * 0.55f);
        DrawTextureRectRegion(_thumb, glass, new Rect2(0, top, ts.X, Mathf.Min(high, ts.Y)));
        var dark = new Color(0.03f, 0.03f, 0.033f);
        // dark as far down as the why goes, clear a little further on
        int fs = Small ? 11 : 13, lines = card.Why.Length == 0 ? 0 : MetalPaint.Wrap(MetalPaint.Face, card.Why, fs, Words.Wide, 3).Count;
        float y1 = glass.Position.Y, words = y1 + 32 + (fs + 3) * lines, clear = words + 20;
        DrawRect(new Rect2(glass.Position, new Vector2(glass.Size.X, words - y1)), dark with { A = 0.70f });
        for (float y = words; y < glass.End.Y; y += 1) DrawRect(new Rect2(glass.Position.X, y, glass.Size.X, 1), dark with { A = Mathf.Lerp(0.70f, 0.05f, Mathf.Clamp((y - words) / (clear - words), 0, 1)) });
    }

    void Picture(DeckCard card, float pic)
    {
        var well = new Rect2(0, 0, pic, pic);
        DrawRect(well, new Color(0.02f, 0.02f, 0.02f));
        var inner = well.Grow(G.Out - G.Frame);
        DrawRect(inner, new Color(0.04f, 0.05f, 0.06f));
        if (_face != null) DrawTextureRect(_face, inner, false);
        else if (_thumb != null)
        {
            var ts = _thumb.GetSize();
            var sz = ts * Mathf.Min(inner.Size.X / ts.X, inner.Size.Y / ts.Y);
            DrawTextureRect(_thumb, new Rect2(inner.GetCenter() - sz / 2, sz), false);
        }
        else if (card.Kind == "ice")
        {
            // no picture of what nobody has seen: the sign on its tag, big
            float px = Mathf.Round(pic * 0.5f);
            Signs.Draw(this, card.StatusTone == Tone.Notice || card.StatusTone == Tone.Good ? "water" : "water_maybe", (inner.GetCenter() - new Vector2(px, px) / 2).Round(), px, card.StatusTone == Tone.Calm ? MetalPaint.InkDim : ConsoleLook.IceInk);
        }
        else if (card.Kind == "crew")
        {
            var c = inner.GetCenter();
            DrawCircle(c + new Vector2(0, -pic * 0.12f), pic * 0.13f, MetalPaint.InkDim);
            DrawCircle(c + new Vector2(0, pic * 0.22f), pic * 0.22f, MetalPaint.InkDim);
            DrawRect(new Rect2(inner.Position.X, c.Y + pic * 0.34f, inner.Size.X, inner.End.Y - c.Y - pic * 0.34f), new Color(0.04f, 0.05f, 0.06f));
        }
    }

    static string Cap(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>One sunk panel: its glass, and its columns in a window that scrolls.</summary>
    sealed partial class Panel : Control
    {
        public readonly DeckColumns Columns = new() { SplitOver = 4, SplitWide = 125, WideBars = true };
        readonly ScrollBox _box;
        IReadOnlyList<DeckColumn> _cols = Array.Empty<DeckColumn>();

        public Panel()
        {
            MouseFilter = MouseFilterEnum.Pass;
            AddChild(_box = new ScrollBox(Columns));
            Resized += Fit;
        }

        public void Show(IReadOnlyList<DeckColumn> cols, bool small, bool fresh)
        {
            _cols = cols;
            Columns.Small = small;
            Columns.Show(cols);
            Fit();
            if (fresh) _box.ToTop();
        }

        public static float Inner(float high) => G.Inner(high);

        void Fit()
        {
            // a list may use the last pixels of the glass, keys and pictures keep to the foot
            bool list = _cols.All(c => c.Seats == null && c.Tiles == null);
            (_box.Position, _box.Size) = (new Vector2(G.Side, G.Top), new Vector2(Mathf.Max(0, Size.X - 2 * G.Side), list ? Mathf.Max(0, Size.Y - G.Top - 2) : Inner(Size.Y)));
            Columns.PanelHigh = Inner(Size.Y);
            // a list that is longer than the glass ends on a whole line
            if (list && Columns.WantFor(_cols, _box.Size.X) > _box.Size.Y + 0.5f) _box.Size = new Vector2(_box.Size.X, Columns.WholeLines(_box.Size.Y));
            _box.Fit(w => Columns.WantFor(_cols, w));
            QueueRedraw();
        }

        public override void _Draw() => SunkDisplay.Glass(this, new Rect2(Vector2.Zero, Size));
    }
}
