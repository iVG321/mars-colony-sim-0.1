namespace MarsColony.View.Models;

/// <summary>
/// The suitport with its roof off (data/inside.json, airlock): the vessel itself cut open, its round flanks down to the low wall, the wall with the
/// ports to the height of a suit. Inside, what a crew needs to climb into a suit through its back, and the plain's dust on the deck by the ports.
/// The lids of the ports, the suits on them and who climbs through are LockLayer's.
/// </summary>
public static partial class Models
{
    /// <summary>Over the ground: a lock's deck, the middle of its ports; how high the wall they are in stays when it is cut (m).</summary>
    public const float LockDeckY = LockFloorY, LockPortY = 1.40f;
    private const float LockPortWallTop = LockAxisY - 0.02f, LockSkin = 0.08f, LockWestX = -1.80f, LockEastX = 1.79f;

    /// <summary>What stands in the lock: on a site it is seen as it is, in the finished lock it is cut and lit with the rest.</summary>
    private static void LockGoods(KitParts p)
    {
        float y = LockFloorY;
        var f = new Fit(p.Inside, new Vector3(0, y, 0), 0);
        // before the ports a step of grating to climb from, a drain under it for what is brushed off
        f.Box(0.34f, 0.03f, 1.50f, -1.60f, 0.20f, 0, FitSteel);
        for (int i = 0; i < 9; i++) f.Box(0.30f, 0.012f, 0.05f, -1.60f, 0.219f, -0.64f + i * 0.16f, FitDark);
        foreach (float s in Sides) { f.Box(0.04f, 0.19f, 0.04f, -1.47f, 0.095f, s * 0.70f, FitDark); f.Box(0.04f, 0.19f, 0.04f, -1.72f, 0.095f, s * 0.70f, FitDark); }
        f.Box(0.50f, 0.012f, 1.10f, -1.14f, 0.006f, 0, FitMat);
        for (int i = 0; i < 6; i++) f.Box(0.46f, 0.008f, 0.03f, -1.14f, 0.016f, -0.45f + i * 0.18f, FitDark);
        // the bench along the north flank, boots under it, what is worn under a suit laid out on it
        f.Box(1.35f, 0.05f, 0.36f, -0.42f, 0.42f, -0.70f, FitTop);
        foreach (float x in new[] { -1.02f, 0.18f }) f.Box(0.06f, 0.40f, 0.30f, x, 0.20f, -0.68f, FitDark);
        f.Box(1.18f, 0.03f, 0.04f, -0.42f, 0.13f, -0.60f, FitSteel);
        for (int i = 0; i < 3; i++) Boots(f.On(-0.86f + i * 0.42f, 0, -0.68f, i * 7 - 6));
        f.Box(0.34f, 0.09f, 0.26f, -0.80f, 0.49f, -0.70f, LockUnder); f.Box(0.30f, 0.05f, 0.24f, -0.80f, 0.56f, -0.70f, LockUnder.Lightened(0.12f));
        f.Box(0.24f, 0.05f, 0.18f, -0.28f, 0.47f, -0.68f, FitOrange, yaw: 14);
        LockHelmet(f, 0.10f, 0.60f, -0.70f);
        // bottles for the packs in their rack on the south flank, a hose over them; the tin of brushes beside it
        f.Box(0.84f, 0.05f, 0.05f, -0.52f, 0.78f, 0.80f, FitSteel); f.Box(0.84f, 0.04f, 0.24f, -0.52f, 0.02f, 0.66f, FitDark);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.82f + i * 0.20f;
            f.Cyl(0.075f, 0.74f, x, 0.41f, 0.66f, i < 3 ? FitPaper : RoomTeal, seg: 14); f.Cyl(0.077f, 0.07f, x, 0.62f, 0.66f, ViewStyle.Lock.Band with { A = HullLook.Matte }, seg: 14);
            f.Cyl(0.030f, 0.09f, x, 0.82f, 0.66f, FitSteel, 0.022f, 8);
        }
        f.Box(0.72f, 0.025f, 0.025f, -0.52f, 0.88f, 0.66f, FitOrange);
        f.Cyl(0.085f, 0.24f, 0.16f, 0.12f, 0.68f, RoomBlue, 0.095f, 12);
        foreach (var (dx, dz, tilt) in new[] { (-0.03f, 0f, 9f), (0.04f, 0.02f, -11f) }) { f.Box(0.022f, 0.44f, 0.022f, 0.16f + dx, 0.36f, 0.68f + dz, FitTop, roll: tilt); f.Box(0.10f, 0.05f, 0.05f, 0.16f + dx * 2.4f, 0.60f, 0.68f + dz, FitDark, roll: tilt); }
        // the crew lock, on the way to the room: a mat, a crate of filters
        f.Box(0.62f, 0.010f, 0.70f, 1.34f, 0.005f, 0, FitMat);
        f.Box(0.36f, 0.24f, 0.22f, 0.84f, 0.12f, -0.36f, FitOrange); f.Box(0.37f, 0.03f, 0.23f, 0.84f, 0.25f, -0.36f, FitDark);
        // the plain: heaped in the corners by the ports and along the step, however often it is swept
        foreach (var (x, z, r) in new[] { (-1.66f, -0.62f, 0.20f), (-1.68f, 0.60f, 0.17f), (-1.40f, -0.72f, 0.13f), (-1.36f, 0.30f, 0.10f), (-1.02f, 0.62f, 0.10f), (-1.62f, 0.05f, 0.15f) })
            p.Inside.Add((new SphereMesh { Radius = r, Height = r * 0.34f, IsHemisphere = true, RadialSegments = 12, Rings = 3 }, new Transform3D(Basis.FromEuler(new Vector3(0, x * 9, 0)).Scaled(new Vector3(1, 1, 1.35f)), new Vector3(x, y - 0.004f, z)), LockDust));
    }
    private static readonly Color LockUnder = new(0.30f, 0.42f, 0.56f, HullLook.Matte), LockDust = new(0.52f, 0.29f, 0.18f, HullLook.Matte);

    private static void LockHelmet(Fit f, float x, float y, float z)
    {
        f.Cyl(0.12f, 0.03f, x, y - 0.125f, z, FitSteel, seg: 14);
        f.Cyl(0.075f, 0.06f, x, y + 0.095f, z, FitPaper, 0.02f, 14); f.Cyl(0.135f, 0.13f, x, y, z, FitPaper, 0.075f + 0.045f, 16); f.Cyl(0.115f, 0.05f, x, y - 0.085f, z, FitPaper, 0.135f, 16);
        f.Box(0.17f, 0.11f, 0.04f, x, y + 0.005f, z + 0.115f, new Color(0.40f, 0.24f, 0.08f, HullLook.Glass));   // the gold of its visor
    }

    /// <summary>The lock cut open: its own hull, an inner skin, a bulkhead between its two parts, what hangs on the walls.</summary>
    private static void LockOpen(KitParts p, int ports, int rooms)
    {
        if (p.Look is not { } look) return;
        float y = LockFloorY, r1 = LockR - LockSkin, r2 = CrewR - LockSkin, neck = LockR / CrewR, low = View.Inside.Book.SillM + LockFloorY - KitFloorM;
        var r = new RoomParts();
        // the flasks strapped to its flanks go whole with their wall: their feet hang just where it is cut
        var hull = new KitParts(p.Accent) { Look = look };
        foreach (var (from, to) in new[] { (p.Roof, hull.Roof), (p.RoofLit, hull.RoofLit), (p.Windows, hull.Windows), (p.Lamps, hull.Lamps) })
            foreach (var (mesh, at, c) in from)
            {
                var box = at * mesh.GetAabb();
                bool beside = Mathf.Min(Mathf.Abs(box.Position.Z), Mathf.Abs(box.End.Z)) > LockR - 0.12f && box.Position.Y > 1.15f && box.GetCenter().X < LockJointX - 0.1f;
                to.Add((mesh, beside ? at.Translated(new Vector3(0, 0.19f, 0)) : at, c));
            }
        HullOf(hull, r, null, new CutSpec(1.93f, LockR, 0.05f, LockAxisY, LockAxisY + LockR, LockR, CutShape.Barrel));

        var liner = r.Of(RoleLiner);
        var along = new Basis(Vector3.Back, Mathf.Pi / 2);
        void Skin(float rad, float axisY, float x0, float x1) => liner.Add((Flipped(Lathe([(rad, -(x1 - x0) / 2), (rad, (x1 - x0) / 2)], 0, 360, 40)), new Transform3D(along, new Vector3((x0 + x1) / 2, axisY, 0)), RoomWall));
        void Disc(List<(Mesh, Transform3D, Color)> to, float rad, float thick, float x, float axisY, Color c) => to.Add((new CylinderMesh { TopRadius = rad, BottomRadius = rad, Height = thick, RadialSegments = 40, Rings = 1 }, new Transform3D(along, new Vector3(x, axisY, 0)), c));
        void Hoop(float rad, float axisY, float x, float wide) => liner.Add((Flipped(Lathe([(rad + 0.03f, -wide / 2), (rad - 0.03f, -wide / 2), (rad - 0.03f, wide / 2), (rad + 0.03f, wide / 2)], 0, 360, 40)), new Transform3D(along, new Vector3(x, axisY, 0)), RoomFrame));
        Skin(r1, LockAxisY, LockWestX, LockJointX); Skin(r2, CrewAxisY, LockJointX, LockEastX);
        Disc(liner, r1, 0.02f, LockWestX - 0.01f, LockAxisY, RoomWall); Disc(liner, r2, 0.02f, LockEastX + 0.01f, CrewAxisY, RoomWall);
        foreach (float x in new[] { LockWestX + 0.04f, -0.92f, -0.10f }) Hoop(r1, LockAxisY, x, x < -1.5f ? 0.08f : 0.05f);
        Hoop(r2, CrewAxisY, LockEastX - 0.04f, 0.08f);
        // the bulkhead between them: a ring of plate, its rim and its bolts
        foreach (float s in Sides)
        {
            var ring = r.Of(RoleHung, new Vector3(0, 0, s));
            const int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.DegToRad(Mathf.Lerp(-42f, 68f, (i + 0.5f) / steps)), len = Mathf.DegToRad(110f / steps) * r1 + 0.02f;
                var mid = new Vector3(LockJointX, Mathf.Lerp(CrewAxisY + Mathf.Sin(a) * r2, LockAxisY + Mathf.Sin(a) * r1, 0.5f), s * Mathf.Cos(a) * (r1 + r2) / 2);
                var turn = new Basis(Vector3.Right, -s * a);
                ring.Add((new BoxMesh { Size = new Vector3(0.05f, len, r1 - r2 + 0.10f) }, new Transform3D(turn, mid), RoomWall.Darkened(0.18f) with { A = HullLook.Matte }));
                var edge = new Vector3(LockJointX, CrewAxisY + Mathf.Sin(a) * (r2 - 0.02f), s * Mathf.Cos(a) * (r2 - 0.02f));
                ring.Add((new BoxMesh { Size = new Vector3(0.11f, len * r2 / r1 + 0.01f, 0.06f) }, new Transform3D(turn, edge), i % 5 == 2 ? FitOrange : RoomFrame));
            }
        }
        // the solid between the skins, up to where the walls are cut
        float cut = low - 0.004f, cutNeck = CrewAxisY + (low - LockAxisY) / neck - 0.004f;
        foreach (float s in Sides)
        {
            float Half(float rad, float axisY, float at) => Mathf.Sqrt(rad * rad - (at - axisY) * (at - axisY));
            float o1 = Half(LockR, LockAxisY, cut), i1 = Half(r1, LockAxisY, cut), o2 = Half(CrewR, CrewAxisY, cutNeck), i2 = Half(r2, CrewAxisY, cutNeck);
            Bar(liner, LockJointX - LockWestX + 0.12f, 0.05f, o1 - i1, (LockWestX + LockJointX) / 2 - 0.05f, cut - 0.025f, s * (o1 + i1) / 2, RoomFrame);
            Bar(liner, LockEastX - LockJointX + 0.05f, 0.05f, o2 - i2, (LockEastX + LockJointX) / 2 + 0.02f, cutNeck - 0.025f, s * (o2 + i2) / 2, RoomFrame);
            Bar(liner, 0.05f, 0.05f, 0.42f, LockEastX + 0.04f, cutNeck - 0.025f, s * 0.72f, RoomFrame);
        }
        Bar(liner, 0.15f, 0.05f, 2 * r1 - 0.02f, LockWestX - 0.10f, LockPortWallTop - 0.029f, 0, RoomFrame);
        Bar(r.Of(RoleYard), 0.10f, 0.02f, 2 * r1 - 0.10f, LockWestX - 0.10f, LockPortWallTop - 0.006f, 0, FootSteel);   // a strip of steel along it: so wide a cut would read as a kerb

        // the deck, narrow where the vessel is round
        var things = r.Of(RoleThings);
        float Wide(float rad, float axisY) => 2 * Mathf.Sqrt(rad * rad - (axisY - y) * (axisY - y)) + 0.02f;
        things.Add((new BoxMesh { Size = new Vector3(LockJointX - LockWestX, 0.03f, Wide(r1, LockAxisY)) }, new Transform3D(Basis.Identity, new Vector3((LockWestX + LockJointX) / 2, y - 0.015f, 0)), RoomDeck));
        things.Add((new BoxMesh { Size = new Vector3(LockEastX - LockJointX, 0.03f, Wide(r2, CrewAxisY)) }, new Transform3D(Basis.Identity, new Vector3((LockJointX + LockEastX) / 2, y - 0.015f, 0)), RoomDeck));
        things.AddRange(p.Inside);

        // ---- the walls
        Fit On(float x, float z, float ox, float yaw) => new(r.Of(RoleHung, new Vector3(x, 0, z)), new Vector3(ox, 0, 0), yaw);
        var west = On(-1, 0, LockWestX, 90); var east = On(1, 0, LockEastX, -90);
        float step = PortStep(ports, 3f), rim = Mathf.Min(0.30f, step * 0.46f);
        for (int i = 0; i < ports; i++)
        {
            float x = (i - (ports - 1) / 2f) * step;
            west.Cyl(rim, 0.05f, x, LockPortY, 0.025f, RoomFrame, seg: 24, pitch: 90);
            west.Cyl(rim - 0.045f, 0.02f, x, LockPortY, 0.045f, new Color(0.03f, 0.03f, 0.035f, HullLook.Matte), seg: 24, pitch: 90);   // the way into the suit's back
            west.Box(0.10f, 0.035f, 0.02f, x, LockPortY - rim - 0.05f, 0.012f, i % 2 == 0 ? FitPaper : FitOrange);
            west.Box(0.04f, 0.04f, 0.02f, x + 0.09f, LockPortY - rim - 0.05f, 0.012f, RoomGlow);
        }
        west.Box((ports - 1) * step + 0.5f, 0.04f, 0.04f, 0, LockPortY - rim - 0.15f, 0.09f, new Color(0.80f, 0.62f, 0.14f, HullLook.Matte));   // the bar to hold on to
        // the door to the room, shut while the ports are worked
        east.Box(0.98f, 1.62f, 0.05f, 0, y + 0.79f, 0.015f, RoomFrame); east.Box(0.80f, 1.46f, 0.05f, 0, y + 0.75f, 0.035f, new Color(0.66f, 0.66f, 0.64f, HullLook.Matte));
        east.Box(0.025f, 1.44f, 0.012f, 0, y + 0.75f, 0.063f, FitDark);
        foreach (float s in Sides) { east.Box(0.13f, 0.32f, 0.012f, s * 0.20f, y + 1.02f, 0.064f, RoomView); east.Box(0.05f, 0.24f, 0.03f, s * 0.05f, y + 0.62f, 0.07f, FitOrange); }
        east.Box(0.50f, 0.03f, 0.05f, 0, y + 1.65f, 0.05f, RoomGlow);
        // the round flanks: x along the wall, hung as far in as the skin is at that height
        foreach (float s in Sides)
        {
            float In(float at, bool crew = false) => crew ? Mathf.Sqrt(r2 * r2 - (at - CrewAxisY) * (at - CrewAxisY)) : Mathf.Sqrt(r1 * r1 - (at - LockAxisY) * (at - LockAxisY));
            var list = r.Of(RoleHung, new Vector3(0, 0, s));
            Fit At(float x, float at, bool crew = false) => new(list, new Vector3(x, at, s * In(at, crew)), s < 0 ? 0 : 180);
            // helmets on their shelf, the north one over the bench
            var shelf = At(-0.42f, 1.98f);
            shelf.Box(1.30f, 0.03f, 0.30f, 0, 0, 0.17f, FitTop); foreach (float e in Sides) shelf.Box(0.03f, 0.16f, 0.22f, e * 0.58f, -0.09f, 0.13f, FitGrey);
            for (int i = 0; i < 4; i++) if (s < 0 || i % 2 == 0) LockHelmet(shelf, -0.48f + i * 0.32f, 0.155f, 0.17f);
            if (s > 0) for (int i = 0; i < 2; i++) shelf.Box(0.22f, 0.14f, 0.20f, -0.16f + i * 0.64f, 0.085f, 0.16f, i == 0 ? RoomBlue : FitFood);
            // brushes on their hooks by the ports: one with a long handle, two for the hands, a hose that sucks the dust off
            var hooks = At(-1.38f, 1.72f);
            hooks.Box(0.62f, 0.05f, 0.03f, 0, 0.10f, 0.02f, FitSteel);
            hooks.Box(0.025f, 0.62f, 0.025f, -0.22f, -0.22f, 0.07f, FitTop); hooks.Box(0.05f, 0.05f, 0.20f, -0.22f, -0.55f, 0.10f, FitOrange); hooks.Box(0.045f, 0.07f, 0.19f, -0.22f, -0.60f, 0.10f, FitDark);
            foreach (float x in new[] { -0.06f, 0.06f }) { hooks.Box(0.05f, 0.17f, 0.03f, x, 0, 0.06f, RoomTeal); hooks.Box(0.06f, 0.10f, 0.03f, x, -0.13f, 0.06f, FitTop); hooks.Box(0.055f, 0.09f, 0.04f, x, -0.13f, 0.09f, FitDark); }
            for (int i = 0; i < 6; i++) { float a = i * Mathf.Pi / 3; hooks.Box(0.115f, 0.035f, 0.035f, 0.23f + Mathf.Cos(a) * 0.09f, -0.10f + Mathf.Sin(a) * 0.09f, 0.06f, FitGrey, roll: Mathf.RadToDeg(a) + 90); }
            // the strip that lights it, over the shelf where the skin leans in
            var strip = At(-0.65f, 2.52f); strip.Box(1.95f, 0.05f, 0.07f, 0, 0.03f, 0.05f, FitGrey); strip.Box(1.85f, 0.03f, 0.05f, 0, 0, 0.07f, RoomGlow);
            // the crew lock's side: who is out, the air; opposite it the inside of the emergency hatch
            var panel = At(HatchX - 0.12f, 1.72f, crew: true);
            if ((rooms & (s < 0 ? 1 : 2)) != 0)
            {
                // the door to the room beside it, as the one at its end
                float down = y - 1.72f;
                panel.Box(0.98f, 1.62f, 0.05f, 0, down + 0.79f, 0.10f, RoomFrame); panel.Box(0.80f, 1.46f, 0.05f, 0, down + 0.75f, 0.12f, new Color(0.66f, 0.66f, 0.64f, HullLook.Matte));
                panel.Box(0.025f, 1.44f, 0.012f, 0, down + 0.75f, 0.148f, FitDark);
                foreach (float e in Sides) { panel.Box(0.13f, 0.32f, 0.012f, e * 0.20f, down + 1.02f, 0.149f, RoomView); panel.Box(0.05f, 0.24f, 0.03f, e * 0.05f, down + 0.62f, 0.155f, FitOrange); }
            }
            else if (s < 0)
            {
                panel.Box(0.62f, 0.46f, 0.05f, 0, 0, 0.035f, FitDark); panel.Box(0.36f, 0.30f, 0.01f, -0.09f, 0.03f, 0.064f, FitScreen);
                for (int i = 0; i < 6; i++) panel.Box(0.035f, 0.035f, 0.012f, 0.17f + i % 2 * 0.07f, 0.12f - i / 2 * 0.09f, 0.064f, i % 5 == 0 ? FitOrange : RoomTeal);
            }
            else { panel.Box(0.84f, 0.80f, 0.05f, 0, 0, 0.03f, RoomFrame); panel.Box(0.72f, 0.70f, 0.04f, 0, 0, 0.05f, RoomRed); panel.Cyl(0.12f, 0.05f, 0, 0, 0.09f, FitSteel, seg: 14, pitch: 90); }
        }
        float lampY = 2.75f;
        (Vector3, Vector3) Hung(Vector3 at) => (new(at.X - at.Z / 2, lampY, at.Y), new(at.X + at.Z / 2, lampY, at.Y));
        (Vector3, Vector3)[] lamps = [Hung(look.At[0]), Hung(look.At[1]), (new(-1.5f, 2.45f, -0.85f), new(0.3f, 2.45f, -0.85f))];
        lamps[1] = (lamps[1].Item1 with { Y = 2.45f }, lamps[1].Item2 with { Y = 2.45f });   // the crew lock is lower
        var warm = new Color(1.0f, 0.66f, 0.36f);
        (Vector3, float, Color)[] spots = [(new(-1.30f, 1.55f, 0), 1.1f, warm * 0.9f), (new(1.2f, 1.7f, -0.5f), 0.9f, new Color(0.25f, 0.62f, 0.75f) * 0.8f), (new(1.4f, 2.2f, 0), 1.0f, warm * 0.6f)];
        var fromAt = new Vector3(LockWestX, y, -r1); var size = new Vector3(LockEastX - LockWestX, LockAxisY + r1 - y, 2 * r1);
        var stripe = p.Accent.Lerp(new Color(0.2f, 0.2f, 0.2f), 0.35f).SrgbToLinear();
        p.Cut = (r.Build(), new CutRoom
        {
            Half = new Vector2(1.93f, LockR), Chamfer = 0.05f, KneeY = LockAxisY, TopY = LockAxisY + LockR, Shape = CutShape.Barrel, LieM = LockR,
            Neck = new Vector4(LockJointX, neck, CrewAxisY, 1), WestTop = LockPortWallTop, Ways = 0,
            Stripe = new Vector3(stripe.R, stripe.G, stripe.B), Lane = new Vector4(0, 1.7f, 0.2f, 0), Dusty = look.Dusty, FloorUp = y - KitFloorM, Look = look,
            Light = BakeLight(r.Solid(), fromAt, size, lamps, cells: 50_000), LightFrom = fromAt, LightSize = size, Lamps = lamps, Spots = spots,
        });
    }

    /// <summary>The lid of a port as one sees it from inside, hung on its left side: LockLayer swings it open for whoever climbs through. In its own frame it looks along +z.</summary>
    public static ArrayMesh PortLid(float rim)
    {
        var parts = new List<(Mesh, Transform3D, Color)>();
        var f = new Fit(parts, new Vector3(rim, 0, 0), 0);
        f.Cyl(rim - 0.02f, 0.035f, 0, 0, 0.0175f, FitPaper, seg: 24, pitch: 90); f.Cyl(rim - 0.09f, 0.02f, 0, 0, 0.04f, FitGrey, seg: 24, pitch: 90);
        f.Cyl(rim * 0.30f, 0.05f, 0, 0, 0.05f, ViewStyle.Lock.Band with { A = HullLook.Matte }, seg: 14, pitch: 90);
        foreach (float a in new[] { 0f, 60f, 120f }) f.Box(rim * 0.95f, 0.025f, 0.02f, 0, 0, 0.085f, FitSteel, roll: a);
        f.Box(0.06f, 0.16f, 0.05f, -rim + 0.01f, 0, 0.02f, FitDark);
        return MeshMerge.Build(parts);
    }
}
