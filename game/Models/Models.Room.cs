namespace MarsColony.View.Models;

/// <summary>What a cut room is like from outside: a box with a brow, a round-backed module, a drum.</summary>
public enum CutShape { Box, Barrel, Drum }

/// <summary>
/// A room that is cut open with its roof off (data/inside.json, parts.gdshader ROOM): one mesh with everything in it, its walls and roof too. Each
/// vertex says what it belongs to (CUSTOM0: a place or a direction, and in w its role), and the shader decides from where the camera looks which of it
/// is there. Its light is its own: three lamps, and how much of each reaches every spot, worked out once from the furniture itself.
/// </summary>
public sealed class CutRoom
{
    /// <summary>Half the hull's length and depth, how much its corners are cut, where its walls end and where its roof is (m).</summary>
    public required Vector2 Half; public required float Chamfer, KneeY, TopY;
    /// <summary>How much of each lamp reaches a spot (r g b) and how open it lies (a), and the box of the room it covers.</summary>
    public required ImageTexture3D Light; public required Vector3 LightFrom, LightSize;
    public required (Vector3 A, Vector3 B)[] Lamps;
    /// <summary>Small lights that throw no shadow: where, how far they reach, their colour.</summary>
    public required (Vector3 At, float Reach, Color Colour)[] Spots;
    /// <summary>Its shape (parts.gdshader, room_shape): how far its roof leans or curves in, which way a barrel lies, where its middle is along x.</summary>
    public CutShape Shape; public float LieM = 0.5f, MidX; public bool AlongZ;
    /// <summary>What a cut shows and the stripe round the walls (linear colours).</summary>
    public Vector3 Section = new(0.034f, 0.031f, 0.029f), Stripe = new(0.055f, 0.20f, 0.21f);
    /// <summary>Where its deck is walked bare, and where the dust comes in and how much (parts.gdshader, room_lane, room_dusty).</summary>
    public Vector4 Lane = new(0.18f, 5.0f, 2.2f, 1); public Vector2 Dusty = new(-5.1f, 1);
    /// <summary>Sides whose hatch is a hole in the inner skin (1 north, 2 east, 4 south, 8 west); how high its west wall stays when it is cut (0: as the others).</summary>
    public int Ways = 15; public float WestTop;
    /// <summary>Its door spots lie on steps this long (m), 0: one in the middle of each side.</summary>
    public float Step;
    /// <summary>A round vessel lying on its side (w 1): from x on it is narrower by y, its axis at z.</summary>
    public Vector4 Neck = new(1e3f, 1, 0, 0);
    /// <summary>How much higher than the first base's its deck lies (m).</summary>
    public float FloorUp;
    /// <summary>A low room may lose less of its back wall behind what is left of its roof than the first base does.</summary>
    public float RoofShare = 1;
    /// <summary>Its entry in data/inside.json; the first base's is the file's own.</summary>
    public View.Inside.RoomLook? Look;
}

public static partial class Models
{
    // what a part of a cut room is (parts.gdshader, ROOM, has the same numbers)
    private const float RoleHull = 0, RoleGear = 1, RoleLiner = 2, RoleThings = 3, RoleHung = 4, RoleWhole = 5, RoleLeaf = 6, RoleFrame = 7, RoleYard = 8;
    // surfaces only such a room has (a vertex colour's alpha)
    private const float SurfDeck = 0.30f, SurfLamp = 0.36f, SurfPaint = 0.40f, SurfPane = 0.44f, SurfView = 0.56f;

    /// <summary>The parts of a cut room by role.</summary>
    private sealed class RoomParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();
        public readonly List<Vector4> Tags = new();
        readonly Dictionary<Vector4, List<(Mesh, Transform3D, Color)>> _by = new();

        public List<(Mesh, Transform3D, Color)> Of(float role, Vector3 where = default)
        {
            var key = new Vector4(where.X, where.Y, where.Z, role);
            if (!_by.TryGetValue(key, out var list)) _by[key] = list = new();
            return list;
        }

        /// <summary>The lists of these roles as they are now, to sort anew.</summary>
        public List<(Vector4 Key, List<(Mesh, Transform3D, Color)> List)> Pieces(params float[] roles) => _by.Where(l => roles.Contains(l.Key.W)).Select(l => (l.Key, l.Value)).ToList();

        /// <summary>What lies in the lamps' way.</summary>
        public IEnumerable<(Mesh, Transform3D, Color)> Solid() => _by.Where(l => l.Key.W is RoleThings or RoleHung or RoleWhole).SelectMany(l => l.Value).Where(p => p.Item3.A is not (SurfDeck or SurfLamp));

        public ArrayMesh Build()
        {
            foreach (var (tag, list) in _by) foreach (var part in list) { Parts.Add(part); Tags.Add(tag); }
            return MeshMerge.Build(Parts, tags: Tags);
        }
    }

    private static readonly Color RoomWall = new(0.80f, 0.785f, 0.75f, SurfPaint), RoomDeck = new(0.50f, 0.53f, 0.56f, SurfDeck), RoomFrame = new(0.20f, 0.195f, 0.19f, HullLook.Matte),
        RoomGlow = new(1.0f, 0.90f, 0.72f, SurfLamp), RoomView = new(0.75f, 0.45f, 0.30f, SurfView), RoomCloth = new(0.66f, 0.38f, 0.20f, HullLook.Matte), RoomTeal = new(0.16f, 0.42f, 0.44f, HullLook.Matte),
        RoomBlue = new(0.20f, 0.30f, 0.42f, HullLook.Matte), RoomSteel = new(0.52f, 0.53f, 0.54f, HullLook.Matte), RoomRed = new(0.58f, 0.13f, 0.09f, HullLook.Matte);

    /// <summary>
    /// The first base, lived in: sleeping cabins and the galley along the north wall with the life support between them, the command desk at the east
    /// end, the table in the west half, a couch and the workbench on the south side. Low things stand to the south, where the view comes from as a rule.
    /// </summary>
    private static (ArrayMesh Mesh, CutRoom Room) FirstBase(KitParts p, float w, float d, float h)
    {
        const float into = 0.18f, cut = 0.5f;                                      // the hull's thickness; its corners, as CommandHull has them
        float hw = w / 2 + 0.02f, hd = d / 2 + 0.02f, top = Mathf.Max(h, 3.4f), knee = top - 0.62f, ceiling = top - 0.26f;
        float iw = hw - into, id = hd - into, y = KitFloorM;
        var r = new RoomParts();

        // ---- the hull as it is with the roof on, and what stands on it
        HullOf(p, r);

        // ---- its inner skin, the posts where two walls meet, the roof's frame
        var liner = r.Of(RoleLiner);
        BoxLining(liner, hw, hd, cut, into, knee, knee - 0.10f, 0.44f, 0.7f, ceiling);
        float fw = hw - 0.60f, fd = hd - 0.60f, fc = 0.32f, fy = top - 0.14f;
        foreach (float a in Sides)
        {
            Bar(r.Of(RoleFrame, new Vector3(0, 0, a)), 2 * (fw - fc) + 0.04f, 0.10f, 0.07f, 0, fy, a * fd, RoomFrame);
            Bar(r.Of(RoleFrame, new Vector3(a, 0, 0)), 0.07f, 0.10f, 2 * (fd - fc) + 0.04f, a * fw, fy, 0, RoomFrame);
            foreach (float b in Sides) Bar(r.Of(RoleFrame, new Vector3(a, 0, b) * 0.7071f), fc * 1.5f, 0.10f, 0.07f, a * (fw - fc / 2), fy, b * (fd - fc / 2), RoomFrame, a * b > 0 ? 45 : -45);
        }
        // on the steps its furniture stands between the door spots: 1.8 m of wall in the middle of each two
        bool steps = Whole(w) && Whole(d);
        float tableX = steps ? -2.95f : -2.75f, tableZ = steps ? 0.60f : 0.72f, loungeX = steps ? 3.0f : 2.95f, loungeZ = steps ? 1.0f : 0.55f;
        const float tableLamp = 0.50f, loungeLamp = 0.35f;
        foreach (var (x, z) in new[] { (tableX, tableLamp), (loungeX, loungeLamp) }) Bar(r.Of(RoleFrame, new Vector3(0, z, 0)), 0.05f, 0.08f, 2 * fd, x, fy, 0, RoomFrame);   // the arms the lamps hang on

        // ---- the four hatches: a frame in the wall, and a shut leaf where nothing is docked (north, east, south, west)
        Hatches(p, r, iw, id, into, steps: steps);
        LowWall(r, hw, hd, cut, into, steps: steps);
        WallFoot(r, hw, hd, cut);

        // ---- the deck
        var things = r.Of(RoleThings);
        things.Add((new BoxMesh { Size = new Vector3(2 * iw - 0.02f, 0.03f, 2 * id - 0.02f) }, new Transform3D(Basis.Identity, new Vector3(0, y - 0.015f, 0)), RoomDeck));
        var f = new Fit(things, new Vector3(0, y, 0), 0);
        float matX = -hw + 0.80f, matZ = steps ? 1.5f : 0;
        f.Box(0.95f, 0.014f, 1.0f, matX, 0.007f, matZ, FitMat);                        // the mat inside the airlock, its ribs
        for (int i = 0; i < 7; i++) f.Box(0.90f, 0.008f, 0.03f, matX, 0.018f, matZ - 0.42f + i * 0.14f, FitDark);
        f.Box(0.62f, 0.008f, 0.62f, 0.95f, 0.004f, 0.0f, RoomSteel, yaw: 0);             // a hatch in the deck
        foreach (float s in Sides) f.Box(0.12f, 0.012f, 0.03f, 0.95f + s * 0.2f, 0.010f, 0, FitDark);
        // cables taped along the deck: from the racks to the desk, and across to the bench
        void Cable(Color c, float thick, params Vector2[] way)
        {
            for (int i = 0; i + 1 < way.Length; i++)
            {
                var step = way[i + 1] - way[i]; var mid = (way[i] + way[i + 1]) / 2;
                f.Box(step.Length() + 0.03f, thick, 0.03f, mid.X, thick / 2, mid.Y, c, yaw: -Mathf.RadToDeg(Mathf.Atan2(step.Y, step.X)));
            }
        }
        if (steps) { Cable(FitDark, 0.022f, new(0.55f, -2.1f), new(0.95f, -1.62f), new(0.95f, -0.62f), new(4.85f, -0.62f)); Cable(FitOrange, 0.030f, new(0.40f, -2.1f), new(0.84f, -1.55f), new(0.84f, 1.7f), new(0.62f, 2.2f)); }
        else
        {
        Cable(FitDark, 0.022f, new(-0.75f, -1.62f), new(-0.62f, -1.16f), new(0.72f, -1.12f), new(4.15f, -1.12f), new(4.72f, -0.72f), new(4.80f, 0.66f));
        Cable(FitOrange, 0.030f, new(-0.70f, -1.62f), new(-0.55f, -1.10f), new(0.66f, -1.05f), new(0.74f, 1.05f), new(0.95f, 1.72f));
        }
        foreach (float x in steps ? new[] { 1.7f, 3.3f } : new[] { 0.1f, 1.7f, 3.3f }) f.Box(0.07f, 0.036f, 0.16f, x, 0.018f, steps ? -0.62f : -1.10f, new Color(0.72f, 0.56f, 0.14f, HullLook.Matte));

        float back = -id + 0.02f;
        // ---- the north wall, west to east: suits, galley, life support, the hatch, a locker, two cabins
        if (steps) SuitCorner(new Fit(things, new Vector3(-iw + 0.02f, y, 0.42f), 90), things, new Vector3(-iw + 0.02f, y, 0.42f), 90);
        else SuitCorner(new Fit(things, new Vector3(-4.42f, y, back), 0), things, new Vector3(-4.42f, y, back));
        float galleyX = steps ? -3.0f : -3.24f, rackX = steps ? 1.56f : 0; const float galleyLen = 1.42f;
        GalleyRun(new Fit(things, new Vector3(galleyX, y, back), 0), galleyLen);
        var north = r.Of(RoleHung, new Vector3(0, 0, -1));
        var hn = new Fit(north, new Vector3(0, y, back), 0);
        hn.Box(galleyLen, 0.46f, 0.02f, galleyX, 1.16f, 0.012f, new Color(0.62f, 0.66f, 0.66f, HullLook.Matte));      // the splash plate
        foreach (float high in new[] { 1.52f, 1.90f })
        {
            hn.Box(galleyLen, 0.028f, 0.28f, galleyX, high, 0.15f, FitTop);
            hn.Box(galleyLen, 0.05f, 0.016f, galleyX, high + 0.03f, 0.292f, RoomSteel);
            foreach (float s in Sides) hn.Box(0.03f, 0.42f, 0.27f, galleyX + s * (galleyLen / 2 - 0.02f), high + 0.05f, 0.15f, FitGrey);
            Color[] tins = [FitMug, FitOrange, RoomTeal, FitPaper, FitFood, RoomBlue];
            for (int i = 0; i < 8; i++)
            {
                float x = galleyX - galleyLen / 2 + 0.13f + i * (galleyLen - 0.22f) / 7.4f; int own = (int)(high * 10) + i * 5;
                if (own % 7 == 3) continue;
                if (own % 3 == 0) hn.Cyl(0.05f, 0.15f, x, high + 0.09f, 0.15f, tins[own % 6], seg: 10);
                else hn.Box(0.13f, 0.12f + own % 4 * 0.03f, 0.17f, x, high + 0.075f + own % 4 * 0.015f, 0.15f, tins[own % 6]);
            }
        }
        hn.Box(galleyLen - 0.2f, 0.022f, 0.05f, galleyX, 1.495f, 0.24f, RoomGlow);         // the strip light under the shelf
        // the water recycler and the air scrubber stand side by side, their fronts to the room, their pipes up the wall
        void Rack(Action draw, Vector3 from, float yaw, Vector3 to)
        {
            var keep = p.Layer; p.Layer = KitParts.Layers.Inside;
            int first = p.Inside.Count;
            draw();
            // between two door spots there is 1.8 m of wall for the two of them: a little slimmer, or they went whenever a room docked beside them
            var move = new Transform3D(Basis.FromScale(new Vector3(steps ? 0.86f : 1, 1, 1)) * new Basis(Vector3.Up, Mathf.DegToRad(yaw)), to) * new Transform3D(Basis.Identity, -from);
            for (int i = first; i < p.Inside.Count; i++) things.Add((p.Inside[i].Item1, move * p.Inside[i].Item2, p.Inside[i].Item3 == p.Accent ? p.Accent with { A = HullLook.Matte } : p.Inside[i].Item3));
            p.Inside.RemoveRange(first, p.Inside.Count - first);
            p.Layer = keep;
        }
        var (first1, _) = RecyclerRacks(w, d);
        Rack(() => RecyclerRackLook(p, first1, true), first1, -90, new Vector3(steps ? -0.44f : -1.98f, y, back + 0.32f));
        Rack(() => CdraRackLook(p, w, d), CdraRack(w, d), 180, new Vector3(steps ? 0.44f : -1.13f, y, back + 0.33f));
        BrineStill(steps ? new Fit(things, new Vector3(0, y, id - 0.02f), 180) : new Fit(things, new Vector3(-iw + 0.02f, y, 1.26f), 90));   // the second recycler is a low one, so it hides nobody
        for (int i = 0; i < 4; i++) hn.Cyl(0.026f + i % 2 * 0.012f, 0.62f, -2.28f + rackX + i * 0.17f, 2.20f, 0.09f, i == 1 ? FitOrange : i == 2 ? new Color(0.32f, 0.50f, 0.66f, HullLook.Matte) : FitSteel, seg: 8);
        hn.Cyl(0.075f, 0.62f, -1.35f + rackX, 2.20f, 0.13f, FitSteel, seg: 12);
        hn.Box(0.30f, 0.34f, 0.05f, -0.86f + rackX, 2.20f, 0.03f, FitPaper);                      // the maintenance sheet taped over it
        for (int i = 0; i < 5; i++) hn.Box(0.20f, 0.014f, 0.004f, -0.88f + rackX, 2.30f - i * 0.045f, 0.057f, FitGrey);
        // over the hatch its number plate, beside it what one grabs in a hurry
        hn.Box(0.50f, 0.16f, 0.03f, 0, 2.36f, 0.02f, RoomTeal);
        hn.Box(0.34f, 0.03f, 0.008f, 0, 2.36f, 0.038f, FitPaper);
        if (steps) Lockers(new Fit(things, new Vector3(-iw + 0.02f, y, -0.52f), 90), 0.55f, 1.62f, RoomTeal);
        else
        {
            Lockers(new Fit(things, new Vector3(0.80f, y, back), 0), 0.30f, 1.62f, RoomTeal);
            hn.Cyl(0.062f, 0.34f, 0.80f, 2.02f, 0.10f, FitRed, seg: 12);                        // the extinguisher over the locker
            hn.Cyl(0.026f, 0.08f, 0.80f, 2.23f, 0.10f, FitDark, seg: 8);
        }
        // two cabins, a double bunk in each
        if (steps)   // side by side with their heads to the wall, open to the room on either hand: two doors' worth of wall is theirs
            foreach (float s in Sides)
            {
                float x = 3 + s * 0.49f;
                p.Places.Add((IndoorSpot.Bunk, new Vector3(x, y + BunkLowM, back + 1.04f), 180f));
                p.Places.Add((IndoorSpot.Bunk, new Vector3(x, y + BunkHighM, back + 1.04f), 180f));
                Berth(r, new Vector3(x, y, back + 1.04f), s, s < 0 ? RoomCloth : RoomTeal);
            }
        else foreach (float x in new[] { 2.00f, 4.02f })
        {
            p.Places.Add((IndoorSpot.Bunk, new Vector3(x, y + BunkLowM, back + 0.50f), 90f));
            p.Places.Add((IndoorSpot.Bunk, new Vector3(x, y + BunkHighM, back + 0.50f), 90f));
            Cabin(r, new Vector3(x, y, back + 0.50f), x < 3 ? RoomCloth : RoomTeal);
        }

        // ---- the east end: the command desk south of the hatch, the plain through the window north of it
        float deskZ = steps ? 0 : 1.27f;
        CommandDesk(new Fit(things, new Vector3(iw - 0.02f, y, deskZ), -90), 1.28f);
        var chair = new Vector3(iw - 1.02f, y, deskZ);
        Chair(things, chair, 90f);
        p.Places.Add((IndoorSpot.Desk, chair, 90f));
        var he = new Fit(r.Of(RoleHung, new Vector3(1, 0, 0)), new Vector3(iw - 0.01f, y, 0), -90);
        he.Box(1.16f, 0.62f, 0.05f, deskZ, 1.86f, 0.03f, FitDark);                             // the big screen: the base's plan
        he.Box(1.08f, 0.54f, 0.01f, deskZ, 1.86f, 0.06f, FitScreen);
        Window(he, steps ? -2.05f : -1.01f, 1.82f - y);
        if (!steps) {
        he.Box(0.26f, 0.36f, 0.012f, -1.62f, 1.62f, 0.01f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte));   // a print of the red planet from up high
        he.Cyl(0.09f, 0.012f, -1.62f, 1.66f, 0.018f, new Color(0.86f, 0.56f, 0.34f, HullLook.Matte), seg: 20, pitch: 90);
        he.Box(0.16f, 0.02f, 0.006f, -1.62f, 1.50f, 0.018f, FitPaper); }

        // ---- the table, and the lamp over it
        RoundTable(things, new Vector3(tableX, y, tableZ), 0.55f);
        foreach (float deg in new[] { 45f, 135f, 225f, 315f })
            p.Seated(things, new Vector3(tableX, y, tableZ) + Radial(deg) * 0.97f, deg + 180f);
        // ---- the lounge: a couch with its back to the south wall, a rug, a low table
        var c1 = new Fit(things, new Vector3(loungeX, y, id - 0.03f), 180);
        Couch(c1, 1.75f);
        foreach (float s in Sides) p.Places.Add((IndoorSpot.Chair, new Vector3(loungeX + s * 0.42f, y, id - 0.46f), 180f));
        f.Box(2.3f, 0.012f, 1.45f, loungeX, 0.006f, loungeZ + 0.12f, new Color(0.33f, 0.18f, 0.13f, HullLook.Matte));
        f.Box(2.14f, 0.015f, 1.29f, loungeX, 0.0075f, loungeZ + 0.12f, new Color(0.46f, 0.30f, 0.20f, HullLook.Matte));
        for (int i = 0; i < 5; i++) f.Box(0.09f, 0.017f, 1.29f, loungeX - 0.86f + i * 0.43f, 0.0085f, loungeZ + 0.12f, i % 2 == 0 ? RoomTeal : new Color(0.62f, 0.50f, 0.36f, HullLook.Matte));
        var low = f.On(loungeX - 0.1f, 0, loungeZ + 0.25f);
        low.Box(0.92f, 0.035f, 0.48f, 0, 0.38f, 0, FitTop); low.Box(0.86f, 0.025f, 0.42f, 0, 0.20f, 0, FitGrey);
        foreach (float sx in Sides) foreach (float sz in Sides) low.Box(0.04f, 0.36f, 0.04f, sx * 0.42f, 0.19f, sz * 0.20f, FitDark);
        Mug(low, 0.30f, 0.40f, 0.08f, FitMug); Mug(low, -0.02f, 0.40f, -0.13f, FitOrange);
        low.Box(0.21f, 0.006f, 0.29f, -0.26f, 0.402f, 0.02f, FitPaper, yaw: 18); low.Box(0.21f, 0.006f, 0.29f, -0.18f, 0.407f, 0.05f, FitPaper, yaw: -9);
        low.Box(0.16f, 0.03f, 0.22f, 0.08f, 0.415f, 0.10f, RoomBlue, yaw: 30);

        // ---- the south side: crates, a plant, the workbench; on the wall over it the tool board
        var fs = new Fit(things, new Vector3(0, y, id - 0.03f), 180);
        float benchX = steps ? 3.0f : -1.32f;   // along the south wall x runs west
        if (!steps) { Crates(fs.On(4.45f, 0, 0)); Planter(fs.On(0.98f, 0, 0.30f), 0.55f, 0.75f); Planter(fs.On(-4.18f, 0, 0.26f), 0.42f, 0.55f); }
        else
        {
            // at the door spots stands what makes way for a room: crates and plants in the corners, a bench with boots by the way in; in the middle a green divider
            Crates(fs.On(-4.75f, 0, 0)); Planter(new Fit(things, new Vector3(iw - 0.36f, y, back + 0.36f), 0), 0.55f, 0.75f); Planter(fs.On(5.45f, 0, 0.32f), 0.42f, 0.55f);
            foreach (float px in new[] { -0.36f, 0.16f }) Planter(new Fit(things, new Vector3(px, y, 1.15f), 0), 0.46f, 0.55f);
            var boots = new Fit(things, new Vector3(-iw + 0.03f, y, -1.62f), 90);
            Bench(boots.On(0, 0, 0.17f), 1.05f);
            for (int i = 0; i < 3; i++) Boots(boots.On(-0.34f + i * 0.33f, 0, 0.15f + i % 2 * 0.05f, i * 9 - 8));
        }
        Workbench(fs.On(benchX, 0, 0), 1.20f);
        p.Places.Add((IndoorSpot.Bench, new Vector3(-benchX, y, id - 0.03f - 0.95f), 0f));
        var hs = new Fit(r.Of(RoleHung, new Vector3(0, 0, 1)), new Vector3(0, y, id - 0.01f), 180);
        ToolBoard(hs, benchX, 1.62f, 1.10f);
        {
        hs.Box(1.30f, 0.026f, 0.24f, -2.95f, 1.55f, 0.13f, FitTop);                            // the bookshelf over the couch
        for (int i = 0; i < 11; i++) hs.Box(0.045f, 0.17f + i * 7 % 4 * 0.015f, 0.15f, -3.42f + i * 0.062f, 1.655f + i * 7 % 4 * 0.007f, 0.13f, i % 4 == 0 ? RoomRed : i % 4 == 1 ? FitPaper : i % 4 == 2 ? RoomBlue : RoomTeal);
        hs.Cyl(0.07f, 0.02f, -2.48f, 1.58f, 0.13f, FitGrey, seg: 12); hs.Cyl(0.05f, 0.10f, -2.48f, 1.64f, 0.13f, RoomCloth, 0.065f, 12);
        float posterX = steps ? 1.5f : 2.75f;
        hs.Box(0.62f, 0.44f, 0.014f, posterX, 1.62f, 0.012f, new Color(0.10f, 0.13f, 0.22f, HullLook.Matte));   // a poster of the way here
        hs.Cyl(0.075f, 0.012f, posterX + 0.17f, 1.66f, 0.022f, new Color(0.24f, 0.44f, 0.66f, HullLook.Matte), seg: 18, pitch: 90);
        hs.Cyl(0.05f, 0.012f, posterX - 0.20f, 1.56f, 0.022f, new Color(0.74f, 0.34f, 0.18f, HullLook.Matte), seg: 18, pitch: 90);
        if (!steps) WallRun(hs.On(2.75f, 0, 0), 3.6f, kit: false); if (!steps) WallRun(hs.On(-2.75f, 0, 0), 3.6f, kit: false); }
        // ---- the west end: boots and a bench north of the airlock's door, the second recycler south of it
        if (!steps) {
        var fw1 = new Fit(things, new Vector3(-iw + 0.03f, y, -1.22f), 90);
        Bench(fw1.On(0, 0, 0.17f), 1.05f);
        for (int i = 0; i < 3; i++) Boots(fw1.On(-0.34f + i * 0.33f, 0, 0.15f + i % 2 * 0.05f, i * 9 - 8));
        var hw1 = new Fit(r.Of(RoleHung, new Vector3(-1, 0, 0)), new Vector3(-iw + 0.01f, y, 0), 90);
        Window(hw1, 1.01f, 1.82f - y);
        for (int i = 0; i < 4; i++) { hw1.Box(0.03f, 0.05f, 0.07f, 0.66f + i * 0.24f, 1.36f, 0.04f, FitSteel); if (i % 2 == 0) hw1.Box(0.17f, 0.42f, 0.06f, 0.66f + i * 0.24f, 1.14f, 0.05f, i == 0 ? FitOrange : FitBag); }
        }

        // ---- the lamps: one hung low over the table, one over the lounge, a strip along the top of the back wall
        void Pendant(float x, float z, float len, float at)
        {
            var hangs = r.Of(RoleFrame, new Vector3(0, z, 0));
            foreach (float s in Sides) { Bar(hangs, 0.012f, 0.5f, 0.012f, x + s * len * 0.2f, at + 0.27f, z, FitDark); }
            Bar(hangs, 0.02f, fy - at - 0.5f, 0.02f, x, (fy + at + 0.5f) / 2, z, FitDark); Bar(hangs, len * 0.42f, 0.02f, 0.02f, x, at + 0.52f, z, FitDark);
            Bar(hangs, len, 0.05f, 0.17f, x, at + 0.02f, z, RoomFrame);
            Bar(hangs, len - 0.05f, 0.05f, 0.11f, x, at - 0.025f, z, RoomGlow);
        }
        const float lampY = 2.42f;
        Pendant(tableX, tableLamp, 1.15f, lampY); Pendant(loungeX, loungeLamp, 1.25f, lampY);
        hn.Box(8.8f, 0.06f, 0.08f, 0, 2.60f, 0.06f, FitGrey); hn.Box(8.6f, 0.03f, 0.05f, 0, 2.56f, 0.07f, RoomGlow);

        (Vector3, Vector3)[] lamps =
        [
            (new(tableX - 0.55f, lampY - 0.05f, 0.50f), new(tableX + 0.55f, lampY - 0.05f, 0.50f)),
            (new(loungeX - 0.6f, lampY - 0.05f, 0.35f), new(loungeX + 0.6f, lampY - 0.05f, 0.35f)),
            (new(-4.3f, 2.50f, back + 0.30f), new(4.3f, 2.50f, back + 0.30f)),
        ];
        Color warm = new(1.0f, 0.66f, 0.36f), blue = new(0.25f, 0.62f, 0.75f);
        (Vector3, float, Color)[] spots =
        [
            (new(galleyX, 1.44f, back + 0.42f), 1.1f, warm * 1.5f),
            (new(steps ? 2.5f : 2.75f, y + BunkLowM + 0.42f, back + 0.50f), 0.95f, warm * 1.0f), (new(steps ? 2.5f : 2.75f, y + BunkHighM + 0.42f, back + 0.50f), 0.9f, warm * 0.8f),
            (new(steps ? 3.5f : 4.72f, y + BunkLowM + 0.42f, back + 0.50f), 0.95f, warm * 1.0f), (new(steps ? 3.5f : 4.72f, y + BunkHighM + 0.42f, back + 0.50f), 0.9f, warm * 0.8f),
            (new(iw - 0.55f, 1.45f, deskZ), 1.35f, blue * 1.1f),
        ];
        if (steps) GiveWay(r, hw, hd, y);
        var from3 = new Vector3(-iw, y, -id); var size = new Vector3(2 * iw, ceiling - y, 2 * id);
        var light = BakeLight(r.Solid(), from3, size, lamps);
        p.Floor = (new Vector3(0.6f, 0, -0.35f), 0.5f);
        return (r.Build(), new CutRoom { Half = new Vector2(hw, hd), Chamfer = cut, KneeY = knee, TopY = top, Light = light, LightFrom = from3, LightSize = size, Lamps = lamps, Spots = spots, Step = steps ? StepM : 0, Dusty = new(-hw + 0.4f, 1), Lane = new(steps ? 0 : 0.18f, 5.0f, 2.2f, steps ? 0 : 1) });
    }

    // ---- what every cut room is made of ---------------------------------------------------------------------------------------------------------

    static void Bar(List<(Mesh, Transform3D, Color)> to, float sx, float sy, float sz, float x, float at, float z, Color c, float yaw = 0) =>
        to.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), new Vector3(x, at, z)), c));

    /// <summary>The hull as it is with the roof on, what stands on it (with the roof cut away a piece is there whole or not at all) and, for a room whose
    /// builder did not say which is which, what stands beside it.</summary>
    private static void HullOf(KitParts p, RoomParts r, IReadOnlySet<(object, int)>? without = null, CutSpec? told = null)
    {
        var gear = new Dictionary<(object, int), Vector3>();
        foreach (var piece in p.Pieces)
        {
            Aabb box = default;
            foreach (var (list, i) in piece) { var b = list[i].Item2 * list[i].Item1.GetAabb(); box = box.Size == Vector3.Zero ? b : box.Merge(b); }
            var c = box.GetCenter();
            var at = new Vector3(c.X, Mathf.Max(box.Size.X, box.Size.Z) / 2, c.Z);
            foreach (var (list, i) in piece) gear[(list, i)] = at;
        }
        var yard = new HashSet<(object, int)>();
        if (told != null) Sort(p, told, gear, yard);
        foreach (var (list, alpha) in new[] { (p.Roof, -1f), (p.RoofLit, -1f), (p.Windows, SurfPane), (p.Lamps, SurfLamp) })
            for (int i = 0; i < list.Count; i++)
            {
                if (without != null && without.Contains((list, i))) continue;
                var (mesh, at, c) = list[i];
                bool stands = gear.TryGetValue((list, i), out var foot);
                r.Of(stands ? RoleGear : yard.Contains((list, i)) ? RoleYard : RoleHull, stands ? foot : default).Add((mesh, at, alpha < 0 ? c : c with { A = alpha }));
            }
    }

    /// <summary>The inner skin of a box with its corners cut: straight up to a height, then leaning in to its ceiling.</summary>
    private static void BoxLining(List<(Mesh, Transform3D, Color)> liner, float hw, float hd, float cut, float into, float knee, float up, float lean, float pinch, float ceiling)
    {
        float iw = hw - into, id = hd - into, ic = cut - into * 0.586f;
        liner.Add((Flipped(CutBox((iw, id, ic, 0.02f), (iw, id, ic, up), (iw - lean, id - lean, ic * pinch, ceiling))), Transform3D.Identity, RoomWall));
        foreach (float a in Sides)
        {
            foreach (float b in Sides)
            {
                Bar(liner, 0.10f, knee - 0.04f, into + 0.03f, a * (hw - cut), (knee - 0.04f) / 2, b * (hd - into / 2 - 0.035f), RoomFrame, a * b * 20);
                Bar(liner, into + 0.03f, knee - 0.04f, 0.10f, a * (hw - into / 2 - 0.035f), (knee - 0.04f) / 2, b * (hd - cut), RoomFrame, a * b * -20);
            }
        }
    }

    /// <summary>Is the kind built on steps of 3 m, with a door spot in the middle of each (data docks every_m)? The big homes and the tubes keep one hatch a side.</summary>
    public const float StepM = 3;
    public static bool Stepped(string model, double w, double d)
        => Whole(w) && Whole(d) && model is "command_hub" or "command_hub_2" or "command_hub_3" or "habitat_h1" or "science_lab" or "workshop" or "wash_booth" or "gym_room" or "common_room";
    static bool Whole(double m) => Math.Abs(m / StepM - Math.Round(m / StepM)) < 1e-3;

    /// <summary>The door spots of a side (0 north, 1 east, 2 south, 3 west): how far off its middle, and the bit of the mask that says something is docked there
    /// (parts.gdshader, docked). Off the steps: one in the middle of each.</summary>
    private static IEnumerable<(float Off, int Bit)> DoorSpots(int side, float hw, float hd, bool steps)
    {
        if (!steps) { yield return (0, side); yield break; }
        float len = 2 * (side % 2 == 0 ? hw : hd); int n = Math.Max(1, (int)Mathf.Round(len / StepM));
        for (int k = 0; k < n; k++) yield return ((k + 0.5f - n / 2f) * StepM, side * 4 + k);   // from the west, from the north
    }

    /// <summary>The hatches: a frame in the wall, and a shut leaf where nothing is docked (sides: 1 north, 2 east, 4 south, 8 west).</summary>
    private static void Hatches(KitParts p, RoomParts r, float iw, float id, float into, int sides = 15, float midX = 0, float up = 0, Vector2 curve = default, bool steps = false)
    {
        for (int side = 0; side < 4; side++)
            foreach (var (off, bit) in DoorSpots(side, iw + into, id + into, steps))
        {
            if ((sides >> side & 1) == 0) continue;
            var liner = steps ? r.Of(RoleLeaf, new Vector3(bit, 1, 0)) : r.Of(RoleLiner);   // on the steps a door is there only where something is docked: its frame comes with it
            float yaw = side switch { 0 => 0, 1 => -90, 2 => 180, _ => 90 }, proud = side % 2 == 0 ? curve.Y : curve.X, deep = into + proud;   // a wall that curves in: the frame reaches as far
            var foot = -Radial(yaw) * ((side % 2 == 0 ? id : iw) - proud) + new Vector3(side % 2 == 0 ? off : midX, up, side % 2 == 0 ? 0 : off);
            var jamb = new Fit(liner, foot, yaw);
            p.Doors.Add((bit, foot, yaw));
            foreach (float s in Sides) { jamb.Box(0.10f, 2.10f, deep + 0.05f, s * 0.56f, 1.05f, -deep / 2 + 0.03f, RoomFrame); jamb.Box(0.05f, 0.24f, 0.012f, s * 0.56f, 1.15f, 0.062f, FitOrange); }
            jamb.Box(1.22f, 0.12f, deep + 0.05f, 0, 2.12f, -deep / 2 + 0.03f, RoomFrame);
            jamb.Box(1.02f, 0.03f, deep + 0.04f, 0, 0.055f, -deep / 2 + 0.02f, RoomSteel);
            var leaf = new Fit(r.Of(RoleLeaf, new Vector3(bit, 0, 0)), foot, yaw);
            if (steps) { leaf.Box(1.04f, 2.10f, 0.02f, 0, 1.03f, -0.0105f, RoomWall); continue; }   // plain wall where there is no door
            leaf.Box(1.02f, 2.04f, 0.05f, 0, 1.04f, -0.05f, new Color(0.66f, 0.66f, 0.64f, HullLook.Matte));
            leaf.Box(0.80f, 0.70f, 0.03f, 0, 0.52f, -0.021f, new Color(0.56f, 0.56f, 0.55f, HullLook.Matte));
            foreach (float bar in new[] { 0.13f, 0.94f, 1.96f }) leaf.Box(0.98f, 0.05f, 0.03f, 0, bar, -0.018f, RoomSteel);
            leaf.Cyl(0.19f, 0.05f, 0, 1.45f, -0.02f, RoomFrame, seg: 20, pitch: 90);
            leaf.Cyl(0.145f, 0.06f, 0, 1.45f, -0.018f, RoomView, seg: 20, pitch: 90);
            leaf.Box(0.30f, 0.045f, 0.05f, 0.24f, 1.03f, 0.0f, FitOrange);
            leaf.Box(0.62f, 0.10f, 0.012f, 0, 0.72f, -0.004f, new Color(0.80f, 0.62f, 0.14f, HullLook.Matte));
        }
    }

    // ---- what stands in it ---------------------------------------------------------------------------------------------------------------------

    /// <summary>A cabin round a double bunk (its foot at the middle, its head to the east): panels at its ends, a beam with a curtain drawn back, a shelf with its lamp.</summary>
    private static void Cabin(RoomParts r, Vector3 foot, Color curtain)
    {
        DoubleBunk(r.Of(RoleWhole), foot, 90f);   // whoever sleeps in it must not be left lying in the air
        var f = new Fit(r.Of(RoleThings), foot, 0);
        Color panel = new(0.70f, 0.69f, 0.66f, HullLook.Matte);
        f.Box(0.035f, 2.28f, 0.50f, -1.005f, 1.14f, -0.25f, panel);                     // half as deep at the foot, so the view gets in
        f.Box(0.035f, 2.28f, 0.98f, 1.005f, 1.14f, -0.01f, panel);
        f.Box(2.04f, 0.07f, 0.05f, 0, 2.28f, 0.47f, RoomFrame);
        f.Box(0.05f, 2.25f, 0.05f, -1.0f, 1.125f, 0.47f, RoomFrame);
        f.Box(1.90f, 0.50f, 0.015f, 0, 0.78f, -0.485f, new Color(0.58f, 0.55f, 0.50f, HullLook.Matte));
        f.Box(1.90f, 0.50f, 0.015f, 0, 1.78f, -0.485f, new Color(0.58f, 0.55f, 0.50f, HullLook.Matte));
        for (int i = 0; i < 6; i++) f.Box(0.055f, 2.08f, 0.05f, 0.96f - i * 0.05f, 1.20f, 0.475f + i % 2 * 0.03f, i % 2 == 0 ? curtain : curtain.Darkened(0.18f));
        f = new Fit(r.Of(RoleHung, new Vector3(0, 0, -1)), foot, 0);
        foreach (float y in new[] { BunkLowM, BunkHighM })
        {
            f.Box(0.42f, 0.02f, 0.13f, 0.55f, y + 0.55f, -0.42f, FitTop);
            f.Box(0.10f, 0.13f, 0.02f, 0.44f, y + 0.63f, -0.44f, FitPaper, yaw: 8);
            f.Cyl(0.03f, 0.07f, 0.62f, y + 0.595f, -0.42f, FitOrange, seg: 8);
            f.Box(0.14f, 0.035f, 0.035f, 0.84f, y + 0.50f, -0.46f, RoomGlow);
            f.Box(0.16f, 0.12f, 0.006f, -0.30f, y + 0.42f, -0.474f, y > 1 ? RoomBlue : RoomRed); f.Box(0.12f, 0.15f, 0.006f, -0.08f, y + 0.40f, -0.474f, FitPaper);
        }
    }

    /// <summary>A double bunk with its head to the north wall (its foot end at the middle of the room), one of two side by side: a panel between them, a beam and a curtain on the
    /// open side (s: 1 east, -1 west), a shelf with its lamp at the head.</summary>
    private static void Berth(RoomParts r, Vector3 foot, float s, Color curtain)
    {
        DoubleBunk(r.Of(RoleWhole), foot, 180f);
        var f = new Fit(r.Of(RoleThings), foot, 0);
        Color panel = new(0.70f, 0.69f, 0.66f, HullLook.Matte);
        f.Box(0.03f, 2.28f, 1.96f, -s * 0.472f, 1.14f, 0, panel);
        f.Box(0.05f, 0.07f, 2.04f, s * 0.47f, 2.28f, 0, RoomFrame); f.Box(0.05f, 2.25f, 0.05f, s * 0.47f, 1.125f, 1.0f, RoomFrame);
        for (int i = 0; i < 6; i++) f.Box(0.05f, 2.08f, 0.055f, s * (0.475f + i % 2 * 0.03f), 1.20f, -0.96f + i * 0.05f, i % 2 == 0 ? curtain : curtain.Darkened(0.18f));
        f = new Fit(r.Of(RoleHung, new Vector3(0, 0, -1)), foot, 0);
        foreach (float y in new[] { BunkLowM, BunkHighM })
        {
            f.Box(0.60f, 0.02f, 0.10f, 0, y + 0.55f, -0.97f, FitTop); f.Box(0.10f, 0.13f, 0.02f, -0.14f, y + 0.63f, -0.99f, FitPaper, yaw: 8);
            f.Cyl(0.03f, 0.07f, 0.10f, y + 0.595f, -0.97f, FitOrange, seg: 8); f.Box(0.14f, 0.035f, 0.035f, 0, y + 0.50f, -0.99f, RoomGlow);
        }
    }

    /// <summary>What stands or hangs where a door would open makes way for it: gone while something is docked there (parts.gdshader, tag.y). Whole pieces at a time: what touches goes together.
    /// Beds stay (RoleWhole), and so does what lies flat on the deck or hangs over the door.</summary>
    private static void GiveWay(RoomParts r, float hw, float hd, float floor)
    {
        foreach (var (key, list) in r.Pieces(RoleHung, RoleThings, RoleYard))
        {
            bool yard = key.W == RoleYard, hung = key.W == RoleHung;
            var up = new List<(int At, Aabb Box)>();
            for (int i = 0; i < list.Count; i++)
            {
                var box = list[i].Item2 * list[i].Item1.GetAabb();
                if (!yard && (box.End.Y < floor + 0.06f || box.Position.Y > floor + 2.10f || box.Size.X > 3.2f || box.Size.Z > 3.2f)) continue;
                up.Add((i, box.Grow(hung ? 0.02f : 0.012f)));
            }
            var with = Enumerable.Range(0, up.Count).ToArray();
            int Root(int i) { while (with[i] != i) i = with[i] = with[with[i]]; return i; }
            for (int i = 0; i < up.Count; i++) for (int j = 0; j < i; j++) if (up[i].Box.Intersects(up[j].Box)) with[Root(i)] = Root(j);
            var gone = new Dictionary<int, int>();   // the part, and the door it makes way for
            foreach (var piece in Enumerable.Range(0, up.Count).GroupBy(Root))
            {
                int door = -1; float most = 0.02f;
                foreach (int i in piece)
                    for (int side = 0; side < 4; side++)
                        foreach (var (off, bit) in DoorSpots(side, hw, hd, true))
                        {
                            const float half = 0.60f, deep = 0.62f;
                            float line = side % 2 == 0 ? hd : hw; bool back = side is 0 or 3;
                            float a0 = back ? -line : line - deep, a1 = back ? -line + deep : line;
                            if (yard) (a0, a1) = back ? (-line - 1.2f, -line) : (line, line + 1.2f);
                            float wide = yard ? StepM / 2 : half;
                            var b = up[i].Box;
                            var (u0, u1, v0, v1) = side % 2 == 0 ? (b.Position.X, b.End.X, b.Position.Z, b.End.Z) : (b.Position.Z, b.End.Z, b.Position.X, b.End.X);
                            float over = Mathf.Min(u1, off + wide) - Mathf.Max(u0, off - wide), into = Mathf.Min(v1, a1) - Mathf.Max(v0, a0);
                            if (over > most && into > 0.005f) (most, door) = (over, bit);
                        }
                if (door >= 0) foreach (int i in piece) gone[up[i].At] = door;
            }
            foreach (var (i, door) in gone) r.Of(key.W, new Vector3(key.X, door + 1, key.Z)).Add(list[i]);
            foreach (int i in gone.Keys.OrderDescending()) list.RemoveAt(i);
        }
    }

    /// <summary>Two suits on their stand by the airlock, helmets on the shelf over them, boots under.</summary>
    private static void SuitCorner(Fit f, List<(Mesh, Transform3D, Color)> to, Vector3 foot, float yaw = 0)
    {
        Color white = new(0.80f, 0.79f, 0.75f, HullLook.Matte), dark = new(0.20f, 0.20f, 0.22f, HullLook.Matte);
        f.Box(0.86f, 0.05f, 0.40f, 0, 0.025f, 0.22f, FitDark);
        foreach (float s in Sides) f.Box(0.04f, 1.95f, 0.04f, s * 0.42f, 0.98f, 0.10f, FitGrey);
        f.Box(0.88f, 0.03f, 0.36f, 0, 1.66f, 0.20f, FitGrey);
        f.Cyl(0.014f, 0.84f, 0, 1.56f, 0.20f, FitSteel, seg: 8, roll: 90);
        foreach (float s in Sides)
        {
            float x = s * 0.21f; var band = s < 0 ? FitOrange with { A = 0 } : RoomTeal;
            f.Cyl(0.155f, 0.50f, x, 1.20f, 0.22f, white, 0.175f, 12);                        // the torso, hung by its neck ring
            f.Cyl(0.10f, 0.05f, x, 1.485f, 0.22f, FitSteel, seg: 14);
            f.Box(0.27f, 0.42f, 0.12f, x, 1.22f, 0.09f, white.Darkened(0.12f));               // the pack
            f.Box(0.15f, 0.10f, 0.03f, x, 1.24f, 0.385f, dark);                               // the box on the chest
            f.Box(0.03f, 0.03f, 0.01f, x - 0.03f, 1.255f, 0.402f, FitOrange); f.Box(0.05f, 0.02f, 0.01f, x + 0.03f, 1.255f, 0.402f, FitScreen);
            f.Cyl(0.165f, 0.05f, x, 0.96f, 0.22f, dark, seg: 12);
            foreach (float t in Sides)
            {
                f.Cyl(0.058f, 0.52f, x + t * 0.175f, 1.14f, 0.23f, white, 0.066f, 8, roll: t * 7);
                f.Cyl(0.062f, 0.05f, x + t * 0.182f, 1.10f, 0.23f, band, seg: 8, roll: t * 7);
                f.Cyl(0.048f, 0.12f, x + t * 0.205f, 0.84f, 0.24f, dark, seg: 8);
                f.Cyl(0.070f, 0.58f, x + t * 0.078f, 0.66f, 0.22f, white, 0.082f, 8);
                f.Cyl(0.078f, 0.05f, x + t * 0.078f, 0.62f, 0.22f, band, seg: 8);
            }
            Boots(f.On(x, 0.05f, 0.24f, s * 6));
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(yaw)); var head = foot + turn * new Vector3(x, 1.68f + 0.135f, 0.20f);
            to.Add((new SphereMesh { Radius = 0.135f, Height = 0.27f, RadialSegments = 14, Rings = 8 }, new Transform3D(Basis.Identity, head), white));
            to.Add((new SphereMesh { Radius = 0.118f, Height = 0.20f, RadialSegments = 14, Rings = 8 }, new Transform3D(Basis.Identity, head + turn * new Vector3(0, -0.005f, 0.045f)), new Color(0.36f, 0.22f, 0.07f, HullLook.Glass)));
        }
    }

    /// <summary>The second water recycler: a low cabinet, its still lying on top under a hood, the brine drawer at its foot.</summary>
    private static void BrineStill(Fit f)
    {
        Color shell = new(0.74f, 0.74f, 0.72f, HullLook.Matte), dark = new(0.24f, 0.25f, 0.27f, HullLook.Matte);
        f.Box(1.0f, 0.08f, 0.56f, 0, 0.04f, 0.30f, FitDark);
        f.Box(1.0f, 0.62f, 0.58f, 0, 0.39f, 0.31f, shell);
        f.Box(1.04f, 0.04f, 0.62f, 0, 0.72f, 0.31f, RoomTeal);
        foreach (float s in Sides) { f.Box(0.44f, 0.30f, 0.02f, s * 0.24f, 0.52f, 0.605f, shell.Darkened(0.08f)); f.Box(0.16f, 0.02f, 0.03f, s * 0.24f, 0.63f, 0.617f, dark); }
        f.Box(0.80f, 0.13f, 0.34f, 0, 0.20f, 0.60f, RoomSteel); f.Box(0.72f, 0.02f, 0.28f, 0, 0.262f, 0.60f, new Color(0.34f, 0.28f, 0.16f, HullLook.Glass));   // the brine
        f.Cyl(0.19f, 0.62f, -0.12f, 0.95f, 0.28f, new Color(0.60f, 0.61f, 0.62f, HullLook.Matte), seg: 18, roll: 90);
        foreach (float s in Sides) { f.Cyl(0.205f, 0.04f, -0.12f + s * 0.24f, 0.95f, 0.28f, dark, seg: 18, roll: 90); f.Box(0.06f, 0.10f, 0.34f, -0.12f + s * 0.24f, 0.78f, 0.28f, dark); }
        f.Cyl(0.05f, 0.34f, 0.32f, 0.91f, 0.16f, FitSteel, seg: 10); f.Cyl(0.035f, 0.40f, 0.42f, 0.94f, 0.16f, FitOrange, seg: 10); f.Cyl(0.065f, 0.05f, 0.32f, 1.09f, 0.16f, dark, seg: 10);
        f.Box(0.20f, 0.14f, 0.03f, 0.34f, 0.84f, 0.50f, FitDark, pitch: -24); f.Box(0.17f, 0.11f, 0.006f, 0.34f, 0.846f, 0.517f, FitScreen, pitch: -24);
    }

    private static void Boots(Fit f)
    {
        foreach (float s in Sides)
        {
            f.Box(0.09f, 0.05f, 0.25f, s * 0.065f, 0.025f, 0.02f, FitDark);
            f.Box(0.085f, 0.07f, 0.22f, s * 0.065f, 0.085f, 0.02f, FitGrey);
            f.Cyl(0.05f, 0.16f, s * 0.065f, 0.19f, -0.04f, FitGrey, 0.056f, 8);
        }
    }

    /// <summary>A round-cornered window with the plain outside.</summary>
    private static void Window(Fit f, float x, float y)
    {
        f.Box(0.80f, 0.62f, 0.05f, x, y, 0.02f, RoomFrame);
        f.Box(0.66f, 0.48f, 0.02f, x, y, 0.045f, RoomView);
        f.Box(0.025f, 0.48f, 0.03f, x, y, 0.05f, RoomFrame);
        f.Box(0.84f, 0.03f, 0.12f, x, y - 0.33f, 0.06f, FitTop);
    }

    private static void Couch(Fit f, float len)
    {
        Color cloth = new(0.38f, 0.40f, 0.36f, HullLook.Matte);
        f.Box(len, 0.10f, 0.72f, 0, 0.13f, 0.40f, FitDark);
        f.Box(len, 0.18f, 0.74f, 0, 0.27f, 0.40f, cloth.Darkened(0.2f));
        f.Box(len, 0.44f, 0.16f, 0, 0.58f, 0.10f, cloth.Darkened(0.1f), pitch: -8);
        foreach (float s in Sides)
        {
            f.Box(len / 2 - 0.13f, 0.12f, 0.58f, s * (len / 4 - 0.055f), 0.41f, 0.46f, cloth);
            f.Box(len / 2 - 0.14f, 0.34f, 0.12f, s * (len / 4 - 0.055f), 0.62f, 0.20f, cloth, pitch: -10);
            f.Box(0.12f, 0.40f, 0.74f, s * (len / 2 - 0.04f), 0.38f, 0.40f, cloth.Darkened(0.15f));
        }
        f.Box(0.36f, 0.30f, 0.10f, -len / 2 + 0.32f, 0.62f, 0.32f, RoomCloth, pitch: -16, yaw: 14);
        f.Box(0.52f, 0.025f, 0.62f, len / 2 - 0.36f, 0.485f, 0.47f, RoomTeal);                 // a blanket thrown over the arm
        f.Box(0.52f, 0.26f, 0.02f, len / 2 - 0.36f, 0.36f, 0.79f, RoomTeal);
    }

    /// <summary>Supply crates, one of them open.</summary>
    private static void Crates(Fit f)
    {
        void One(Fit c, float wide, float high, float deep, Color of)
        {
            c.Box(wide, high, deep, 0, high / 2, 0, of);
            foreach (float s in Sides) { c.Box(0.05f, high + 0.012f, deep + 0.012f, s * (wide / 2 - 0.06f), high / 2, 0, of.Darkened(0.35f)); c.Box(0.07f, 0.07f, 0.02f, s * wide * 0.22f, high * 0.72f, deep / 2 + 0.006f, FitSteel); }
            c.Box(wide * 0.34f, high * 0.3f, 0.01f, 0, high * 0.4f, deep / 2 + 0.004f, FitPaper);
        }
        One(f.On(0, 0, 0.27f), 0.62f, 0.42f, 0.46f, new Color(0.44f, 0.47f, 0.48f, HullLook.Matte));
        One(f.On(0.02f, 0.43f, 0.26f, 6), 0.50f, 0.30f, 0.38f, new Color(0.72f, 0.40f, 0.16f, HullLook.Matte));
        One(f.On(-0.56f, 0, 0.23f, -8), 0.40f, 0.32f, 0.34f, RoomBlue);
    }

    private static void Workbench(Fit f, float len)
    {
        Color blue = new(0.24f, 0.33f, 0.40f, HullLook.Matte);
        f.Box(len, 0.05f, 0.60f, 0, 0.86f, 0.31f, FitTop.Darkened(0.12f));
        f.Box(len - 0.04f, 0.05f, 0.56f, 0, 0.81f, 0.31f, blue);
        foreach (float s in Sides) foreach (float z in new[] { 0.07f, 0.55f }) f.Box(0.06f, 0.80f, 0.06f, s * (len / 2 - 0.05f), 0.40f, z, blue);
        f.Box(len - 0.1f, 0.03f, 0.50f, 0, 0.22f, 0.31f, blue);
        f.Box(0.36f, 0.42f, 0.50f, len / 2 - 0.26f, 0.57f, 0.31f, blue.Lightened(0.08f));
        foreach (float y in new[] { 0.46f, 0.60f, 0.73f }) f.Box(0.16f, 0.018f, 0.02f, len / 2 - 0.26f, y, 0.57f, FitSteel);
        f.Box(0.30f, 0.20f, 0.34f, -0.30f, 0.34f, 0.31f, FitOrange with { A = 0 }); f.Box(0.24f, 0.14f, 0.30f, 0.06f, 0.31f, 0.31f, FitGrey);
        // the vice, a job in hand on its mat, tools and a drill left out
        f.Box(0.11f, 0.10f, 0.20f, -len / 2 + 0.17f, 0.93f, 0.46f, FitGrey); f.Box(0.16f, 0.09f, 0.04f, -len / 2 + 0.17f, 0.99f, 0.56f, RoomSteel); f.Cyl(0.012f, 0.18f, -len / 2 + 0.17f, 0.93f, 0.62f, FitSteel, seg: 6, roll: 90);
        f.Box(0.42f, 0.008f, 0.30f, 0.06f, 0.889f, 0.34f, RoomTeal);
        f.Box(0.16f, 0.07f, 0.11f, 0.05f, 0.925f, 0.33f, FitGrey, yaw: 20); f.Box(0.10f, 0.012f, 0.08f, 0.05f, 0.965f, 0.33f, FitScreen, yaw: 20);
        f.Box(0.20f, 0.014f, 0.022f, 0.24f, 0.90f, 0.46f, FitSteel, yaw: 34); f.Box(0.09f, 0.022f, 0.028f, 0.17f, 0.90f, 0.50f, FitRed, yaw: 34);
        f.Box(0.06f, 0.16f, 0.05f, 0.44f, 0.96f, 0.28f, FitOrange, pitch: 80); f.Cyl(0.032f, 0.17f, 0.44f, 0.925f, 0.22f, FitDark, seg: 10, pitch: 90);
        f.Cyl(0.045f, 0.10f, 0.50f, 0.935f, 0.46f, FitMug, seg: 10); for (int i = 0; i < 4; i++) f.Box(0.012f, 0.13f, 0.012f, 0.48f + i % 2 * 0.035f, 1.02f, 0.445f + i / 2 * 0.03f, i % 2 == 0 ? FitOrange : FitSteel, roll: 8 - i * 6);
    }

    private static void ToolBoard(Fit f, float x, float y, float wide)
    {
        f.Box(wide, 0.62f, 0.03f, x, y, 0.02f, new Color(0.30f, 0.38f, 0.44f, HullLook.Matte));
        f.Box(wide + 0.04f, 0.04f, 0.05f, x, y + 0.31f, 0.025f, FitGrey);
        for (int i = 0; i < 8; i++)
        {
            float at = x - wide / 2 + 0.10f + i * (wide - 0.2f) / 7, len = 0.18f + i * 3 % 4 * 0.05f;
            f.Box(0.022f, len, 0.02f, at, y + 0.20f - len / 2, 0.05f, FitSteel);
            f.Box(0.032f, 0.09f, 0.028f, at, y + 0.16f - len, 0.05f, i % 3 == 0 ? FitRed : i % 3 == 1 ? FitOrange : FitDark);
            if (i % 3 == 2) f.Box(0.08f, 0.03f, 0.022f, at, y + 0.20f, 0.05f, FitSteel);
        }
    }

    // ---- its light -----------------------------------------------------------------------------------------------------------------------------

    /// <summary>The room from inside: every face looks the other way.</summary>
    private static ArrayMesh Flipped(ArrayMesh mesh)
    {
        var a = mesh.SurfaceGetArrays(0);
        List<Vector2> Uv(Mesh.ArrayType of) => a[(int)of].AsVector2Array() is { Length: > 0 } uv ? uv.ToList() : new Vector2[a[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length].ToList();
        var idx = a[(int)Mesh.ArrayType.Index].AsInt32Array();
        for (int i = 0; i < idx.Length; i += 3) (idx[i + 1], idx[i + 2]) = (idx[i + 2], idx[i + 1]);
        return Baked(a[(int)Mesh.ArrayType.Vertex].AsVector3Array().ToList(), a[(int)Mesh.ArrayType.Normal].AsVector3Array().Select(n => -n).ToList(),
            Uv(Mesh.ArrayType.TexUV), Uv(Mesh.ArrayType.TexUV2), idx.ToList());
    }

    /// <summary>How much of each lamp every spot of the room sees past the furniture, and how open it lies: soft shadows for the price of one look
    /// into a small block of numbers. Worked out once a run, one room after the other, beside the game: until it is there (a moment after the room is
    /// first seen) the lamps throw no shadows. cells: how fine; a big hall gets bigger steps.</summary>
    private static ImageTexture3D BakeLight(IEnumerable<(Mesh Mesh, Transform3D At, Color)> solid, Vector3 from, Vector3 size, (Vector3 A, Vector3 B)[] lamps, float cells = 200_000)
    {
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.Rgba8, 1, 1, 1, false, [Image.CreateFromData(1, 1, false, Image.Format.Rgba8, [150, 150, 150, 170])]);
        var read = new Dictionary<Mesh, (Vector3[] V, int[] Index)>();   // the engine's meshes are read here, the rest needs nothing of it
        var parts = solid.Select(p =>
        {
            if (!read.TryGetValue(p.Mesh, out var m)) { var arrays = p.Mesh.SurfaceGetArrays(0); m = read[p.Mesh] = (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(), arrays[(int)Mesh.ArrayType.Index].AsInt32Array()); }
            return (m.V, m.Index, p.At);
        }).ToList();
        lock (BakeLock)
            _baking = _baking.ContinueWith(_ =>
            {
                try
                {
                    if (_closing) return;
                    var (nx, ny, nz, slices) = LightOf(parts, from, size, lamps, cells);
                    var hand = Callable.From(() =>
                    {
                        var images = new Godot.Collections.Array<Image>();
                        foreach (var bytes in slices) images.Add(Image.CreateFromData(nx, ny, false, Image.Format.Rgba8, bytes));
                        texture.Create(Image.Format.Rgba8, nx, ny, nz, false, images);
                    });
                    lock (BakeLock) if (!_closing) hand.CallDeferred();
                }
                catch (Exception e) { GD.PushError($"the light of a room: {e}"); }
            }, System.Threading.Tasks.TaskScheduler.Default);
        return texture;
    }

    private static readonly object BakeLock = new();
    private static bool _closing;
    /// <summary>The game is closing: nothing more is handed to the engine.</summary>
    public static void StopBaking() { lock (BakeLock) _closing = true; }
    private static System.Threading.Tasks.Task _baking = System.Threading.Tasks.Task.CompletedTask;

    private static (int X, int Y, int Z, byte[][] Slices) LightOf(List<(Vector3[] V, int[] Index, Transform3D At)> solid, Vector3 from, Vector3 size, (Vector3 A, Vector3 B)[] lamps, float cells)
    {
        var some = new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount / 3) };   // the game goes on meanwhile
        float cell = Mathf.Max(0.10f, Mathf.Pow(size.X * size.Y * size.Z / cells, 1 / 3f));
        int nx = Mathf.CeilToInt(size.X / cell), ny = Mathf.CeilToInt(size.Y / cell), nz = Mathf.CeilToInt(size.Z / cell);
        var step = new Vector3(size.X / nx, size.Y / ny, size.Z / nz);
        var full = new bool[nx * ny * nz];
        int At(int x, int y, int z) => x + nx * (y + ny * z);
        foreach (var (v, idx, at) in solid)
        {
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                Vector3 a = at * v[idx[t]], b = at * v[idx[t + 1]] - a, c = at * v[idx[t + 2]] - a;
                int m = Mathf.CeilToInt(Mathf.Max(b.Length(), Mathf.Max(c.Length(), (c - b).Length())) / (cell * 0.7f)) + 1;
                for (int p = 0; p <= m; p++)
                    for (int q = 0; q <= m - p; q++)
                    {
                        var g = (a + b * p / m + c * q / m - from) / step;
                        int x = Mathf.FloorToInt(g.X), y = Mathf.FloorToInt(g.Y), z = Mathf.FloorToInt(g.Z);
                        if (x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz && g.Y > 0.6f) full[At(x, y, z)] = true;   // what lies flat on the deck throws no shadow
                    }
            }
        }
        // how far one gets on a way through the room: 1 all of it, 0 stopped at once; a corner of something brushed on the way takes a part
        float Clear(Vector3 a, Vector3 b, float skip)
        {
            var way = b - a; float len = way.Length(), left = 1; int n = Mathf.CeilToInt(len / (cell * 0.8f));
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) / n;
                if (u * len < skip) continue;
                var g = (a + way * u - from) / step;
                int x = (int)g.X, y = (int)g.Y, z = (int)g.Z;
                if (g.X < 0 || g.Y < 0 || g.Z < 0 || x >= nx || y >= ny || z >= nz) break;
                if (full[At(x, y, z)] && (left -= 0.5f) <= 0) return 0;
            }
            return left;
        }
        var round = new List<Vector3>();
        for (int i = 0; i < 18; i++) { float up = 1 - 2 * (i + 0.5f) / 18, ring = Mathf.Sqrt(1 - up * up), turn = i * 2.39996f; round.Add(new Vector3(ring * Mathf.Cos(turn), up, ring * Mathf.Sin(turn))); }
        const int samples = 5; const float openM = 0.85f;
        var got = new Vector4[full.Length];
        System.Threading.Tasks.Parallel.For(0, nz, some, z =>
        {
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    if (full[At(x, y, z)]) { got[At(x, y, z)] = new Vector4(-1, 0, 0, 0); continue; }
                    var at = from + new Vector3((x + 0.5f) * step.X, (y + 0.5f) * step.Y, (z + 0.5f) * step.Z);
                    var see = new Vector4();
                    for (int l = 0; l < 3; l++)
                        for (int s = 0; s < samples; s++) see[l] += Clear(at, l == 2 ? new Vector3(Mathf.Clamp(at.X + (s - 2) * 0.9f, lamps[2].A.X, lamps[2].B.X), lamps[2].A.Y, lamps[2].A.Z) : lamps[l].A.Lerp(lamps[l].B, (s + 0.5f) / samples), cell) / samples;
                    foreach (var way in round)
                    {
                        // a wall or the deck closes it off as a thing does
                        float to = openM;
                        for (int k = 0; k < 3; k++) if (Mathf.Abs(way[k]) > 1e-3f) to = Mathf.Min(to, ((way[k] > 0 ? from[k] + size[k] : from[k]) - at[k]) / way[k]);
                        see.W += Clear(at, at + way * openM, cell) * (0.35f + 0.65f * Mathf.Clamp(to / openM, 0, 1)) / round.Count;
                    }
                    got[At(x, y, z)] = see;
                }
        });
        // inside a thing: what its open neighbours have, so no dark seeps out through a surface; then once over it all, softly
        var soft = new Vector4[got.Length];
        System.Threading.Tasks.Parallel.For(0, nz, some, z =>
        {
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++)
                {
                    var sum = new Vector4(); float share = 0;
                    for (int dz = -1; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy, zz = z + dz;
                        if (xx < 0 || yy < 0 || zz < 0 || xx >= nx || yy >= ny || zz >= nz || got[At(xx, yy, zz)].X < 0) continue;
                        float k = (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1) * (dz == 0 ? 2 : 1);
                        sum += got[At(xx, yy, zz)] * k; share += k;
                    }
                    soft[At(x, y, z)] = share > 0 ? sum / share : new Vector4(0, 0, 0, 0.1f);
                }
        });
        var slices = new byte[nz][];
        for (int z = 0; z < nz; z++)
        {
            var bytes = new byte[nx * ny * 4];
            for (int i = 0; i < nx * ny; i++) for (int k = 0; k < 4; k++) bytes[i * 4 + k] = (byte)Mathf.Clamp((int)(soft[i + nx * ny * z][k] * 255 + 0.5f), 0, 255);
            slices[z] = bytes;
        }
        return (nx, ny, nz, slices);
    }
}
