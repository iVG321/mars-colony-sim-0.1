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
        /// <summary>Sides with a hatch (1 north, 2 east, 4 south, 8 west).</summary>
        public int Hatches { get; init; } = 15;
        /// <summary>The low walls are its only walls (a vault under soil): they stay.</summary>
        public bool LowWalls { get; init; }
        public bool Soil { get; init; }
        /// <summary>There are more decks over it: they are no part of the cut room.</summary>
        public bool OneDeck { get; init; }
        /// <summary>The soil heaped over it, if there is any: how high it lies at (x, z), out past its walls too.</summary>
        public Func<float, float, float>? Bank { get; init; }
        /// <summary>Where the channel its walls stand in lies (m).</summary>
        public float FootY { get; init; }
        /// <summary>Nothing in it is cut where a wall sinks: beds and racks with plants on them, which another layer draws.</summary>
        public bool AllWhole { get; init; }
        public Color Deck { get; init; } = new(0.50f, 0.53f, 0.56f); public Color Wall { get; init; } = RoomWall;

        /// <summary>How far in a barrel's long wall has curved at that height, inside.</summary>
        public float Curve(float y)
        {
            if (Shape != CutShape.Barrel || y <= Knee) return 0;
            float half = (AlongZ ? HalfX : HalfZ) - Into;
            if (LieM < 0) { float small = -LieM - IntoTop, up = y - Top - LieM; return Mathf.Max(0, half - Mathf.Sqrt(Mathf.Max(0, small * small - up * up))); }
            float rx = Mathf.Min(LieM, half + Into) - Into, ry = Top - Knee - IntoTop, u = (y - Knee) / ry;
            return rx * (1 - Mathf.Sqrt(Mathf.Max(0, 1 - u * u)));
        }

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
        var up = new List<((object, int) Key, Aabb Box)>(); var beside = new List<((object, int) Key, Aabb Box)>();
        foreach (var list in new[] { p.Roof, p.RoofLit, p.Windows, p.Lamps })
            for (int i = 0; i < list.Count; i++)
            {
                if (gear.ContainsKey((list, i))) continue;
                var box = list[i].Item2 * list[i].Item1.GetAabb();
                var mid = box.GetCenter() - new Vector3(s.MidX, 0, 0);
                float outX = Mathf.Abs(mid.X) - box.Size.X / 2 - s.HalfX, outZ = Mathf.Abs(mid.Z) - box.Size.Z / 2 - s.HalfZ;
                if (Mathf.Max(outX, outZ) > 0.03f && box.End.Y < (s.Bank != null ? 0.8f : 1.8f))   // on a bank of soil stand the posts of its way in: those go with the bank
                    beside.Add(((list, i), box.Grow(0.02f)));
                else if (box.Position.Y > s.Top - 0.14f || box.End.Y > s.Top + 0.25f && box.Position.Y > s.Knee + 0.02f) up.Add(((list, i), box.Grow(0.02f)));
            }
        foreach (var (piece, box) in Together(up))
        {
            var c = box.GetCenter();
            foreach (var key in piece) gear[key] = new Vector3(c.X, Mathf.Max(box.Size.X, box.Size.Z) / 2, c.Z);
        }
        foreach (var (piece, box) in Together(beside)) if (box.Position.Y < 0.12f) yard.UnionWith(piece);   // what does not reach the ground hangs on the wall

        static IEnumerable<(List<(object, int)>, Aabb)> Together(List<((object, int) Key, Aabb Box)> all)
        {
            var with = Enumerable.Range(0, all.Count).ToArray();
            int Root(int i) { while (with[i] != i) i = with[i] = with[with[i]]; return i; }
            for (int i = 0; i < all.Count; i++) for (int j = 0; j < i; j++) if (all[i].Box.Intersects(all[j].Box)) with[Root(i)] = Root(j);
            return Enumerable.Range(0, all.Count).GroupBy(Root).Select(g => (g.Select(i => all[i].Key).ToList(), g.Select(i => all[i].Box).Aggregate((a, b) => a.Merge(b)))).ToList();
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
            if (s.LieM < 0)
            {
                // one flat arc from wall to wall
                float big = -s.LieM, high = Mathf.Sqrt(big * big - half * half), small = big - top, reach = Mathf.Asin((half - into) / small), mid = s.Top - big;
                for (int i = 0; i <= 18; i++) { float a = Mathf.Lerp(-reach, reach, i / 18f); var o = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); pts.Add((new Vector2(0, mid) + o * small, -o)); }
                pts.Add((new(half - into, s.FloorY - 0.04f), new(-1, 0)));
                return pts;
            }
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
    }

    /// <summary>How high the solid part between the two skins of a wall reaches: just under where a sunk wall is cut (data/inside.json, sill_m).</summary>
    private static float FillTop => View.Inside.Book.SillM - 0.004f;
    /// <summary>Half the way through a hatch and its posts (m), and how high its doorstep is: as a passage's floor.</summary>
    private const float WayHalfM = 0.61f, DoorstepM = 0.205f;

    /// <summary>What lies between the two skins of a room's walls, up to where they are cut when they sink: so one looks at a wall cut through and not
    /// into a trough. A gap at each hatch, with a doorstep; it is shut while nothing is docked there.</summary>
    private static void LowWall(RoomParts r, float hw, float hd, float cut, float into, int hatches = 15, float midX = 0, float up = 0, bool diagonal = true, bool steps = false)
    {
        var liner = r.Of(RoleLiner);
        float top = FillTop, thick = into - (diagonal ? 0.02f : 0.05f), shy = diagonal ? 0 : 0.021f;   // a barrel's wall plates lie a little inside its line
        for (int side = 0; side < 4; side++)
        {
            bool alongX = side % 2 == 0;
            float half = alongX ? hw - (diagonal ? cut : 0.04f) : hd - (diagonal ? cut : into - 0.01f), away = (alongX ? hd : hw) - into / 2 - shy;
            var way = side switch { 0 => new Vector3(0, 0, -1), 1 => new Vector3(1, 0, 0), 2 => new Vector3(0, 0, 1), _ => new Vector3(-1, 0, 0) };
            void Fill(List<(Mesh, Transform3D, Color)> to, float from, float upTo, float high, Color c, float slim = 0)
            {
                var at = way * away + (alongX ? new Vector3((from + upTo) / 2, 0, 0) : new Vector3(0, 0, (from + upTo) / 2));
                Bar(to, alongX ? upTo - from : thick - slim, high, alongX ? thick - slim : upTo - from, midX + at.X, up + high / 2, at.Z, c);
            }
            if ((hatches >> side & 1) == 0) { Fill(liner, -half, half, top, RoomFrame); continue; }
            float from = -half;
            foreach (var (off, bit) in DoorSpots(side, hw, hd, steps))
            {
                Fill(liner, from, off - WayHalfM, top, RoomFrame); from = off + WayHalfM;
                Fill(liner, off - WayHalfM, off + WayHalfM, DoorstepM, RoomSteel);
                Fill(r.Of(RoleLeaf, new Vector3(bit, 0, 0)), off - WayHalfM, off + WayHalfM, top, RoomFrame, 0.004f);
            }
            Fill(liner, from, half, top, RoomFrame);
        }
        if (!diagonal) return;
        foreach (float a in Sides) foreach (float b in Sides)
            Bar(liner, cut * 1.38f, top, into - 0.03f, midX + a * (hw - cut / 2 - 0.064f), up + top / 2, b * (hd - cut / 2 - 0.064f), RoomFrame, a * b > 0 ? 45 : -45);
    }

    /// <summary>The steel channel a room's walls stand in (data/inside.json, foot), bolted down every so often. It lies in the yard's light and stays, however the walls sink.</summary>
    private static void WallFoot(RoomParts r, float hw, float hd, float cut, float midX = 0, float up = 0)
    {
        for (int side = 0; side < 4; side++)
            FootRun(r, new Vector3(midX, up, 0) + Radial(side * 90f) * (side % 2 == 0 ? hd : hw), side * 90f, 2 * ((side % 2 == 0 ? hw : hd) - cut) + 0.05f);
        if (cut < 0.1f) return;
        foreach (float a in Sides) foreach (float b in Sides)
            FootRun(r, new Vector3(midX + a * (hw - cut / 2), up, b * (hd - cut / 2)), Mathf.RadToDeg(Mathf.Atan2(a, b)), cut * 1.414f + 0.05f, bolts: false);
    }

    /// <summary>A length of it along a wall: at the wall's outer skin, looking out by yaw.</summary>
    private static void FootRun(RoomParts r, Vector3 at, float yaw, float len, bool bolts = true)
    {
        const float plinth = 0.05f;   // how far the hulls' own plinths stand out: it goes round them
        var foot = View.Inside.Book.Foot;
        var f = new Fit(r.Of(RoleYard), at, yaw);
        float deep = plinth + foot.Out + 0.02f, mid = deep / 2 - 0.02f, face = plinth + foot.Out;
        f.Box(len, foot.High, deep, 0, foot.High / 2, mid, FootSteel);
        f.Box(len + 0.01f, foot.Lip, deep + 0.03f, 0, foot.High + foot.Lip / 2, mid + 0.005f, FootSteel.Darkened(0.35f));
        if (!bolts) return;
        int n = Math.Max(1, (int)(len / foot.BoltEvery));
        for (int i = 0; i < n; i++)
        {
            float x = ((i + 0.5f) / n - 0.5f) * len;
            f.Box(0.16f, 0.02f, 0.13f, x, 0.03f, face + 0.05f, FootSteel.Darkened(0.35f));
            f.Box(0.03f, foot.High - 0.02f, 0.10f, x, foot.High / 2, face + 0.04f, FootSteel);
            foreach (float s in Sides) f.Cyl(0.018f, 0.04f, x + s * 0.052f, 0.05f, face + 0.07f, RoomFrame, seg: 6);
        }
    }
    private static readonly Color FootSteel = new(0.46f, 0.47f, 0.48f, 0.8f);

    /// <summary>The soil against a buried room, cut level with its walls: from the wall out to where the bank comes down to that height.</summary>
    private static ArrayMesh SoilCut(CutSpec s, Func<float, float, float> bank)
    {
        const float stepM = 0.5f;
        var v = new List<Vector3>(); var ix = new List<int>();
        float hx = s.HalfX - 0.06f, hz = s.HalfZ - 0.06f;
        void Ray(float x, float z, Vector2 way)
        {
            float t = 0;
            while (t < 4f && bank(x + way.X * t, z + way.Y * t) > FillTop) t += 0.03f;
            v.Add(new(x, FillTop, z)); v.Add(new(x + way.X * t, FillTop, z + way.Y * t));
        }
        for (int side = 0; side < 4; side++)
        {
            float yaw = side * 90f; Vector3 o = Radial(yaw), along = Radial(yaw + 90f);
            float away = side % 2 == 0 ? hz : hx, half = side % 2 == 0 ? hx : hz;
            int n = (int)Mathf.Ceil(2 * half / stepM);
            for (int i = 0; i <= n; i++) { var p = o * away + along * Mathf.Lerp(-half, half, i / (float)n); Ray(p.X, p.Z, new Vector2(o.X, o.Z)); }
            var corner = o * away + along * half;
            for (int i = 1; i < 6; i++) { var w = Radial(yaw + i * 15f); Ray(corner.X, corner.Z, new Vector2(w.X, w.Z)); }
        }
        int rays = v.Count / 2;
        for (int i = 0; i < rays; i++)
        {
            int a = 2 * i, b = 2 * ((i + 1) % rays);
            foreach (var (p, q, t) in new[] { (a, a + 1, b + 1), (a, b + 1, b) }) { if ((v[q] - v[p]).Cross(v[t] - v[p]).Y > 0) ix.AddRange([p, t, q]); else ix.AddRange([p, q, t]); }
        }
        var none = v.Select(_ => Vector2.Zero).ToList();
        return Baked(v, v.Select(_ => Vector3.Up).ToList(), none, none, ix);
    }

    /// <summary>The inside of a round room: its wall up to the shoulder, the shoulder, a post every so often, the low wall.</summary>
    private static void DrumLining(RoomParts parts, CutSpec s)
    {
        var liner = parts.Of(RoleLiner);
        float r = s.HalfX - s.Into, cap = s.HalfX - s.LieM, rise = s.Top - s.Knee - s.IntoTop;
        var line = new List<(float R, float Y)> { (r, s.FloorY - 0.04f), (r, s.Knee) };
        for (int k = 1; k <= 6; k++) { float t = k / 6f * Mathf.Pi / 2; line.Add((cap + (r - cap) * Mathf.Cos(t), s.Knee + rise * Mathf.Sin(t))); }
        line.Add((0, s.Knee + rise));
        liner.Add((Flipped(Lathe(line, 0, 360, 48)), Transform3D.Identity, s.Wall));
        const int around = 40;
        for (int i = 0; i < around; i++)
        {
            float yaw = (i + 0.5f) * 360f / around; var o = Radial(yaw);
            void Low(List<(Mesh, Transform3D, Color)> to, float high, Color c) => Bar(to, Mathf.Tau * s.HalfX / around + 0.02f, high, s.Into - 0.02f, o.X * (s.HalfX - s.Into / 2 + 0.02f), high / 2, o.Z * (s.HalfX - s.Into / 2 + 0.02f), c, yaw);
            int side = (int)Mathf.Round(yaw / 90f) % 4; bool door = Mathf.Abs(yaw - Mathf.Round(yaw / 90f) * 90f) < 5f;
            if (door) { Low(liner, DoorstepM, RoomSteel); Low(parts.Of(RoleLeaf, new Vector3(new[] { 2, 1, 0, 3 }[side], 0, 0)), FillTop, RoomFrame); }
            else Low(liner, FillTop, RoomFrame);
            FootRun(parts, o * s.HalfX, yaw, Mathf.Tau * (s.HalfX + 0.11f) / around + 0.01f, bolts: i % 2 == 0);
            foreach (float y in new[] { 2.72f, s.Knee - 0.03f }) Bar(liner, Mathf.Tau * r / around + 0.01f, 0.09f, 0.06f, o.X * (r - 0.03f), y, o.Z * (r - 0.03f), RoomFrame, yaw);   // the ring its second deck hung on
        }
        for (int i = 0; i < 8; i++) { float yaw = 22.5f + i * 45f; var o = Radial(yaw); Bar(liner, 0.09f, s.Knee, 0.09f, o.X * (r - 0.035f), s.Knee / 2, o.Z * (r - 0.035f), RoomFrame, yaw); }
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
        var without = new HashSet<(object, int)>(s.LowWalls ? [] : p.Low);
        if (s.OneDeck)
            foreach (var list in new[] { p.Roof, p.RoofLit, p.Windows, p.Lamps })
                for (int i = 0; i < list.Count; i++) if ((list[i].Item2 * list[i].Item1.GetAabb()).End.Y > s.Top + 0.06f) without.Add((list, i));
        HullOf(p, r, without, s);
        var liner = r.Of(RoleLiner);
        if (s.Shape == CutShape.Box) BoxLining(liner, s.HalfX, s.HalfZ, s.Chamfer, s.Into, s.Knee, s.Knee - 0.04f, s.LieM * 0.8f, 0.8f, s.Top - s.IntoTop);
        else if (s.Shape == CutShape.Barrel) BarrelLining(liner, s);
        else DrumLining(r, s);
        if (s.Shape != CutShape.Drum)
        {
            LowWall(r, s.HalfX, s.HalfZ, s.Chamfer, s.Into, s.Hatches, s.MidX, y - KitFloorM, diagonal: s.Shape == CutShape.Box, steps: p.Steps);
            if (s.Bank == null) WallFoot(r, s.HalfX, s.HalfZ, s.Shape == CutShape.Box ? s.Chamfer : 0, s.MidX, s.FootY);
        }
        if (s.Bank is { } bank) r.Of(RoleHull).Add((SoilCut(s, bank), Transform3D.Identity, HullLook.Earthy(SoilCap)));
        float leans = s.Curve(y - KitFloorM + 2.18f);
        Hatches(p, r, ix, iz, s.Into, s.Hatches, s.MidX, y - KitFloorM, s.AlongZ ? new Vector2(leans, 0) : new Vector2(0, leans), p.Steps);
        var things = r.Of(RoleThings);
        things.Add((s.Shape == CutShape.Drum ? new CylinderMesh { TopRadius = ix - 0.01f, BottomRadius = ix - 0.01f, Height = 0.03f, RadialSegments = 40, Rings = 1 } : new BoxMesh { Size = new Vector3(2 * ix - 0.02f, 0.03f, 2 * iz - 0.02f) }, new Transform3D(Basis.Identity, new Vector3(s.MidX, y - 0.015f, 0)), s.Deck with { A = SurfDeck }));
        for (int i = p.Decks; i < p.Inside.Count; i++)
        {
            var (mesh, at, c) = p.Inside[i];
            (s.AllWhole || p.Beds.Contains(i) ? r.Of(RoleWhole) : things).Add((mesh, at, c == p.Accent ? c with { A = HullLook.Matte } : c));
        }
        // the strip light along the back wall; where the roof is an arc it sits where the arc begins
        float stripY = Mathf.Min(s.Shape == CutShape.Box ? s.Knee - 0.10f : Mathf.Max(s.Knee - 0.05f, 2.2f), 2.56f), back = -iz + 0.01f;
        if (!s.AlongZ) back += s.Curve(stripY);
        RoomWalls walls = new(Wall(0, 0, -1, 0), Wall(1, 0, 0, -90), Wall(0, 0, 1, 180), Wall(-1, 0, 0, 90));
        Fit Wall(float x, float _, float z, float yaw) => new(r.Of(RoleHung, new Vector3(x, 0, z)), new Vector3(x == 0 ? 0 : s.MidX + x * (ix - 0.01f), y, z * (iz - 0.01f)), yaw);
        var strip = new Fit(r.Of(RoleHung, new Vector3(0, 0, -1)), new Vector3(s.MidX, 0, back), 0);
        float run = 2 * ix * (s.Shape == CutShape.Drum ? 0.5f : 0.80f);
        if (!s.AllWhole && s.Shape != CutShape.Drum)   // over beds of plants hang lamps enough
        {
            strip.Box(run + 0.1f, 0.05f, 0.07f, 0, stripY + 0.035f, 0.05f, FitGrey); strip.Box(run, 0.03f, 0.045f, 0, stripY, 0.06f, RoomGlow);
        }
        var spots = dress?.Invoke(walls, r) ?? [];

        if (p.Steps) GiveWay(r, s.HalfX, s.HalfZ, y);
        float ceiling = s.Top - s.IntoTop, lampY = Mathf.Min(ceiling - 0.25f, y + 2.36f);
        (Vector3, Vector3) Hung(Vector3 at) => (new(at.X - at.Z / 2, lampY, at.Y), new(at.X + at.Z / 2, lampY, at.Y));
        (Vector3, Vector3)[] lamps = [Hung(look.At[0]), Hung(look.At[1]), (new(s.MidX - run / 2, stripY - 0.05f, back + 0.28f), new(s.MidX + run / 2, stripY - 0.05f, back + 0.28f))];
        var from = new Vector3(s.MidX - ix, y, -iz); var size = new Vector3(2 * ix, ceiling - y, 2 * iz);
        var stripe = p.Accent.Lerp(new Color(0.2f, 0.2f, 0.2f), 0.35f).SrgbToLinear();
        p.Cut = (r.Build(), new CutRoom
        {
            Half = new Vector2(s.HalfX, s.HalfZ), Chamfer = s.Chamfer, KneeY = s.Knee, TopY = s.Top, Shape = s.Shape, LieM = s.LieM, MidX = s.MidX, AlongZ = s.AlongZ,
            Section = s.Soil ? new Vector3(0.085f, 0.040f, 0.022f) : new Vector3(0.034f, 0.031f, 0.029f), Stripe = new Vector3(stripe.R, stripe.G, stripe.B),
            Step = p.Steps ? StepM : 0, Lane = new Vector4(0, ix, iz, 0), Dusty = look.Dusty, FloorUp = y - KitFloorM, Look = look, RoofShare = s.Shape == CutShape.Box ? Mathf.Min(1, (s.Top - s.FloorY) / 3.34f) : 1,
            Light = BakeLight(r.Solid(), from, size, lamps, cells: 50_000), LightFrom = from, LightSize = size, Lamps = lamps, Spots = spots,
        });
    }

    private const float UnderM = 0.30f;   // how far the plates round the quarters reach down past their deck

    /// <summary>The crew quarters are not built like the others (Models.Habitat.cs, part by part): their hull and furniture gathered, and cut open the same way.</summary>
    private static (ArrayMesh Mesh, CutRoom Room) CutQuarters(View.Inside.RoomLook look, Color accent, IEnumerable<ModelPart> hull, KitParts kit, IReadOnlyList<(Mesh, Transform3D, Color)> furniture, int beds, float floorY, float midX, float halfX, float r, float axisY)
    {
        var p = new KitParts(accent) { Look = look };
        foreach (var part in hull) p.Roof.Add((part.Mesh, part.At, part.Colour!.Value with { A = part.Surface }));
        p.Roof.AddRange(kit.Roof); p.Windows.AddRange(kit.Windows); p.Lamps.AddRange(kit.Lamps); p.Inside.AddRange(furniture);
        for (int i = 0; i < beds; i++) p.Beds.Add(i);
        CutOpen(p, new CutSpec(halfX, r, 0.05f, axisY, axisY + r, r, CutShape.Barrel) { MidX = midX, FloorY = floorY, FootY = floorY - UnderM, Deck = new Color(0.50f, 0.50f, 0.49f) }, (on, parts) =>
        {
            // from its waist down the hull curves in under the deck: what stays of a cut wall is plates of its own sheet, ribs over their joints, down to the channel
            float low = floorY - UnderM, high = floorY - KitFloorM + View.Inside.Book.SillM - low;
            for (int side = 0; side < 4; side++)
            {
                bool longSide = side % 2 == 0;
                var on1 = new Fit(parts.Of(RoleHull), new Vector3(midX, low, 0) + Radial(side * 90f) * (longSide ? r : halfX), side * 90f);
                float len = 2 * (longSide ? halfX : r); int n = longSide ? 6 : 4;
                on1.Box(len, high + 0.2f, 0.03f, 0, high / 2 + 0.1f, 0.0f, ViewStyle.CrewRoof(accent) with { A = 1 });
                for (int i = 0; i <= n; i++) if (longSide || Mathf.Abs(i - n / 2f) > 0.6f) on1.Box(0.09f, high + 0.2f, 0.04f, (i / (float)n - 0.5f) * (len - 0.08f), high / 2 + 0.1f, 0.025f, ViewStyle.HullFrame);
            }
            return QuartersDress(on, midX, halfX, r);
        });
        kit.Doors.Clear(); kit.Doors.AddRange(p.Doors);
        return p.Cut!.Value;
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

    /// <summary>The crew quarters: a view over the galley, the shelf by the desk, curtains and a reading lamp at each bunk, what people brought from home.</summary>
    private static (Vector3, float, Color)[] QuartersDress(RoomWalls on, float midX, float halfX, float r)
    {
        // along the north wall x runs east, along the south one west
        Window(on.N, -2.75f, 1.72f); Window(on.N, -1.80f, 1.72f); Window(on.S, 1.45f, 1.66f); Window(on.S, -0.75f, 1.66f);
        Festoon(on.N, -3.30f, -0.62f, 2.28f, 0.08f); Festoon(on.N, 0.66f, 3.10f, 2.28f, 0.10f); Festoon(on.S, -3.10f, -0.66f, 2.28f, 0.10f);
        Shelf(on.N, 1.55f, 1.30f, 1.10f, 3); Picture(on.N, 2.62f, 1.62f, 0.46f, 0.36f, new Color(0.10f, 0.13f, 0.22f, HullLook.Matte), new Color(0.24f, 0.44f, 0.66f, HullLook.Matte));
        Shelf(on.S, 2.85f, 1.55f, 0.90f, 6); Picture(on.S, -2.20f, 1.66f, 0.52f, 0.38f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte));
        for (int i = 0; i < 4; i++) on.N.Box(0.13f, 0.16f, 0.006f, 0.95f + i * 0.17f, 1.92f - i % 2 * 0.05f, 0.012f, i % 2 == 0 ? FitPaper : FitMug, roll: i * 5 - 7);   // photographs
        foreach (var (f, to) in new[] { (on.N, 1f), (on.S, -1f) })
        {
            foreach (float y in new[] { BunkLowM, BunkHighM })
            {
                f.Box(0.40f, 0.02f, 0.12f, to * 4.55f, y + 0.55f, 0.07f, FitTop); f.Box(0.15f, 0.035f, 0.04f, to * 4.90f, y + 0.55f, 0.05f, RoomGlow);
                f.Cyl(0.03f, 0.08f, to * 4.62f, y + 0.60f, 0.07f, y > 1 ? FitOrange : RoomTeal, seg: 8); f.Box(0.10f, 0.13f, 0.02f, to * 4.46f, y + 0.625f, 0.06f, FitPaper);
                f.Box(0.16f, 0.12f, 0.006f, to * 3.90f, y + 0.46f, 0.012f, y > 1 ? RoomBlue : RoomRed); f.Box(0.12f, 0.15f, 0.006f, to * 4.14f, y + 0.48f, 0.012f, FitPaper);
            }
            for (int i = 0; i < 5; i++) f.Box(0.055f, 2.05f, 0.05f, to * (3.24f - i * 0.05f), 1.22f, 0.05f + i % 2 * 0.03f, (to > 0 ? RoomCloth : RoomTeal).Darkened(i % 2 * 0.18f));   // the curtain, drawn back
        }
        Extinguisher(on.E, -1.0f, 1.45f); Picture(on.E, 0.95f, 1.70f, 0.40f, 0.52f, FitPaper, RoomTeal);
        on.W.Box(0.44f, 0.30f, 0.05f, 1.35f, 1.62f, 0.03f, FitDark); on.W.Box(0.38f, 0.24f, 0.01f, 1.35f, 1.62f, 0.06f, FitScreen);
        for (int i = 0; i < 4; i++) { on.W.Box(0.03f, 0.05f, 0.07f, -1.85f + i * 0.17f, 1.72f, 0.04f, FitSteel); on.W.Box(0.15f, 0.62f + i % 2 * 0.1f, 0.08f, -1.85f + i * 0.17f, 1.38f, 0.07f, i % 2 == 0 ? RoomBlue : RoomCloth); }   // jackets
        float z = r - 0.55f, fy = 0.42f;
        return [(new(-2.3f, fy + 1.35f, -z), 1.2f, Warm * 0.7f), (new(4.7f, fy + 0.95f, -z), 0.9f, Warm * 0.9f), (new(4.7f, fy + 1.95f, -z), 0.9f, Warm * 0.8f), (new(4.7f, fy + 0.95f, z), 0.9f, Warm * 0.9f), (new(4.7f, fy + 1.95f, z), 0.9f, Warm * 0.8f),
                (new(1.9f, fy + 2.1f, -z), 1.3f, Warm * 0.6f), (new(-2.3f, fy + 1.1f, z - 0.2f), 0.9f, Cool * 0.8f)];
    }

    /// <summary>The inflatable: a ring of small lamps, the shelf and the pictures where no bunk stands, a lamp and a shelf over each bed; a landing at each hatch, for its hull stands back from its docks.</summary>
    private static (Vector3, float, Color)[] DrumDress(RoomParts parts, float r, float dock)
    {
        for (int side = 0; side < 4; side++) Bar(parts.Of(RoleLiner), side % 2 == 0 ? 1.5f : dock - r, 0.08f, side % 2 == 0 ? dock - r : 1.5f, side switch { 1 => 1, 3 => -1, _ => 0 } * (dock + r) / 2, 0.04f, side switch { 0 => -1, 2 => 1, _ => 0 } * (dock + r) / 2, RoomSteel);
        // the wall at an angle, east 0, south 90 (as the bunks are set): flat, so what hangs there stands off it by as much as it curves
        Fit At(float deg) { float a = Mathf.DegToRad(deg); var o = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); return new(parts.Of(RoleHung, o), new Vector3(0, KitFloorM, 0) + o * (r - 0.01f), 270 - deg); }
        const int lamps = 36;
        for (int i = 0; i < lamps; i++) { var f = At(i * 360f / lamps); f.Box(0.04f, 0.055f, 0.04f, 0, 2.44f + i % 2 * 0.03f, 0.05f, RoomGlow); f.Box(Mathf.Tau * r / lamps, 0.010f, 0.010f, 0, 2.50f, 0.04f, FitDark); }
        foreach (float deg in new[] { 45f, 135f, 225f })
        {
            var f = At(deg);
            foreach (float y in new[] { BunkLowM, BunkHighM })
            {
                f.Box(0.44f, 0.02f, 0.13f, 0.25f, y + 0.56f, 0.09f, FitTop); f.Box(0.16f, 0.035f, 0.04f, 0.62f, y + 0.55f, 0.10f, RoomGlow);
                f.Cyl(0.03f, 0.08f, 0.36f, y + 0.61f, 0.09f, y > 1 ? FitOrange : RoomTeal, seg: 8); f.Box(0.10f, 0.13f, 0.02f, 0.18f, y + 0.635f, 0.08f, FitPaper);
                f.Box(0.16f, 0.12f, 0.006f, -0.30f, y + 0.46f, 0.02f, y > 1 ? RoomBlue : RoomRed); f.Box(0.12f, 0.15f, 0.006f, -0.06f, y + 0.46f, 0.014f, FitPaper);
            }
            for (int i = 0; i < 5; i++) f.Box(0.055f, 2.05f, 0.05f, -1.10f - i * 0.05f, 1.22f, 0.24f + i % 2 * 0.03f, (deg == 135 ? RoomTeal : RoomCloth).Darkened(i % 2 * 0.18f));
        }
        var free = At(315f);
        Shelf(free, 0, 1.15f, 0.95f, 3); Shelf(free, 0, 1.62f, 0.95f, 8);
        foreach (float deg in new[] { 292f, 338f }) Window(At(deg), 0, 1.66f);
        Picture(At(250f), 0, 1.66f, 0.46f, 0.36f, new Color(0.10f, 0.13f, 0.22f, HullLook.Matte), new Color(0.24f, 0.44f, 0.66f, HullLook.Matte));
        Picture(At(200f), 0, 1.60f, 0.40f, 0.52f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte));
        Extinguisher(At(16f), 0, 1.45f); Window(At(110f), 0, 1.66f); Window(At(160f), 0, 1.66f);
        Vector3 Near(float deg, float y, float into) => new(Mathf.Cos(Mathf.DegToRad(deg)) * (r - into), y, Mathf.Sin(Mathf.DegToRad(deg)) * (r - into));
        return [.. new[] { 45f, 135f, 225f }.SelectMany(a => new[] { (Near(a, 1.0f, 0.5f), 0.9f, Warm * 0.9f), (Near(a, 2.0f, 0.5f), 0.9f, Warm * 0.8f) }), (Near(315f, 2.1f, 0.6f), 1.6f, Warm * 0.7f), (Near(270f, 2.2f, 0.6f), 1.5f, Warm * 0.6f)];
    }

    /// <summary>A buried home: no window to look out of, so there are lit pictures of somewhere else, shelves and strings of lamps, over and over down its length; pipes at the foot of the walls.</summary>
    private static (Vector3, float, Color)[] BuriedDress(RoomWalls on, float w, float d, int seats)
    {
        Color sky = new(0.34f, 0.60f, 0.86f, SurfLamp), meadow = new(0.30f, 0.52f, 0.22f, SurfLamp);
        void Along(Fit f, float len, int own)
        {
            foreach (float s in Sides)
            {
                float room = len / 2 - 0.80f; int n = Math.Max(1, (int)(room / 2.6f)); float bay = room / n;
                f.Cyl(0.035f, room - 0.2f, s * (0.80f + room / 2), 0.24f, 0.06f, FitSteel, seg: 8, roll: 90); f.Cyl(0.022f, room - 0.2f, s * (0.80f + room / 2), 0.34f, 0.05f, FitOrange, seg: 8, roll: 90);
                for (int i = 0; i < n; i++)
                {
                    float x = s * (0.80f + bay * (i + 0.5f));
                    switch ((i * 2 + (s > 0 ? 1 : 0) + own) % 4)
                    {
                        case 0:   // a window that is a lamp
                            f.Box(1.04f, 0.62f, 0.05f, x, 1.32f, 0.03f, FitDark); f.Box(0.94f, 0.34f, 0.012f, x, 1.41f, 0.058f, sky); f.Box(0.94f, 0.18f, 0.012f, x, 1.15f, 0.058f, meadow); f.Box(0.03f, 0.54f, 0.03f, x, 1.32f, 0.06f, FitDark);
                            break;
                        case 1: Shelf(f, x, 1.12f, 1.10f, i + own); break;
                        case 2:
                            Picture(f, x - 0.32f, 1.34f, 0.44f, 0.34f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte)); Picture(f, x + 0.28f, 1.30f, 0.34f, 0.44f, FitPaper, RoomTeal);
                            break;
                        default:
                            f.Box(0.30f, 0.42f, 0.12f, x, 1.30f, 0.07f, FitShell); f.Box(0.20f, 0.12f, 0.01f, x, 1.39f, 0.136f, FitScreen); Extinguisher(f, x + 0.36f, 1.20f);
                            break;
                    }
                    Festoon(f, x - bay * 0.46f, x + bay * 0.46f, 1.80f, 0.07f);
                }
            }
        }
        Along(on.N, w, 0); Along(on.E, d, 1); Along(on.S, w, 2); Along(on.W, d, 3);
        float a = w / 2 - 0.5f, b = d / 2 - 0.5f;
        return [(new(-w / 4, 1.6f, -b), 2.2f, Warm * 0.6f), (new(w / 4, 1.6f, -b), 2.2f, Warm * 0.6f), (new(a, 1.6f, -d / 4), 2.0f, Warm * 0.6f), (new(a, 1.6f, d / 4), 2.0f, Warm * 0.6f), (new(-w / 4, 1.6f, b), 2.0f, Warm * 0.5f), (new(w / 4, 1.6f, b), 2.0f, Warm * 0.5f)];
    }

    /// <summary>A base with more decks: the view over the galley and the desk, lamps and shelves at the bunks, the plan of the colony by the way in.</summary>
    private static (Vector3, float, Color)[] HubDress(RoomWalls on, float w, float d)
    {
        float a = w / 2 - 1.3f, b = d / 2 - 1.25f, bed = w / 2 - KitWallT - 1.08f;
        Window(on.N, -1.70f, 1.72f); Window(on.N, 1.70f, 1.86f); Festoon(on.N, -a - 0.4f, -0.66f, 2.40f, 0.09f); Festoon(on.N, 0.66f, a + 0.4f, 2.40f, 0.09f);
        Festoon(on.S, -a - 0.4f, -0.66f, 2.40f, 0.09f); Festoon(on.S, 0.66f, a + 0.4f, 2.40f, 0.09f); Festoon(on.E, -b - 0.5f, -0.66f, 2.40f, 0.08f); Festoon(on.E, 0.66f, b + 0.5f, 2.40f, 0.08f);
        Shelf(on.N, -a + 0.1f, 1.50f, 0.90f, 4); Window(on.S, a - 0.2f, 1.66f); Extinguisher(on.S, 0.95f, 1.45f);
        on.W.Box(1.10f, 0.72f, 0.03f, b, 1.62f, 0.016f, FitDark); on.W.Box(1.02f, 0.64f, 0.01f, b, 1.62f, 0.036f, FitScreen); Picture(on.W, -b, 1.66f, 0.52f, 0.38f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte));
        Picture(on.E, -b, 1.70f, 0.40f, 0.52f, new Color(0.10f, 0.13f, 0.22f, HullLook.Matte), new Color(0.24f, 0.44f, 0.66f, HullLook.Matte)); Picture(on.E, b, 1.70f, 0.46f, 0.36f, FitPaper, RoomTeal);
        bool steps = Whole(w) && Whole(d);
        if (steps)
        {
            foreach (var (f, x) in new[] { (on.N, HubBedX - HubBedApart), (on.N, HubBedX + HubBedApart), (on.S, -HubBedX) })
                foreach (float y in new[] { BunkLowM, BunkHighM })
                {
                    f.Box(0.60f, 0.02f, 0.10f, x, y + 0.55f, 0.06f, FitTop); f.Box(0.14f, 0.035f, 0.035f, x, y + 0.50f, 0.05f, RoomGlow);
                    f.Cyl(0.03f, 0.08f, x + 0.18f, y + 0.60f, 0.06f, y > 1 ? FitOrange : RoomTeal, seg: 8); f.Box(0.12f, 0.15f, 0.006f, x - 0.24f, y + 0.40f, 0.012f, y > 1 ? RoomBlue : FitPaper);
                }
        }
        else foreach (var (f, to) in new[] { (on.N, 1f), (on.S, -1f) })
            foreach (float y in new[] { BunkLowM, BunkHighM })
            {
                f.Box(0.40f, 0.02f, 0.12f, to * (bed + 0.2f), y + 0.55f, 0.07f, FitTop); f.Box(0.15f, 0.035f, 0.04f, to * (bed + 0.6f), y + 0.55f, 0.05f, RoomGlow);
                f.Cyl(0.03f, 0.08f, to * (bed + 0.3f), y + 0.60f, 0.07f, y > 1 ? FitOrange : RoomTeal, seg: 8); f.Box(0.16f, 0.12f, 0.006f, to * (bed - 0.4f), y + 0.46f, 0.012f, y > 1 ? RoomBlue : RoomRed); f.Box(0.12f, 0.15f, 0.006f, to * (bed - 0.16f), y + 0.48f, 0.012f, FitPaper);
            }
        float z = d / 2 - 0.65f;
        if (steps) bed = HubBedX - 0.5f;
        return [(new(-1.7f, 1.75f, -z), 1.2f, Warm * 0.7f), (new(1.7f, 1.2f, -z + 0.2f), 1.1f, Cool * 0.9f), (new(bed + 0.5f, 1.0f, -z), 0.9f, Warm * 0.9f), (new(bed + 0.5f, 2.0f, -z), 0.9f, Warm * 0.8f), (new(bed + 0.5f, 1.0f, z), 0.9f, Warm * 0.9f), (new(bed + 0.5f, 2.0f, z), 0.9f, Warm * 0.8f)];
    }

    /// <summary>The wash station: towels by the showers, the mirror with its lamp over the basin, a frosted window.</summary>
    private static (Vector3, float, Color)[] WashDress(RoomWalls on, float w, float d)
    {
        float a = w / 2 - 0.45f, b = d / 2 - 0.45f;
        Color frost = new(0.62f, 0.70f, 0.72f, SurfLamp);
        foreach (float s in Sides) on.N.Box(0.03f, 1.9f, 0.05f, s * 0.70f, 1.0f, 0.03f, FitGrey);
        on.N.Box(1.0f, 0.03f, 0.04f, 0, 2.36f, 0.04f, FitSteel); 
        foreach (var f in new[] { on.E, on.W })
        {
            float to = f.Equals(on.E) ? 1 : -1;
            f.Box(0.72f, 0.06f, 0.03f, to * (b - 0.10f), 1.62f, 0.02f, FitTop);
            Towel(f, to * (b - 0.32f), 1.60f, to > 0 ? RoomTeal : RoomCloth); Towel(f, to * (b - 0.02f), 1.60f, to > 0 ? FitMug : RoomBlue);
            f.Box(0.52f, 0.26f, 0.03f, to * (b - 0.12f), 2.06f, 0.02f, FitDark); f.Box(0.46f, 0.20f, 0.02f, to * (b - 0.12f), 2.06f, 0.035f, frost);
        }
        Picture(on.E, -b + 0.02f, 1.70f, 0.30f, 0.22f, FitPaper, RoomTeal);                                         // how long a shower may take
        on.S.Box(0.60f, 0.70f, 0.03f, a, 1.48f, 0.02f, FitDark); on.S.Box(0.54f, 0.64f, 0.012f, a, 1.48f, 0.04f, new Color(0.62f, 0.70f, 0.74f, HullLook.Glass));
        on.S.Box(0.50f, 0.04f, 0.05f, a, 1.88f, 0.05f, RoomGlow);
        Extinguisher(on.S, -a - 0.1f, 1.45f);
        Color white = new(0.95f, 0.90f, 0.82f);
        return [(new(-a, 2.0f, -d / 2 + 0.55f), 1.2f, white * 0.8f), (new(a, 2.0f, -d / 2 + 0.55f), 1.2f, white * 0.8f), (new(-a, 1.8f, d / 2 - 0.45f), 1.0f, white * 0.9f)];
    }

    /// <summary>The gym: wall bars and a clock on the end wall, a mirror behind the machines, towels by the way in.</summary>
    private static (Vector3, float, Color)[] GymDress(RoomWalls on, float w, float d)
    {
        float b = d / 2 - 0.72f;
        foreach (float s in Sides) on.E.Box(0.06f, 2.05f, 0.10f, b + s * 0.46f, 1.04f, 0.07f, FitTop);
        for (int i = 0; i < 10; i++) on.E.Cyl(0.020f, 0.90f, b, 0.22f + i * 0.20f, 0.11f, FitTop.Lightened(0.12f), seg: 8, roll: 90);
        Window(on.E, -b, 1.62f);
        on.E.Box(0.44f, 0.18f, 0.05f, 0, 2.36f, 0.04f, FitDark); on.E.Box(0.38f, 0.12f, 0.01f, 0, 2.36f, 0.07f, FitScreen);
        Towel(on.W, b - 0.22f, 1.55f, RoomTeal); Towel(on.W, b + 0.06f, 1.55f, RoomCloth); Towel(on.W, b + 0.34f, 1.55f, FitMug);
        Picture(on.W, -b, 1.70f, 0.60f, 0.42f, new Color(0.66f, 0.34f, 0.18f, HullLook.Matte), new Color(0.32f, 0.14f, 0.08f, HullLook.Matte), round: false);
        foreach (var f in new[] { on.N, on.S })
            foreach (float s in Sides)
            {
                f.Box(1.02f, 0.92f, 0.025f, s * (w / 2 - 0.86f), 0.74f, 0.014f, FitDark);
                f.Box(0.96f, 0.86f, 0.010f, s * (w / 2 - 0.86f), 0.74f, 0.030f, new Color(0.46f, 0.53f, 0.57f, HullLook.Glass));
            }
        return [(new(w / 2 - 0.5f, 2.1f, b), 1.4f, Warm * 0.7f), (new(-w / 2 + 0.5f, 2.1f, -b), 1.4f, Warm * 0.6f), (new(w / 2 - 0.4f, 2.36f, 0), 0.9f, Cool * 0.6f)];
    }

    /// <summary>The workshop: plans over the lathe, the hood over the crucible, hoses and pipes, the big hand of the shift.</summary>
    private static (Vector3, float, Color)[] WorkshopDress(RoomWalls on, float w, float d, float h)
    {
        float y0 = Mathf.Min(h - 0.62f, 1.72f);
        on.N.Box(0.92f, 0.44f, 0.014f, -w / 2 + 0.92f, y0, 0.012f, new Color(0.10f, 0.22f, 0.34f, HullLook.Matte));      // plans
        for (int i = 0; i < 4; i++) on.N.Box(0.70f - i * 0.12f, 0.012f, 0.004f, -w / 2 + 0.90f, y0 + 0.14f - i * 0.09f, 0.022f, FitPaper);
        on.N.Box(0.012f, 0.32f, 0.004f, -w / 2 + 1.16f, y0, 0.023f, FitPaper);
        for (int i = 0; i < 3; i++) on.N.Cyl(0.030f - i * 0.006f, 0.86f, -w / 2 + 1.58f + i * 0.075f, h - 0.86f, 0.06f, i == 1 ? FitOrange : FitSteel, seg: 8);
        Shelf(on.N, w / 2 - 0.92f, 1.98f, 1.24f, 5);
        on.E.Box(0.46f, 0.62f, 0.16f, d / 2 - 0.56f, 1.62f, 0.09f, FitShell); on.E.Box(0.40f, 0.56f, 0.012f, d / 2 - 0.56f, 1.62f, 0.176f, FitGrey); on.E.Box(0.15f, 0.15f, 0.006f, d / 2 - 0.56f, 1.70f, 0.185f, FitRed);
        on.E.Cyl(0.17f, 0.07f, -d / 2 + 0.52f, 1.52f, 0.07f, FitDark, seg: 18, pitch: 90); on.E.Cyl(0.15f, 0.09f, -d / 2 + 0.52f, 1.52f, 0.07f, FitOrange, seg: 18, pitch: 90); on.E.Cyl(0.05f, 0.11f, -d / 2 + 0.52f, 1.52f, 0.07f, FitDark, seg: 12, pitch: 90);
        Extinguisher(on.W, -d / 2 + 0.24f, 1.78f);
        Window(on.W, d / 2 - 0.62f, 1.62f);
        Picture(on.S, w / 2 - 0.80f, 1.60f, 0.46f, 0.34f, FitPaper, RoomRed, round: false); Shelf(on.S, -w / 2 + 0.80f, 1.60f, 0.80f, 1);
        return [(new(0.02f, 0.80f, -d / 2 + 0.55f), 1.0f, new Color(1.0f, 0.42f, 0.12f) * 1.2f), (new(w / 2 - 1.02f, 1.5f, -d / 2 + 0.60f), 1.4f, new Color(1f, 0.92f, 0.78f) * 1.2f), (new(-w / 2 + 0.95f, 1.5f, -d / 2 + 0.60f), 1.3f, new Color(1f, 0.92f, 0.78f) * 1.0f)];
    }

    /// <summary>The lab: jars of ground on their shelf, the board with last week's sums, the map of where the samples came from.</summary>
    private static (Vector3, float, Color)[] LabDress(RoomWalls on, float w, float d, float h)
    {
        foreach (float s in Sides)
        {
            Window(on.N, s * (w / 2 - 0.62f), 1.70f);
            on.N.Box(0.74f, 0.025f, 0.18f, s * 1.18f, 1.50f, 0.10f, FitTop);
            for (int i = 0; i < 6; i++)
            {
                on.N.Cyl(0.042f, 0.13f, s * 1.18f - 0.29f + i * 0.115f, 1.58f, 0.10f, new Color(0.55f, 0.62f, 0.62f, HullLook.Glass), seg: 10);
                on.N.Cyl(0.036f, 0.07f, s * 1.18f - 0.29f + i * 0.115f, 1.555f, 0.10f, i % 3 == 0 ? new Color(0.60f, 0.26f, 0.12f, 0) : i % 3 == 1 ? new Color(0.34f, 0.20f, 0.14f, 0) : new Color(0.72f, 0.52f, 0.34f, 0), seg: 10);
                on.N.Cyl(0.044f, 0.018f, s * 1.18f - 0.29f + i * 0.115f, 1.652f, 0.10f, FitDark, seg: 10);
            }
        }
        float b = d / 2 - 0.52f;
        on.E.Box(0.70f, 0.52f, 0.02f, -b - 0.05f, 1.55f, 0.012f, FitGrey); on.E.Box(0.65f, 0.47f, 0.01f, -b - 0.05f, 1.55f, 0.024f, new Color(0.88f, 0.89f, 0.88f, 0));
        for (int i = 0; i < 5; i++) on.E.Box(0.18f + i * 3 % 4 * 0.09f, 0.012f, 0.004f, -b - 0.12f + i % 2 * 0.05f, 1.72f - i * 0.075f, 0.031f, i == 3 ? RoomRed : RoomBlue);
        on.E.Box(0.40f, 0.30f, 0.012f, b, 1.92f, 0.012f, new Color(0.62f, 0.36f, 0.22f, 0)); for (int i = 0; i < 5; i++) on.E.Cyl(0.014f, 0.01f, b - 0.14f + i * 0.07f, 1.86f + i * 5 % 4 * 0.035f, 0.022f, i % 2 == 0 ? FitRed : FitPaper, seg: 8, pitch: 90);
        Window(on.W, d / 2 - 0.60f, 1.60f);
        Shelf(on.S, w / 2 - 1.05f, 1.55f, 0.9f, 4); Picture(on.S, -w / 2 + 1.0f, 1.60f, 0.52f, 0.38f, new Color(0.10f, 0.13f, 0.22f, 0), new Color(0.74f, 0.34f, 0.18f, 0));
        Extinguisher(on.S, -0.86f, 1.45f);
        Color white = new(0.92f, 0.94f, 1.0f);
        return [(new(-w / 4, 1.30f, -d / 2 + 0.55f), 1.0f, Cool * 0.8f), (new(w / 4, 1.30f, -d / 2 + 0.55f), 1.0f, Cool * 0.8f), (new(-w / 2 + 0.45f, 1.30f, d / 2 - 0.50f), 0.8f, white * 1.0f)];
    }

    /// <summary>A house of plants: a pipe with its valves along the back, a board by the door with what was sown when; the light over the beds is the lamps'.</summary>
    private static (Vector3, float, Color)[] GreenDress(RoomWalls on, float w, float d, bool ends)
    {
        foreach (var f in new[] { on.N, on.S })
        {
            f.Cyl(0.035f, w * 0.80f, 0, 0.98f, 0.06f, new Color(0.22f, 0.42f, 0.56f, 0), seg: 8, roll: 90); f.Cyl(0.022f, w * 0.80f, 0, 0.88f, 0.05f, FitLeafPale, seg: 8, roll: 90);
        }
        if (!ends) return [];
        float b = d / 2 - 1.15f;
        Picture(on.E, b, 1.55f, 0.46f, 0.36f, FitPaper, FitLeaf, round: false);
        on.E.Box(0.30f, 0.42f, 0.12f, -0.90f, 1.45f, 0.07f, FitShell); on.E.Box(0.20f, 0.12f, 0.01f, -0.90f, 1.54f, 0.136f, FitScreen);
        on.W.Box(0.30f, 0.42f, 0.12f, 0.90f, 1.45f, 0.07f, FitShell); on.W.Box(0.20f, 0.12f, 0.01f, 0.90f, 1.54f, 0.136f, FitScreen);
        foreach (float s in Sides) on.W.Box(0.03f, 0.62f, 0.05f, -0.95f + s * 0.10f, 1.40f, 0.04f, s > 0 ? FitTop : FitOrange);   // a rake and a hoe on their hooks
        return [];
    }
}
