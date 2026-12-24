namespace MarsColony.View.Models;

/// <summary>
/// The rooms of the colony cut open like the first base (Models.Room.cs): what each has is built as ever, by its own builder, and this makes one
/// mesh of it, with an inner skin, hatches, what hangs on its walls and light of its own. A kind is cut open when data/inside.json has an entry for
/// its model; its furniture stands where it stood, so the crew's seats and beds are the drawn ones.
/// </summary>
public static partial class Models
{
    /// <summary>A hull to be cut: half its length and depth, its corners, where its walls end and its roof is; how far the roof leans or curves in.</summary>
    private sealed record CutSpec(float HalfX, float HalfZ, float Chamfer, float Knee, float Top, float LieM, CutShape Shape = CutShape.Box)
    {
        /// <summary>From the outer skin to the inner one, at the walls and at the top.</summary>
        public float Into { get; init; } = 0.14f; public float IntoTop { get; init; } = 0.12f;
        public float MidX { get; init; } public float FloorY { get; init; } = KitFloorM;
        public bool AlongZ { get; init; }
        /// <summary>Sides with a hatch, and those that are a way through whatever is docked (1 north, 2 east, 4 south, 8 west).</summary>
        public int Hatches { get; init; } = 15; public int AlwaysOpen { get; init; }
        /// <summary>The low walls are its only walls (a vault under soil): they stay.</summary>
        public bool LowWalls { get; init; }
        public bool Soil { get; init; }
        public Color Deck { get; init; } = new(0.50f, 0.53f, 0.56f); public Color Wall { get; init; } = RoomWall;

        public static CutSpec Cabin(float w, float d, float h, float cut = 0.24f, float brow = 0.30f) => new(w / 2 + 0.02f, d / 2 + 0.02f, cut, h - brow, h, brow * 0.95f);
        public static CutSpec Strapped(float w, float d, float h)
        {
            float r = Mathf.Min(h - 1.25f, (Mathf.Min(w, d) + 0.04f) * 0.40f);
            return new(w / 2 + 0.02f, d / 2 + 0.02f, 0.05f, h - r, h, r, CutShape.Barrel) { AlongZ = d > w };
        }
    }

    /// <summary>The walls of a cut room to hang things on, one a side: x along it, y up from the deck, z into the room. A wall that sinks takes them with it.</summary>
    private readonly record struct RoomWalls(Fit N, Fit E, Fit S, Fit W);

    /// <summary>Which roof parts stand on the roof (those that touch go together) and which lie in the yard beside the room.</summary>
    private static void Sort(KitParts p, CutSpec s, Dictionary<(object, int), Vector3> gear, HashSet<(object, int)> yard)
    {
        var up = new List<((object, int) Key, Aabb Box)>();
        foreach (var list in new[] { p.Roof, p.RoofLit, p.Windows, p.Lamps })
            for (int i = 0; i < list.Count; i++)
            {
                if (gear.ContainsKey((list, i))) continue;
                var box = list[i].Item2 * list[i].Item1.GetAabb();
                var mid = box.GetCenter() - new Vector3(s.MidX, 0, 0);
                float outX = Mathf.Abs(mid.X) - box.Size.X / 2 - s.HalfX, outZ = Mathf.Abs(mid.Z) - box.Size.Z / 2 - s.HalfZ;
                if (Mathf.Max(outX, outZ) > 0.03f && box.End.Y < 1.8f) yard.Add((list, i));
                else if (box.Position.Y > s.Top - 0.14f || box.End.Y > s.Top + 0.25f && box.Position.Y > s.Knee + 0.02f) up.Add(((list, i), box.Grow(0.02f)));
            }
        var with = Enumerable.Range(0, up.Count).ToArray();
        int Root(int i) { while (with[i] != i) i = with[i] = with[with[i]]; return i; }
        for (int i = 0; i < up.Count; i++) for (int j = 0; j < i; j++) if (up[i].Box.Intersects(up[j].Box)) with[Root(i)] = Root(j);
        foreach (var piece in Enumerable.Range(0, up.Count).GroupBy(Root))
        {
            var box = piece.Select(i => up[i].Box).Aggregate((a, b) => a.Merge(b));
            var c = box.GetCenter();
            foreach (int i in piece) gear[up[i].Key] = new Vector3(c.X, Mathf.Max(box.Size.X, box.Size.Z) / 2, c.Z);
        }
    }

    /// <summary>The skin of a barrel as one sees it from inside, its two ends, and a rib every so often; both in the barrel's own frame (along x), turned with it.</summary>
    private static void BarrelLining(List<(Mesh, Transform3D, Color)> liner, CutSpec s)
    {
        float along = s.AlongZ ? s.HalfZ : s.HalfX, half = s.AlongZ ? s.HalfX : s.HalfZ;
        var turn = new Transform3D(s.AlongZ ? new Basis(Vector3.Up, Mathf.Pi / 2) : Basis.Identity, new Vector3(s.MidX, 0, 0));
        List<(Vector2 P, Vector2 N)> Arch(float into, float top)
        {
            var pts = new List<(Vector2, Vector2)> { (new(-(half - into), s.FloorY - 0.04f), new(1, 0)) };
            float rx = Mathf.Min(s.LieM, half) - into, ry = s.Top - s.Knee - top, flat = half - into - rx;
            const int steps = 9;
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i <= steps; i++)
                {
                    float a = Mathf.Pi / 2 * (side < 0 ? i : steps - i) / steps;
                    pts.Add((new(side * (flat + rx * Mathf.Cos(a)), s.Knee + ry * Mathf.Sin(a)), new Vector2(-side * Mathf.Cos(a) * ry, -Mathf.Sin(a) * rx).Normalized()));
                }
            pts.Add((new(half - into, s.FloorY - 0.04f), new(-1, 0)));
            return pts;
        }
        var arch = Arch(s.Into, s.IntoTop);
        float end = along - s.Into;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var ix = new List<int>();
        void Tri(int a, int b, int c, Vector3 to) { if ((v[b] - v[a]).Cross(v[c] - v[a]).Dot(to) > 0) ix.AddRange([a, c, b]); else ix.AddRange([a, b, c]); }
        foreach (var (at, nn) in arch) foreach (float x in new[] { -end, end }) { v.Add(new(x, at.Y, at.X)); n.Add(new(0, nn.Y, nn.X)); }
        for (int i = 0; i + 1 < arch.Count; i++) { int a = 2 * i; var to = (n[a] + n[a + 2]).Normalized(); Tri(a, a + 1, a + 3, to); Tri(a, a + 3, a + 2, to); }
        foreach (float x in new[] { -end, end })
        {
            int c = v.Count; var to = new Vector3(-Mathf.Sign(x), 0, 0);
            v.Add(new(x, s.Knee, 0)); n.Add(to);
            foreach (var (at, _) in arch) { v.Add(new(x, at.Y, at.X)); n.Add(to); }
            for (int i = 0; i < arch.Count; i++) Tri(c, c + 1 + i, c + 1 + (i + 1) % arch.Count, to);
        }
        var none = v.Select(_ => Vector2.Zero).ToList();
        liner.Add((Baked(v, n, none, none, ix), turn, s.Wall));

        var hoop = Arch(s.Into + 0.03f, s.IntoTop + 0.03f);
        void Hoop(float x, float wide, float thick)
        {
            for (int i = 0; i + 1 < hoop.Count; i++)
            {
                Vector2 a = hoop[i].P, b = hoop[i + 1].P, m = (a + b) / 2, d = b - a;
                if (d.Length() < 0.01f) continue;
                liner.Add((new BoxMesh { Size = new Vector3(wide, thick, d.Length() + thick * 0.4f) }, turn * new Transform3D(new Basis(Vector3.Right, -Mathf.Atan2(d.Y, d.X)), new Vector3(x, m.Y, m.X)), RoomFrame));
            }
        }
        foreach (float e in Sides) Hoop(e * (end - 0.03f), 0.09f, 0.08f);
        int bays = Math.Max(2, (int)Mathf.Round(2 * end / 1.5f));
        for (int i = 1; i < bays; i++) { float x = -end + 2 * end * i / bays; if (Mathf.Abs(x + s.MidX) > 0.72f) Hoop(x, 0.06f, 0.05f); }
        const float sill = 0.245f;
        foreach (float e in Sides)
        {
            Low(new Vector3(2 * along - 0.02f, sill, s.Into - 0.02f), new Vector3(0, s.FloorY - KitFloorM + sill / 2, e * (half - s.Into / 2)));
            Low(new Vector3(s.Into - 0.03f, sill, 2 * (half - s.Into) + 0.02f), new Vector3(e * (along - s.Into / 2), s.FloorY - KitFloorM + sill / 2, 0));
        }
        void Low(Vector3 size, Vector3 at) => liner.Add((new BoxMesh { Size = size }, turn * new Transform3D(Basis.Identity, at), RoomFrame));
    }

    /// <summary>Makes a cut room of what has been built (nothing, if data/inside.json does not ask for it). dress: what hangs on its walls, and its small lights.</summary>
    private static void CutOpen(KitParts p, CutSpec s, Func<RoomWalls, RoomParts, (Vector3 At, float Reach, Color Colour)[]>? dress = null)
    {
        if (p.Look is not { } look) return;
        float ix = s.HalfX - s.Into, iz = s.HalfZ - s.Into, y = s.FloorY;
        var keep = p.Layer; p.Layer = KitParts.Layers.Body;
        if (p.Parts.Count == 0) p.Box(2 * ix - 0.2f, 0.02f, 2 * iz - 0.2f, s.MidX, y - 0.048f, 0, ViewStyle.HullFrame);   // under the deck: a building always has a body
        p.Layer = keep;
        var r = new RoomParts();
        HullOf(p, r, s.LowWalls ? null : p.Low, s);
        var liner = r.Of(RoleLiner);
        if (s.Shape == CutShape.Box) BoxLining(liner, s.HalfX, s.HalfZ, s.Chamfer, s.Into, s.Knee, s.Knee - 0.04f, s.LieM * 0.8f, 0.8f, s.Top - s.IntoTop);
        else BarrelLining(liner, s);
        Hatches(r, ix, iz, s.Into, s.Hatches, s.MidX, y - KitFloorM);
        var things = r.Of(RoleThings);
        things.Add((new BoxMesh { Size = new Vector3(2 * ix - 0.02f, 0.03f, 2 * iz - 0.02f) }, new Transform3D(Basis.Identity, new Vector3(s.MidX, y - 0.015f, 0)), s.Deck with { A = SurfDeck }));
        for (int i = p.Decks; i < p.Inside.Count; i++)
        {
            var (mesh, at, c) = p.Inside[i];
            (p.Beds.Contains(i) ? r.Of(RoleWhole) : things).Add((mesh, at, c == p.Accent ? c with { A = HullLook.Matte } : c));
        }
        // the strip light along the back wall; where the roof is an arc it sits where the arc begins
        float stripY = Mathf.Min(s.Shape == CutShape.Box ? s.Knee - 0.10f : Mathf.Max(s.Knee - 0.05f, 2.2f), 2.56f), back = -iz + 0.01f;
        if (s.Shape == CutShape.Barrel && !s.AlongZ && stripY > s.Knee)
        {
            float rx = Mathf.Min(s.LieM, s.HalfZ) - s.Into, ry = s.Top - s.Knee - s.IntoTop;
            back += rx * (1 - Mathf.Sqrt(1 - (stripY - s.Knee) * (stripY - s.Knee) / (ry * ry)));
        }
        RoomWalls walls = new(Wall(0, 0, -1, 0), Wall(1, 0, 0, -90), Wall(0, 0, 1, 180), Wall(-1, 0, 0, 90));
        Fit Wall(float x, float _, float z, float yaw) => new(r.Of(RoleHung, new Vector3(x, 0, z)), new Vector3(x == 0 ? 0 : s.MidX + x * (ix - 0.01f), y, z * (iz - 0.01f)), yaw);
        var strip = new Fit(r.Of(RoleHung, new Vector3(0, 0, -1)), new Vector3(s.MidX, 0, back), 0);
        float run = 2 * ix * 0.80f;
        strip.Box(run + 0.1f, 0.05f, 0.07f, 0, stripY + 0.035f, 0.05f, FitGrey); strip.Box(run, 0.03f, 0.045f, 0, stripY, 0.06f, RoomGlow);
        var spots = dress?.Invoke(walls, r) ?? [];

        float ceiling = s.Top - s.IntoTop, lampY = Mathf.Min(ceiling - 0.25f, y + 2.36f);
        (Vector3, Vector3) Hung(Vector3 at) => (new(at.X - at.Z / 2, lampY, at.Y), new(at.X + at.Z / 2, lampY, at.Y));
        (Vector3, Vector3)[] lamps = [Hung(look.At[0]), Hung(look.At[1]), (new(s.MidX - run / 2, stripY - 0.05f, back + 0.28f), new(s.MidX + run / 2, stripY - 0.05f, back + 0.28f))];
        var from = new Vector3(s.MidX - ix, y, -iz); var size = new Vector3(2 * ix, ceiling - y, 2 * iz);
        var stripe = p.Accent.Lerp(new Color(0.2f, 0.2f, 0.2f), 0.35f).SrgbToLinear();
        p.Cut = (r.Build(), new CutRoom
        {
            Half = new Vector2(s.HalfX, s.HalfZ), Chamfer = s.Chamfer, KneeY = s.Knee, TopY = s.Top, Shape = s.Shape, LieM = s.LieM, MidX = s.MidX, AlongZ = s.AlongZ,
            Section = s.Soil ? new Vector3(0.085f, 0.040f, 0.022f) : new Vector3(0.034f, 0.031f, 0.029f), Stripe = new Vector3(stripe.R, stripe.G, stripe.B),
            Lane = new Vector4(0, ix, iz, 0), Dusty = look.Dusty, AlwaysOpen = s.AlwaysOpen, Look = look,
            Light = BakeLight(r.Solid(), from, size, lamps), LightFrom = from, LightSize = size, Lamps = lamps, Spots = spots,
        });
    }

    // ---- small things for the walls ------------------------------------------------------------------------------------------------------------

    private static readonly Color Warm = new(1.0f, 0.66f, 0.36f), Cool = new(0.25f, 0.62f, 0.75f);

    private static void Picture(Fit f, float x, float y, float wide, float high, Color ground, Color shape, bool round = true)
    {
        f.Box(wide + 0.05f, high + 0.05f, 0.012f, x, y, 0.008f, FitDark);
        f.Box(wide, high, 0.012f, x, y, 0.014f, ground);
        if (round) f.Cyl(Mathf.Min(wide, high) * 0.26f, 0.010f, x + wide * 0.10f, y + high * 0.08f, 0.020f, shape, seg: 18, pitch: 90);
        else for (int i = 0; i < 3; i++) f.Box(wide * (0.9f - i * 0.22f), high * 0.16f, 0.008f, x - wide * i * 0.04f, y - high * (0.34f - i * 0.17f), 0.021f + i * 0.002f, shape.Darkened(i * 0.16f));
    }

    /// <summary>A shelf of books, tins and boxes.</summary>
    private static void Shelf(Fit f, float x, float y, float wide, int own)
    {
        f.Box(wide, 0.028f, 0.22f, x, y, 0.12f, FitTop);
        foreach (float s in Sides) f.Box(0.025f, 0.12f, 0.16f, x + s * (wide / 2 - 0.08f), y - 0.07f, 0.09f, FitGrey);
        Color[] all = [RoomTeal, RoomRed, FitPaper, RoomBlue, FitFood, RoomCloth, FitMug];
        float at = x - wide / 2 + 0.06f;
        for (int i = own; at < x + wide / 2 - 0.10f; i++)
        {
            var c = all[i * 5 % 7];
            if (i % 6 == 4) { f.Cyl(0.05f, 0.13f, at + 0.05f, y + 0.08f, 0.12f, c, seg: 10); at += 0.13f; }
            else if (i % 6 == 5) { f.Box(0.16f, 0.12f, 0.15f, at + 0.08f, y + 0.074f, 0.12f, c); at += 0.19f; }
            else { float hi = 0.16f + i * 7 % 4 * 0.018f; f.Box(0.040f, hi, 0.145f, at + 0.02f, y + 0.014f + hi / 2, 0.12f, c); at += 0.046f; }
        }
    }

    /// <summary>A string of small lamps from one place on a wall to another, hanging through between.</summary>
    private static void Festoon(Fit f, float x0, float x1, float y, float sag)
    {
        int n = Math.Max(4, (int)(Mathf.Abs(x1 - x0) / 0.26f));
        for (int i = 0; i <= n; i++)
        {
            float u = i / (float)n, x = Mathf.Lerp(x0, x1, u), at = y - sag * 4 * u * (1 - u), next = y - sag * 4 * (u + 1f / n) * (1 - u - 1f / n), step = (x1 - x0) / n;
            f.Box(0.035f, 0.05f, 0.035f, x, at - 0.045f, 0.05f, RoomGlow);
            if (i < n) f.Box(Mathf.Sqrt(step * step + (next - at) * (next - at)), 0.010f, 0.010f, x + step / 2, (at + next) / 2, 0.05f, FitDark, roll: Mathf.RadToDeg(Mathf.Atan2(next - at, step)));
        }
    }

    private static void Extinguisher(Fit f, float x, float y)
    {
        f.Cyl(0.062f, 0.34f, x, y, 0.09f, FitRed, seg: 12); f.Cyl(0.026f, 0.08f, x, y + 0.21f, 0.09f, FitDark, seg: 8); f.Box(0.10f, 0.03f, 0.10f, x, y - 0.10f, 0.05f, FitDark);
    }

    private static void Towel(Fit f, float x, float y, Color c)
    {
        f.Box(0.03f, 0.05f, 0.07f, x, y, 0.04f, FitSteel); f.Box(0.22f, 0.46f, 0.035f, x, y - 0.22f, 0.05f, c); f.Box(0.225f, 0.05f, 0.038f, x, y - 0.36f, 0.05f, c.Lightened(0.25f));
    }

    // ---- the rooms, one by one -----------------------------------------------------------------------------------------------------------------

    /// <summary>The common room: a string of lamps over the windows, books and games, the big screen on the east wall, what the children drew.</summary>
    private static (Vector3, float, Color)[] CommonDress(RoomWalls on, float w, float d)
    {
        float a = w / 2 - 1.12f, b = d / 2 - 1.12f;
        foreach (var f in new[] { on.N, on.S }) foreach (float s in Sides) Window(f, s * a, 1.60f);
        foreach (var f in new[] { on.N, on.S, on.W }) { Festoon(f, -a - 0.75f, -0.62f, 2.34f, 0.10f); Festoon(f, 0.62f, a + 0.75f, 2.34f, 0.10f); }
        Shelf(on.N, -a, 0.98f, 1.10f, 2); Shelf(on.N, a - 0.10f, 0.98f, 0.80f, 9);
        on.E.Box(1.30f, 0.78f, 0.05f, b + 0.02f, 1.68f, 0.03f, FitDark); on.E.Box(1.22f, 0.70f, 0.01f, b + 0.02f, 1.68f, 0.06f, FitScreen);
        Picture(on.E, -b - 0.30f, 1.72f, 0.44f, 0.34f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte));
        Picture(on.E, -b + 0.28f, 1.60f, 0.36f, 0.48f, new Color(0.10f, 0.13f, 0.22f, HullLook.Matte), new Color(0.24f, 0.44f, 0.66f, HullLook.Matte));
        Window(on.W, b, 1.60f);
        on.W.Box(0.95f, 0.66f, 0.02f, -b, 1.62f, 0.012f, FitTop.Darkened(0.15f));                                        // the pinboard
        for (int i = 0; i < 7; i++) on.W.Box(0.17f, 0.12f + i % 2 * 0.08f, 0.006f, -b - 0.34f + i % 4 * 0.23f, 1.78f - i / 4 * 0.27f, 0.026f + i * 0.0004f, i % 3 == 0 ? FitPaper : i % 3 == 1 ? RoomCloth : FitMug, roll: i * 37 % 11 - 5);
        return [(new(-a, 2.2f, -d / 2 + 0.5f), 1.1f, Warm * 0.8f), (new(a, 2.2f, -d / 2 + 0.5f), 1.1f, Warm * 0.8f), (new(w / 2 - 0.6f, 1.6f, b), 1.4f, Cool * 0.8f), (new(-w / 2 + 0.5f, 2.1f, 0), 1.6f, Warm * 0.6f)];
    }
}
