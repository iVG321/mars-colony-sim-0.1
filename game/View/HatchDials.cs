using System.IO;
using System.Text.Json;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>data/room_opening.json, read once a colony.</summary>
public sealed class OpeningRules
{
    public sealed record Thing(string Sign, Color Colour);

    public readonly IReadOnlyDictionary<string, Thing> Things;
    public readonly float NearPx, FarPx, NearM, FarM, Stem, Merge, GapDeg, Empty, BeatS, Low, High, OpenS, HoldS, GoneS, FrostFullC, FrostClearC, WindowsS;
    public readonly Color Ring, Bolt, Face, Blade, Light, RimeColour;
    /// <summary>The frost inside a room: how far it reaches over the deck, up the walls and out of the corners (m), and how thick it gets.</summary>
    public readonly Vector4 Rime;

    public OpeningRules(string dataDir)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(System.IO.Path.Combine(dataDir, "room_opening.json")));
        static JsonElement Need(JsonElement of, string key) => of.TryGetProperty(key, out var v) ? v : throw new InvalidDataException($"room_opening.json: {key} is missing");
        static float F(JsonElement of, string key) => Need(of, key).GetSingle();
        static Color C(JsonElement of, string key) => Need(of, key) is var c ? new Color(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle()) : default;
        var root = doc.RootElement;
        Things = Need(root, "things").EnumerateObject().ToDictionary(p => p.Name, p => new Thing(Need(p.Value, "sign").GetString()!, C(p.Value, "colour")), StringComparer.Ordinal);
        JsonElement dial = Need(root, "dial"), still = Need(root, "still"), iris = Need(root, "iris"), frost = Need(root, "frost");
        NearPx = F(dial, "near_px"); FarPx = F(dial, "far_px"); NearM = F(dial, "near_m"); FarM = F(dial, "far_m"); Stem = F(dial, "stem"); Merge = F(dial, "merge");
        GapDeg = F(dial, "gap_deg"); Ring = C(dial, "ring"); Bolt = C(dial, "bolt"); Face = C(dial, "face"); Empty = F(dial, "empty");
        BeatS = F(still, "beat_s"); Low = F(still, "low"); High = F(still, "high");
        OpenS = F(iris, "open_s"); HoldS = F(iris, "hold_s"); GoneS = F(iris, "gone_s"); Blade = C(iris, "blade"); Light = C(iris, "light");
        FrostFullC = F(frost, "full_c"); FrostClearC = F(frost, "clear_c"); WindowsS = F(root, "windows_s");
        var rime = Need(frost, "inside"); Rime = new Vector4(F(rime, "deck_m"), F(rime, "walls_m"), F(rime, "corners_m"), F(rime, "thick")); RimeColour = C(rime, "colour");
    }

    /// <summary>How thick the frost is on a building: 0 none, 1 all of it. Rooms only.</summary>
    public float FrostOn(BuildingSnap b) => b.Work != null || b.Heat is not { } v ? 0 : Mathf.Clamp((FrostClearC - (float)(v.TempK - 273.15)) / (FrostClearC - FrostFullC), 0, 1);
}

/// <summary>
/// The hatch dials over rooms that are opening (Advice/DeckDial.cs): a bolted ring with an equal slice for each thing the room waits for, filled as
/// far as it is, and in the middle the sign of the one that holds it up. Of two slices both fill from the bottom and meet at the top; three or
/// four fill one after another round the clock. About one size on the screen from everywhere, so they show where the words over a big base do not;
/// those that would lie on each other become one with a number. WorldText places them before its words and draws them on its sheet.
/// </summary>
public sealed class HatchDials
{
    sealed class Dial
    {
        public Vector3 At;
        public DialSlice[] Slices = Array.Empty<DialSlice>();
        public float[] Shown = Array.Empty<float>(), Stuck = Array.Empty<float>();   // what is drawn, on its way to what is so
        public int Holds;
        public double OpenFor = -1;   // seconds since its hatches opened; under 0 while they are shut
        public bool Seen;
        /// <summary>A bigger room going up over one that stands: its site goes when it opens, and the building there takes over.</summary>
        public string? Grows;
        public double X, Y;
    }

    readonly record struct Drawn(Vector2 Centre, Vector2 Foot, float R, Dial[] Of);

    const double EaseS = 0.4;

    readonly OpeningRules _rules;
    readonly GameData _data;
    readonly Dictionary<string, Dial> _dials = new(StringComparer.Ordinal);
    readonly List<Drawn> _placed = new();
    double _beat;
    float _pulse = 1;

    public HatchDials(OpeningRules rules, GameData data) { _rules = rules; _data = data; }

    /// <summary>From a snapshot: who opens and how far it is. Returns the rooms whose hatches have opened since the last one.</summary>
    public IReadOnlyList<string> Apply(ColonySnapshot s, Func<string, float> heightOf)
    {
        List<string>? opened = null;
        foreach (var d in _dials.Values) d.Seen = d.OpenFor >= 0;
        foreach (var b in s.Buildings)
        {
            if (Deck.DialOf(s, b, _data) is { } now)
            {
                if (!_dials.TryGetValue(b.Id, out var d)) _dials[b.Id] = d = new Dial();
                (d.Grows, d.X, d.Y) = (b.Work != null ? b.Kind : null, b.X, b.Y);
                d.At = new Vector3((float)b.X, (float)b.Z + heightOf(b.Kind) + 0.4f, (float)-b.Y);
                if (d.Slices.Length != now.Slices.Count || d.OpenFor >= 0)
                {
                    d.Shown = now.Slices.Select(x => (float)x.Share).ToArray();
                    d.Stuck = now.Slices.Select(x => x.Still ? 1f : 0f).ToArray();
                }
                d.Slices = now.Slices as DialSlice[] ?? now.Slices.ToArray();
                (d.Holds, d.OpenFor, d.Seen) = (now.Holds >= 0 ? now.Holds : Math.Min(d.Holds, now.Slices.Count - 1), -1, true);   // all full, the hatches not yet open: the last sign stays
            }
            else if (_dials.TryGetValue(b.Id, out var was) && was.OpenFor < 0 && b.Work == null && b.Hole == null && b.Room is null or { Stage: RoomStage.InUse })
            {
                was.OpenFor = 0; was.Seen = true;
                (opened ??= new()).Add(b.Id);
            }
        }
        foreach (var d in _dials.Values)
            if (!d.Seen && d.OpenFor < 0 && d.Grows is { } kind && s.Buildings.FirstOrDefault(b => b.Work == null && b.Kind == kind && Math.Abs(b.X - d.X) < 0.01 && Math.Abs(b.Y - d.Y) < 0.01) is { } open)
            {
                (d.OpenFor, d.Seen, d.Grows) = (0, true, null);
                (opened ??= new()).Add(open.Id);
            }
        foreach (string gone in _dials.Where(d => !d.Value.Seen).Select(d => d.Key).ToList()) _dials.Remove(gone);   // shut again, or taken down
        return opened ?? (IReadOnlyList<string>)Array.Empty<string>();
    }

    /// <summary>Once a frame: where each stands on the screen, and which have run together. What they take is added to taken, so the words keep off it.</summary>
    public void Place(Camera3D cam, Rect2 screen, float viewM, double dt, List<Rect2> taken)
    {
        _placed.Clear();
        if (_dials.Count == 0) return;
        _beat = (_beat + dt) % _rules.BeatS;
        _pulse = Mathf.Lerp(_rules.Low, _rules.High, 0.5f + 0.5f * Mathf.Sin((float)(_beat / _rules.BeatS) * Mathf.Tau));
        float px = Mathf.Lerp(_rules.NearPx, _rules.FarPx, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Mathf.Log(_rules.NearM), Mathf.Log(_rules.FarM), Mathf.Log(Mathf.Clamp(viewM, _rules.NearM, _rules.FarM)))));
        float ease = (float)Math.Min(1, dt / EaseS);
        foreach (var (id, d) in _dials)
        {
            if (d.OpenFor >= 0 && (d.OpenFor += dt) > _rules.OpenS + _rules.HoldS + _rules.GoneS) { _over.Add(id); continue; }
            for (int k = 0; k < d.Slices.Length; k++)
            {
                d.Shown[k] = Mathf.Lerp(d.Shown[k], (float)d.Slices[k].Share, ease);
                d.Stuck[k] = Mathf.MoveToward(d.Stuck[k], d.Slices[k].Still ? 1 : 0, ease);
            }
            if (cam.IsPositionBehind(d.At)) continue;
            var foot = cam.UnprojectPosition(d.At);
            var centre = foot - new Vector2(0, px * (0.5f + _rules.Stem));
            if (screen.Intersects(Round(centre, px / 2))) _placed.Add(new Drawn(centre, foot, px / 2, new[] { d }));
        }
        foreach (string id in _over) _dials.Remove(id);
        _over.Clear();
        // the ones that lie on each other, one after another into the first they touch
        for (int i = 0; i < _placed.Count; i++)
            for (int j = i + 1; j < _placed.Count; j++)
            {
                var (a, b) = (_placed[i], _placed[j]);
                if (a.Centre.DistanceTo(b.Centre) > px * _rules.Merge) continue;
                float na = a.Of.Length, nb = b.Of.Length;
                _placed[i] = new Drawn((a.Centre * na + b.Centre * nb) / (na + nb), (a.Foot * na + b.Foot * nb) / (na + nb), a.R, a.Of.Concat(b.Of).ToArray());
                _placed.RemoveAt(j);
                j = i;   // the middle of them has moved: look at the rest again
            }
        foreach (var p in _placed) taken.Add(Round(p.Centre, p.R));
    }

    readonly List<string> _over = new();

    static Rect2 Round(Vector2 c, float r) => new(c.X - r, c.Y - r, 2 * r, 2 * r);

    public void Paint(CanvasItem on)
    {
        foreach (var p in _placed)
        {
            // rooms still shut speak for the ones beside them that have just opened
            var shut = p.Of.Where(d => d.OpenFor < 0).ToArray();
            if (shut.Length == 0)
            {
                double t = p.Of.Min(d => d.OpenFor);
                float gone = 1 - (float)Math.Clamp((t - _rules.OpenS - _rules.HoldS) / _rules.GoneS, 0, 1);
                Body(on, p, gone, p.Of[0].Slices, p.Of[0].Slices.Select(_ => 1f).ToArray(), new float[p.Of[0].Slices.Length]);
                Iris(on, p.Centre, p.R * 0.56f, Mathf.SmoothStep(0, 1, (float)Math.Min(1, t / _rules.OpenS)), gone);
                Count(on, p, p.Of.Length, gone);
                continue;
            }
            var first = shut[0];
            var (slices, shown, stuck, holds) = shut.Length == 1 ? (first.Slices, first.Shown, first.Stuck, first.Holds) : Together(shut);
            Body(on, p, 1, slices, shown, stuck);
            if (holds >= 0 && _rules.Things.TryGetValue(slices[holds].Thing, out var thing))
            {
                float px = Mathf.Round(p.R * 0.98f);
                Signs.Draw(on, thing.Sign, (p.Centre - new Vector2(px, px) / 2).Round(), px, thing.Colour with { A = Mathf.Lerp(1, _pulse, stuck[holds]) });
            }
            Count(on, p, shut.Length, 1);
        }
    }

    /// <summary>Several rooms in one: each thing as far as they are on average, still if it stands still in any, and what holds up the most of them.</summary>
    static (DialSlice[] Slices, float[] Shown, float[] Stuck, int Holds) Together(Dial[] all)
    {
        var things = all.SelectMany(d => d.Slices.Select(x => x.Thing)).Distinct().ToArray();
        float Of(string thing, Func<Dial, int, float> what, bool most) => all.Select(d => (d, k: Array.FindIndex(d.Slices, x => x.Thing == thing))).Where(x => x.k >= 0).Select(x => what(x.d, x.k)) is var v && most ? v.Max() : v.Average();
        var shown = things.Select(t => Of(t, (d, k) => d.Shown[k], false)).ToArray();
        var stuck = things.Select(t => Of(t, (d, k) => d.Stuck[k], true)).ToArray();
        int holds = Enumerable.Range(0, things.Length).MaxBy(k => all.Count(d => d.Holds >= 0 && d.Slices[d.Holds].Thing == things[k]));
        return (things.Select((t, k) => new DialSlice(t, shown[k], stuck[k] > 0)).ToArray(), shown, stuck, holds);
    }

    void Body(CanvasItem on, Drawn p, float alpha, DialSlice[] slices, float[] shown, float[] stuck)
    {
        var (c, r) = (p.Centre, p.R);
        Color A(Color x) => x with { A = x.A * alpha };
        on.DrawLine(c + new Vector2(0, r), p.Foot, A(new Color(0.88f, 0.86f, 0.82f, 0.85f)), 2, true);
        on.DrawCircle(c, r + 1.2f, A(new Color(0.05f, 0.045f, 0.04f, 0.55f)), antialiased: true);
        on.DrawCircle(c, r, A(_rules.Ring), antialiased: true);
        for (int k = 0; k < 8; k++) on.DrawCircle(c + Vector2.FromAngle(Mathf.Tau * (k + 0.5f) / 8) * r * 0.945f, r * 0.055f, A(_rules.Bolt), antialiased: true);
        on.DrawCircle(c, r * 0.885f, A(_rules.Face), antialiased: true);
        int n = Math.Min(4, slices.Length);
        float gap = n > 1 ? Mathf.DegToRad(_rules.GapDeg) : 0, wide = Mathf.Tau / n - gap, at = r * 0.70f, thick = r * 0.20f;
        for (int k = 0; k < n; k++)
        {
            if (!_rules.Things.TryGetValue(slices[k].Thing, out var thing)) continue;
            // two: the first up the left side, the second up the right; one, three or four: round the clock from the top
            bool back = n == 2 && k == 1;
            float from = n == 2 ? (k == 0 ? Mathf.Pi / 2 + gap / 2 : Mathf.Pi / 2 - gap / 2) : -Mathf.Pi / 2 + gap / 2 + k * (wide + gap);
            float dim = Mathf.Lerp(1, _pulse, stuck[k]), way = back ? -1 : 1, to = from + way * wide * Mathf.Clamp(shown[k], 0, 1);
            var empty = _rules.Face.Lerp(thing.Colour, _rules.Empty * Mathf.Lerp(1, 2 * _pulse, stuck[k]));
            Arc(from, from + way * wide, empty);
            if (shown[k] > 0.005f) Arc(from, to, _rules.Face.Lerp(thing.Colour, dim));
        }
        void Arc(float a, float b, Color colour) => on.DrawArc(c, at, Math.Min(a, b), Math.Max(a, b), Math.Max(3, (int)(Mathf.Abs(b - a) * 10)), A(colour), thick, true);
    }

    /// <summary>Six blades that turn away from a lit opening. open: 0 shut, 1 all the way.</summary>
    void Iris(CanvasItem on, Vector2 c, float r, float open, float alpha)
    {
        const int blades = 6;
        float hole = r * 0.60f * open, turn = Mathf.Lerp(0.9f, 0.15f, open), step = Mathf.Tau / blades;
        on.DrawCircle(c, r, _rules.Light with { A = alpha }, antialiased: true);
        Vector2 On(float angle, float far) => c + Vector2.FromAngle(angle) * far;
        for (int k = 0; k < blades; k++)
        {
            float a = turn + k * step, corner = Mathf.Max(hole, 0.01f) / Mathf.Cos(step / 2);
            var shape = new List<Vector2> { On(a, corner) };
            if (hole > 0.3f) shape.Add(On(a + step, corner));
            for (int j = 5; j >= 0; j--) shape.Add(On(a + step * (0.8f + j / 5f), r));   // each blade reaches on behind the next
            on.DrawColoredPolygon(shape.ToArray(), (k % 2 == 0 ? _rules.Blade : _rules.Blade.Darkened(0.16f)) with { A = alpha });
            on.DrawLine(On(a, corner), On(a + step * 0.8f, r), _rules.Face with { A = alpha }, Mathf.Max(1.2f, r * 0.06f), true);
            if (hole > 0.3f) on.DrawLine(On(a, corner), On(a + step, corner), _rules.Face with { A = alpha }, Mathf.Max(1.2f, r * 0.06f), true);
        }
        on.DrawArc(c, r, 0, Mathf.Tau, 40, _rules.Face with { A = alpha }, r * 0.10f, true);
    }

    void Count(CanvasItem on, Drawn p, int n, float alpha)
    {
        if (n < 2) return;
        string text = n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        const int px = 14;
        var size = MetalPaint.Face.GetStringSize(text, HorizontalAlignment.Left, -1, px);
        float h = 9;
        var at = p.Centre + new Vector2(p.R * 0.72f, p.R * 0.72f);
        float half = Mathf.Max(0, size.X / 2 - 4);
        foreach (var (grow, colour) in new[] { (1.8f, _rules.Ring), (0f, _rules.Face) })
        {
            on.DrawCircle(at - new Vector2(half, 0), h + grow, colour with { A = alpha }, antialiased: true);
            on.DrawCircle(at + new Vector2(half, 0), h + grow, colour with { A = alpha }, antialiased: true);
            if (half > 0) on.DrawRect(new Rect2(at.X - half, at.Y - h - grow, 2 * half, 2 * (h + grow)), colour with { A = alpha });
        }
        MetalPaint.Text(on, MetalPaint.Face, at + new Vector2(-size.X / 2, MetalPaint.Face.GetAscent(px) - size.Y / 2), text, px, MetalPaint.Ink with { A = alpha });
    }
}
