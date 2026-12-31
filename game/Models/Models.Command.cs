namespace MarsColony.View.Models;

/// <summary>
/// The colony base's own model: the command hub (old game, asset pass 1, Models.Command.cs, carried over as it was: "it must read as mission
/// command and control, the hub of the colony"). Not a habitat cylinder. The tier comes from the footprint, as in the old game: T1 under
/// 70 m2, T2 (old 10 x 8 m) from 70, T3 (old 14 x 10 m) from 120: the same routine draws all three, so T2 and T3 need only their footprints
/// in data. Inside: the hub's tables, galley and console (Models.Kit.cs), the water recycler racks (old Models.Water.cs) and the CO2
/// scrubber rack (old Models.Cdra.cs).
/// </summary>
public static partial class Models
{
    private static int BaseTier(float w, float d) => w * d >= 120f ? 3 : w * d >= 75f ? 2 : 1;

    /// <summary>The base with a second and a third deck on the same ground (12-22): the tier comes with the look, not from the footprint.</summary>
    private static void CommandHub2(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, 2);
    private static void CommandHub3(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, 3);
    private static void CommandHub(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, BaseTier(w, d));

    private static void CommandHub(KitParts p, float w, float d, float h, int tier)
    {
        bool tall = tier > BaseTier(w, d);
        if (tier == 1)   // the first base is cut open where the camera looks in, not at waist height (Models.Room.cs)
        {
            p.Box(w - 0.4f, 0.02f, d - 0.4f, 0, 0.012f, 0, ViewStyle.HullFrame);   // under the deck: a building always has a body
            p.PortWalls(w, d, KitParts.Layers.Roof, corner: 0.5f);   // its hatches, with the roof on
            p.CommandHull(w, d, h, 1);
            p.Cut = FirstBase(p, w, d, h);
            return;
        }
        HubInterior(p, w, d, decks: tier >= 2);
        p.Layer = KitParts.Layers.Inside;
        if (tier >= 2 && !tall) p.OpsConsoles(w, d, tier);
        RecyclerRacksLook(p, w, d);   // the base's water recycler and brine tray (asset pass 10, Models.Water.cs)
        CdraRackLook(p, w, d);   // the base's CO2 scrubber, an ISS CDRA-style rack (night lighting pass, Models.Cdra.cs)
        p.Layer = KitParts.Layers.Body;
        if (tier >= 2 && !tall) p.RegolithBerm(w, d, rows: tier);
        p.CommandHull(w, d, h, tier);
        // one looks into the lowest deck: the ones over it are away with the roofs, and its own ceiling is where it would be cut
        float top = Mathf.Max(h, 3.4f), deck = top / Math.Max(1, (int)Mathf.Round(top / 3.25f));
        CutOpen(p, new CutSpec(Mathf.Max(w, d) / 2 + 0.02f, Mathf.Min(w, d) / 2 + 0.02f, 0.5f, deck - 0.22f, deck, 0.12f) { Into = 0.18f, OneDeck = true }, (on, _) => HubDress(on, w, d));
    }

    private sealed partial class KitParts
    {
        /// <summary>Mission control: a long white box with its corners cut off and a glazed brow leaning out over the yard like a control tower's. Every deck
        /// added stands a step back on the one below, with a walkway and its rail round the step, so a base that has grown looks it.</summary>
        public void CommandHull(float w, float d, float h, int tier)
        {
            var k = ViewStyle.Kit;
            var cmd = ViewStyle.Command;
            Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand, steel = k.Steel;
            float length = Mathf.Max(w, d), across = Mathf.Min(w, d), top = Mathf.Max(h, 3.4f);
            int decks = Math.Max(1, (int)Mathf.Round(top / 3.25f));
            const float step = 0.46f, cut = 0.5f, brow = 0.62f, lie = 0.50f;
            Turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);   // built along x, turned when the footprint runs north-south
            var keep = Layer;
            Layer = Layers.Roof;
            float hw = length / 2 + 0.02f, hd = across / 2 + 0.02f, y = 0, tall = top / decks;
            Mesh(CutBox((hw + 0.05f, hd + 0.05f, cut, 0f), (hw + 0.05f, hd + 0.05f, cut, 0.18f), (hw, hd, cut, 0.22f)), Transform3D.Identity, f);
            for (int deck = 0; deck < decks; deck++)
            {
                bool first = deck == 0, last = deck == decks - 1;
                float up = y + tall, knee = up - (last ? brow : 0.22f), foot = first ? 0.18f : y;
                // the box: a thin lip at a lower deck's top, the leaning brow on the last one
                Mesh(CutBox((hw, hd, cut, foot), (hw, hd, cut, knee), last ? (hw - lie, hd - lie, cut * 0.7f, up) : (hw - 0.12f, hd - 0.12f, cut, up)), Transform3D.Identity, white);
                Mesh(CutBox((hw + 0.03f, hd + 0.03f, cut, knee - 0.09f), (hw + 0.03f, hd + 0.03f, cut, knee + 0.01f), (hw - 0.03f, hd - 0.03f, cut, knee + 0.04f)), Transform3D.Identity, f);
                if (first) Mesh(CutBox((hw + 0.018f, hd + 0.018f, cut, 0.70f), (hw + 0.018f, hd + 0.018f, cut, 0.88f), (hw - 0.02f, hd - 0.02f, cut, 0.90f)), Transform3D.Identity, Accent);
                else Mesh(CutBox((hw + 0.03f, hd + 0.03f, cut, y), (hw + 0.03f, hd + 0.03f, cut, y + 0.14f), (hw - 0.02f, hd - 0.02f, cut, y + 0.16f)), Transform3D.Identity, f);
                Wall[] walls = [new(this, 0, hd), new(this, 90, hw), new(this, 180, hd), new(this, 270, hw)];
                float mid = first ? 1.72f : y + tall * 0.52f, low = first ? 0.92f : y + 0.18f;
                for (int i = 0; i < 4; i++)
                {
                    var wall = walls[i];
                    float half = (i % 2 == 0 ? hw : hd) - cut;
                    // ribs with an orange clip at the head, a bay between each two
                    int bays = Math.Max(2, 2 * (int)Mathf.Round(half / 1.75f)); float bay = 2 * half / bays;
                    for (int n = 0; n <= bays; n++)
                    {
                        float x = -half + n * bay;
                        if (Mathf.Abs(x) < 0.8f && first && !Steps) continue;   // the hatch has the middle
                        wall.Box(0.13f, knee - low - 0.06f, 0.10f, x, (knee + low) / 2 - 0.05f, 0.03f, white.Darkened(0.10f));
                        wall.Box(0.15f, 0.20f, 0.05f, x, knee - 0.28f, 0.08f, n % 2 == 0 ? clip : f);
                        wall.Box(0.17f, 0.12f, 0.07f, x, low + 0.05f, 0.07f, f);
                    }
                    for (int n = 0; n < bays; n++)
                    {
                        float x = -half + (n + 0.5f) * bay, wide = Mathf.Min(0.92f, bay - 0.5f);
                        if (Mathf.Abs(x) < 0.95f && first && !Steps) continue;
                        int what = (n * 2 + i * 3 + deck) % 4;
                        if (!last && what < 3 || what == 1) wall.Glass(wide, 0.50f, x, mid + 0.10f);
                        else if (what == 0) { wall.Grille(wide, 0.66f, x, mid); }
                        else if (what == 2) { wall.Box(wide, 0.86f, 0.05f, x, mid, 0.02f, white.Darkened(0.06f)); wall.Box(0.05f, 0.18f, 0.08f, x + wide * 0.36f, mid, 0.05f, f); wall.Bars(wide * 0.7f, 0.13f, x, mid - 0.62f, 0.02f); }
                        else { wall.Box(0.46f, 0.56f, 0.12f, x, mid, 0.06f, white.Darkened(0.12f)); wall.Box(0.32f, 0.20f, 0.02f, x, mid + 0.10f, 0.13f, new Color(0.12f + 0.07f * n, 0.30f, 0.34f, 0.12f)); wall.Disc(0.04f, 0.04f, x - 0.1f, mid - 0.15f, 0.13f, clip, 10); wall.Disc(0.04f, 0.04f, x + 0.1f, mid - 0.15f, 0.13f, k.Water, 10); wall.Box(0.06f, 0.56f, 0.06f, x, mid - 0.52f, 0.05f, steel); }
                    }
                    if (!last) continue;
                    // the brow: a dark band leaning out of the sun, a row of panes in it
                    float slope = Mathf.Sqrt(lie * lie + brow * brow), lean = Mathf.RadToDeg(Mathf.Atan2(lie, brow)), run = 2 * (half - 0.16f);
                    wall.Box(run, slope * 0.72f, 0.05f, 0, knee + brow * 0.50f, -lie * 0.50f, cmd.Navy, leanDeg: lean);
                    int panes = Math.Max(3, (int)(run / 0.74f)); float pitch = run / panes;
                    for (int n = 0; n < panes; n++)
                        Windows.Add((new BoxMesh { Size = new Vector3(pitch - 0.14f, slope * 0.52f, 0.05f) }, new Transform3D(Turn, Vector3.Zero) * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(i * 90f)), Radial(i * 90f) * (i % 2 == 0 ? hd : hw))
                            * new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(-lean)), new Vector3(-run / 2 + (n + 0.5f) * pitch, knee + brow * 0.50f + 0.012f, -lie * 0.50f + 0.018f)), ViewStyle.KitWindowGlass));
                }
                foreach (float a in Sides)
                    foreach (float b in Sides)
                    {
                        // the cut corners: a jack at the foot, a clip under the lip
                        float yaw = Mathf.RadToDeg(Mathf.Atan2(a, b)); Vector3 o = Radial(yaw), at = new(a * (hw - cut / 2), 0, b * (hd - cut / 2));
                        if (first) { Turned(0.52f, 0.52f, 0.14f, at + o * 0.02f + Vector3.Up * 0.42f, yaw, white.Darkened(0.14f)); Turned(0.40f, 0.18f, 0.17f, at + o * 0.02f + Vector3.Up * 0.32f, yaw, clip); }
                        Turned(0.30f, 0.34f, 0.07f, at + o * 0.02f + Vector3.Up * (knee - 0.34f), yaw, clip);
                        if (tier >= 2 && last) { Turned(0.30f, 0.12f, 0.20f, at + o * 0.06f + Vector3.Up * (knee + 0.02f), yaw, f); Lamps.Add((new BoxMesh { Size = new Vector3(0.24f, 0.05f, 0.14f) }, new Transform3D(Turn, Vector3.Zero) * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)), at + o * 0.10f + Vector3.Up * (knee - 0.05f)), cmd.Flood)); }
                    }
                if (last) break;
                // the walkway on the step, and its rail
                float rw = hw - 0.16f, rd = hd - 0.16f, rc = cut * 0.95f;
                Vector3[] ring = [new(-rw + rc, up, rd), new(rw - rc, up, rd), new(rw, up, rd - rc), new(rw, up, -rd + rc), new(rw - rc, up, -rd), new(-rw + rc, up, -rd), new(-rw, up, -rd + rc), new(-rw, up, rd - rc)];
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p0 = ring[i], p1 = ring[(i + 1) % 8];
                    foreach (float rail in new[] { 0.42f, 0.80f }) Beam(p0 + Vector3.Up * rail, p1 + Vector3.Up * rail, 0.035f, rail > 0.5f ? clip : steel);
                    int posts = Math.Max(1, (int)(p0.DistanceTo(p1) / 1.3f));
                    for (int n = 0; n < posts; n++) { Vector3 at = p0.Lerp(p1, n / (float)posts); Box(0.045f, 0.82f, 0.045f, at.X, up + 0.41f, at.Z, steel); }
                }
                y = up; hw -= step; hd -= step;
            }

            // the roof: the look-out at the west end, the mast and the dish at the east, radiators along the north edge
            float west = -hw + lie, east = hw - lie, north = -hd + lie, south = hd - lie;
            float cupR = tier switch { 1 => 0.86f, 2 => 0.95f, _ => 1.05f };
            Piece(() => Cupola(west + cupR + 0.45f, top, cupR, tier));
            Piece(() => Mast(east - 0.35f, top, north + 0.35f, tier switch { 1 => 3.6f, 2 => 4.6f, _ => 5.6f }));
            if (tier >= 3) Mast(west + 0.3f, top, north + 0.3f, 3.6f);
            float dishR = tier switch { 1 => 0.75f, 2 => 0.90f, _ => 1.05f };
            Piece(() => Dish(east - 0.45f - dishR, top, south - dishR * 0.62f, dishR, tiltDeg: 38f, yawDeg: 20f));
            float radW = 1.25f, from = east - 1.1f;
            for (int i = 0; i < tier; i++) Piece(() => Radiator(from - radW / 2 - i * (radW + 0.2f), top, north + 0.18f, radW));
            // between them: the hatch with its ring, the air unit, a skylight, a pipe in orange joints, the amber lamp that says somebody is on watch
            float hx = west + 2 * cupR + 1.35f;
            Piece(() =>
            {
                Cyl(0.44f, 0.10f, hx, top + 0.05f, 0.35f, f, seg: 20); Cyl(0.36f, 0.14f, hx, top + 0.08f, 0.35f, white, seg: 20); Cyl(0.12f, 0.05f, hx, top + 0.17f, 0.35f, steel, seg: 10); Box(0.40f, 0.03f, 0.04f, hx, top + 0.19f, 0.35f, steel);
                Cyl(0.03f, 0.05f, hx + 0.58f, top + 0.025f, 0.5f, steel, seg: 8); Lamp(0.07f, hx + 0.58f, top + 0.09f, 0.5f, cmd.Ops);
            });
            Piece(() => AirUnit(hx, top, -0.62f, 0.68f));
            Piece(() => Skylight(hx + 1.45f, top, 0.30f, 1.0f, 0.70f));
            Piece(() => Trunk(0.62f, 0.26f, 0.40f, hx + 1.4f, top, south - 0.22f, white.Darkened(0.14f), 2));
            Piece(() =>
            {
                Pipe(0.045f, steel, new Vector3(west + 0.2f, top, south - 0.12f), new Vector3(west + 0.2f, top + 0.12f, south - 0.12f), new Vector3(hx + 0.7f, top + 0.12f, south - 0.12f), new Vector3(hx + 0.7f, top, south - 0.12f));
                for (int i = 0; i < 3; i++) Cyl(0.07f, 0.10f, Mathf.Lerp(west + 0.5f, hx + 0.4f, i / 2f), top + 0.12f, south - 0.12f, clip, new Vector3(0, 0, 90), seg: 10);
            });
            Turn = Basis.Identity;
            Layer = keep;
        }

        private void Cupola(float x, float y, float r, int tier)
        {
            var cmd = ViewStyle.Command;
            Cyl(r, 0.3f, x, y + 0.15f, 0, ViewStyle.HullWhite, new Vector3(0, 22.5f, 0), seg: 8);
            Cyl(r + 0.03f, 0.08f, x, y + 0.3f, 0, cmd.Navy, new Vector3(0, 22.5f, 0), seg: 8);
            float glassH = tier >= 3 ? 0.6f : 0.5f;
            Windows.Add((new CylinderMesh { BottomRadius = r * 0.97f, TopRadius = r * 0.78f, Height = glassH, RadialSegments = 8, Rings = 1 },
                T(x, y + 0.34f + glassH / 2, 0, new Vector3(0, 22.5f, 0)), ViewStyle.Kit.Dark));
            // the mullions between the panes
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.DegToRad(i * 45f);
                float rm = r * 0.875f + 0.02f;
                Box(0.06f, glassH + 0.02f, 0.06f, x + Mathf.Sin(a) * rm, y + 0.34f + glassH / 2, Mathf.Cos(a) * rm, ViewStyle.HullWhite, new Vector3(0, Mathf.RadToDeg(a), 0));
            }
            float lidY = y + 0.34f + glassH;
            Cyl(r * 0.82f, 0.14f, x, lidY + 0.07f, 0, ViewStyle.HullWhite, new Vector3(0, 22.5f, 0), topR: r * 0.6f, seg: 8);
            Windows.Add((new CylinderMesh { BottomRadius = r * 0.32f, TopRadius = r * 0.32f, Height = 0.04f, RadialSegments = 12, Rings = 1 },
                T(x, lidY + 0.15f, 0, default), ViewStyle.Kit.Dark));
        }

        private void Mast(float x, float y, float z, float height)
        {
            var k = ViewStyle.Kit;
            Box(0.4f, 0.25f, 0.4f, x, y + 0.125f, z, k.Dark.Lightened(0.15f));
            Cyl(0.08f, height, x, y + 0.25f + height / 2, z, k.Steel, topR: 0.035f, seg: 6);
            for (int i = 1; i <= 3; i++)
            {
                float ay = y + 0.25f + height * (0.35f + 0.2f * i);
                float arm = 0.7f - 0.15f * i;
                Box(arm, 0.04f, 0.04f, x, ay, z, k.Steel);
                foreach (float s in new[] { -1f, 1f }) Cyl(0.015f, 0.5f, x + s * arm / 2, ay + 0.25f, z, k.Pale, seg: 4);
            }
            Lamp(0.09f, x, y + 0.3f + height, z, ViewStyle.Command.Beacon);
        }

        private void Dish(float x, float y, float z, float r, float tiltDeg, float yawDeg)
        {
            var k = ViewStyle.Kit;
            float postH = 0.45f + r * 0.6f;
            Cyl(r * 0.28f, 0.15f, x, y + 0.075f, z, k.Dark.Lightened(0.15f), seg: 10);
            Cyl(0.06f + r * 0.05f, postH, x, y + postH / 2, z, k.Steel, seg: 8);
            var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(180f + tiltDeg), Mathf.DegToRad(yawDeg), 0));   // a dome turned over is a bowl; tilt it toward +z
            var centre = new Vector3(x, y + postH + r * 0.15f, z);
            Put(new SphereMesh { Radius = r, Height = r * 0.55f, IsHemisphere = true, RadialSegments = 20, Rings = 4 },
                new Transform3D(Turn * basis, Turn * centre), ViewStyle.Kit.Pale.Lightened(0.3f));
            var axis = basis * Vector3.Down;   // the bowl's opening faces along -y turned
            var feed = centre + axis * (r * 0.7f);
            Put(new CylinderMesh { TopRadius = 0.015f, BottomRadius = 0.015f, Height = r * 0.7f, RadialSegments = 4, Rings = 1 },
                new Transform3D(Turn * basis, Turn * (centre + axis * (r * 0.35f))), k.Steel);
            Put(new SphereMesh { Radius = 0.04f + r * 0.04f, Height = 0.08f + r * 0.08f, RadialSegments = 8, Rings = 4 }, new Transform3D(Turn, Turn * feed), k.Dark);
        }

        private void Radiator(float x, float y, float z, float width)
        {
            var k = ViewStyle.Kit;
            const float panelH = 1.15f;
            foreach (float e in new[] { -1f, 1f }) Box(0.06f, 0.35f, 0.06f, x + e * (width / 2 - 0.1f), y + 0.175f, z, k.Dark);
            Box(width, 0.08f, 0.1f, x, y + 0.35f, z, k.Dark.Lightened(0.1f));
            Box(width, panelH, 0.04f, x, y + 0.39f + panelH / 2, z, ViewStyle.Command.Radiator);
            Box(width + 0.06f, 0.05f, 0.07f, x, y + 0.39f + panelH, z, ViewStyle.Kit.Dark.Lightened(0.1f));
            for (float rx = -width / 2 + 0.2f; rx < width / 2 - 0.1f; rx += 0.25f)
                Box(0.03f, panelH, 0.05f, x + rx, y + 0.39f + panelH / 2, z, ViewStyle.Command.Radiator.Darkened(0.12f));
        }

        public void RegolithBerm(float w, float d, int rows)
        {
            var bag = HullLook.Dull(ViewStyle.Command.Regolith);
            const float bagL = 0.95f, gapM = 0.05f, doorGap = KitDoorM + 0.7f;
            for (int row = 0; row < rows; row++)
            {
                float rowH = 0.34f - row * 0.04f, rowY = row == 0 ? rowH / 2 : 0.34f * row - 0.04f * (row * (row - 1) / 2f) + rowH / 2;
                float depth = 0.5f - row * 0.1f, out_ = depth / 2 + 0.02f;
                var tone = bag.Lerp(HullLook.Dull(ViewStyle.Command.Regolith.Lightened(0.1f)), row * 0.35f);
                foreach (var (len, alongX, across) in new[] { (w, true, -d / 2 - out_), (w, true, d / 2 + out_), (d, false, -w / 2 - out_), (d, false, w / 2 + out_) })
                {
                    float shift = row % 2 == 0 ? 0 : bagL / 2;   // the rows staggered, as stacked bags are
                    for (float a = -len / 2 - 0.25f + shift; a < len / 2 + 0.25f; a += bagL + gapM)
                    {
                        float from = Mathf.Max(a, -len / 2 - depth), to = Mathf.Min(a + bagL, len / 2 + depth);
                        if (to - from < 0.25f) continue;
                        // leave the door clear
                        if (to > -doorGap / 2 && from < doorGap / 2)
                        {
                            if (from < -doorGap / 2) to = -doorGap / 2; else if (to > doorGap / 2) from = doorGap / 2; else continue;
                            if (to - from < 0.25f) continue;
                        }
                        float mid = (from + to) / 2, l = to - from - 0.02f;
                        if (alongX) Box(l, rowH, depth, mid, rowY, across, tone);
                        else Box(depth, rowH, l, across, rowY, mid, tone);
                    }
                }
            }
        }

        public void OpsConsoles(float w, float d, int tier)
        {
            var c = ViewStyle.Inside;
            float x = w / 2 - KitWallT - 0.35f, y = KitFloorM;
            int per = tier >= 3 ? 2 : 1;
            float span = (d / 2 - KitWallT - KitDoorM / 2 - 0.4f) / per;
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < per; i++)
                {
                    float z = s * (KitDoorM / 2 + 0.3f + span * (i + 0.5f));
                    Box(0.6f, 0.75f, span - 0.15f, x, y + 0.375f, z, c.Desk.Darkened(0.1f));
                    Box(0.05f, 0.42f, span - 0.35f, x + 0.22f, y + 1.05f, z, c.Screen);
                }
        }
    }

    // ---- the racks inside (old Models.Cdra.cs and Models.Water.cs: only the static looks; their lamps were per-state meshes, not carried)

    private static readonly Color WaterRack = new(0.80f, 0.81f, 0.80f);

    private const float CdraW = 1.0f, CdraH = 1.9f, CdraD = 0.62f;

    private static Vector3 CdraRack(float w, float d) => new(-w / 2 + KitWallT + 0.6f + CdraW / 2 + 0.05f, KitFloorM, d / 2 - KitWallT - CdraD / 2 - 0.02f);

    private static void CdraRackLook(KitParts p, float w, float d)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        var r = CdraRack(w, d);
        float front = r.Z - CdraD / 2;   // the rack's open face looks north, into the room
        // the frame: two posts, a back panel, a top and a foot; open in front so the beds show
        p.Box(CdraW, CdraH, 0.04f, r.X, r.Y + CdraH / 2, r.Z + CdraD / 2 - 0.02f, WaterRack);
        foreach (float f in new[] { -1f, 1f }) p.Box(0.05f, CdraH, CdraD, r.X + f * (CdraW / 2 - 0.025f), r.Y + CdraH / 2, r.Z, WaterRack.Darkened(0.08f));
        p.Box(CdraW - 0.10f, 0.08f, CdraD, r.X, r.Y + 0.04f, r.Z, k.Dark);   // between the posts
        p.Box(CdraW + 0.02f, 0.05f, CdraD + 0.02f, r.X, r.Y + CdraH - 0.015f, r.Z, p.Accent);
        p.Box(CdraW - 0.05f, 0.02f, CdraD - 0.05f, r.X, r.Y + CdraH + 0.012f, r.Z, FitDark);
        for (int i = 0; i < 5; i++) p.Box(0.36f, 0.02f, 0.03f, r.X + 0.22f, r.Y + CdraH + 0.028f, r.Z - 0.16f + i * 0.08f, FitGrey);
        // the four beds standing in two pairs: desiccant (silver) outside, CO2 sorbent (gold heater foil) inside
        float bedY = r.Y + 0.15f + 0.45f, bedZ = r.Z - 0.04f;
        foreach (var (x, gold) in new[] { (-0.36f, false), (-0.13f, true), (0.13f, true), (0.36f, false) })
        {
            p.Cyl(0.095f, 0.9f, r.X + x, bedY, bedZ, gold ? s.Gold : s.Shell, seg: 14);
            p.Cyl(0.1f, 0.05f, r.X + x, bedY + 0.45f, bedZ, s.Steel, seg: 14);   // the bed's head flange
            p.Cyl(0.1f, 0.05f, r.X + x, bedY - 0.45f, bedZ, s.Steel, seg: 14);
        }
        // the selector valves between the beds' heads, and the manifold across them
        p.Box(CdraW - 0.16f, 0.06f, 0.08f, r.X, bedY + 0.55f, bedZ, s.Steel);
        foreach (float x in new[] { -0.25f, 0f, 0.25f }) p.Cyl(0.05f, 0.1f, r.X + x, bedY + 0.62f, bedZ, k.Dark, seg: 10);
        // the blower and its precooler on the top shelf, the duct back into the cabin through the top
        p.Box(CdraW - 0.1f, 0.04f, CdraD - 0.06f, r.X, r.Y + 1.3f, r.Z, k.Steel);
        p.Cyl(0.16f, 0.22f, r.X - 0.22f, r.Y + 1.48f, r.Z - 0.02f, s.Machine, new Vector3(90, 0, 0), seg: 16);   // the blower drum, axis toward the room
        p.Box(0.36f, 0.3f, 0.36f, r.X + 0.2f, r.Y + 1.47f, r.Z, s.Filter);   // the precooler with its fins
        for (int i = 0; i < 4; i++) p.Box(0.37f, 0.015f, 0.01f, r.X + 0.2f, r.Y + 1.36f + 0.07f * i, front + 0.12f, k.Dark);
        p.Cyl(0.08f, 0.3f, r.X - 0.22f, r.Y + CdraH - 0.05f, r.Z + 0.05f, s.Steel, seg: 12);   // the duct up through the rack's top
        // the air-save pump at the foot, and the controller panel on the right post
        p.Box(0.3f, 0.18f, 0.3f, r.X + 0.28f, r.Y + 0.17f, r.Z + 0.05f, s.Machine);
        p.Box(0.02f, 0.3f, 0.2f, r.X + CdraW / 2 - 0.05f, r.Y + 1.0f, front + 0.12f, k.Dark);
    }

    private static (Vector3 North, Vector3 South) RecyclerRacks(float w, float d)
    {
        float x = -w / 2 + KitWallT + 0.32f;
        return (new Vector3(x, KitFloorM, -(KitDoorM / 2 + 0.68f)), new Vector3(x, KitFloorM, KitDoorM / 2 + 0.68f));
    }

    private const float RackW = 1.0f, RackH = 1.9f, RackD = 0.6f;

    private static void RecyclerRacksLook(KitParts p, float w, float d)
    {
        var (north, south) = RecyclerRacks(w, d);
        RecyclerRackLook(p, north, true);
        RecyclerRackLook(p, south, false);
    }

    /// <summary>One of the two: the first cleans the water, the second boils down what is left and has the brine tray.</summary>
    private static void RecyclerRackLook(KitParts p, Vector3 r, bool first)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        p.Box(RackD, RackH, RackW, r.X, r.Y + RackH / 2, r.Z, WaterRack);
        for (int i = 1; i < 4; i++) p.Box(RackD + 0.01f, 0.025f, RackW - 0.08f, r.X, r.Y + RackH * i / 4, r.Z, k.Dark.Lightened(0.2f));   // the drawers' seams
        // the top: a dark plate with a rim in the category's colour, a fan, the pipes that go on through the roof
        p.Box(RackD + 0.02f, 0.05f, RackW + 0.02f, r.X, r.Y + RackH - 0.015f, r.Z, p.Accent);
        p.Box(RackD - 0.05f, 0.02f, RackW - 0.05f, r.X, r.Y + RackH + 0.012f, r.Z, FitDark);
        p.Cyl(Mathf.Min(RackD, RackW) * 0.27f, 0.03f, r.X, r.Y + RackH + 0.03f, r.Z + RackW * 0.2f, FitGrey, seg: 16);
        p.Cyl(Mathf.Min(RackD, RackW) * 0.22f, 0.012f, r.X, r.Y + RackH + 0.05f, r.Z + RackW * 0.2f, FitDark, seg: 16);
        for (int i = 0; i < 3; i++) p.Box(Mathf.Min(RackD, RackW) * 0.5f, 0.014f, 0.02f, r.X, r.Y + RackH + 0.055f, r.Z + RackW * 0.2f, FitSteel, new Vector3(0, i * 60, 0));
        foreach (float x in new[] { -0.12f, 0.02f, 0.14f }) p.Cyl(0.035f, 0.16f, r.X + x, r.Y + RackH + 0.07f, r.Z - RackW * 0.3f, x > 0.1f ? FitOrange : FitSteel, seg: 8);
        p.Box(0.012f, 0.16f, 0.24f, r.X + RackD / 2 + 0.008f, r.Y + RackH - 0.22f, r.Z + 0.12f, FitScreen);
        // WRS 1: the multifiltration beds behind a window; WRS 2: the distiller drum lying in its upper bay
        if (first)
        {
            p.Box(0.02f, 0.5f, 0.6f, r.X + RackD / 2 + 0.005f, r.Y + 1.15f, r.Z, k.Glass.Darkened(0.4f));
            foreach (float z in new[] { -0.18f, 0f, 0.18f }) p.Cyl(0.06f, 0.42f, r.X + RackD / 2 - 0.05f, r.Y + 1.15f, r.Z + z, s.Shell, seg: 10);
            return;
        }
        p.Cyl(0.2f, 0.55f, r.X + RackD / 2 - 0.12f, r.Y + 1.25f, r.Z, s.Shell, new Vector3(90, 0, 0), seg: 16);
        // the brine tray: a shallow drawer pulled out of WRS 2's foot, on its runners
        p.Box(0.55f, 0.12f, 0.75f, r.X + RackD / 2 + 0.2f, r.Y + 0.22f, r.Z, k.Steel);
        p.Box(0.5f, 0.02f, 0.7f, r.X + RackD / 2 + 0.2f, r.Y + 0.17f, r.Z, k.Dark);
    }

}
