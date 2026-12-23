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
    private static int BaseTier(float w, float d) => w * d >= 120f ? 3 : w * d >= 70f ? 2 : 1;

    /// <summary>The base with a second and a third deck on the same ground (12-22): the tier comes with the look, not from the footprint.</summary>
    private static void CommandHub2(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, 2);
    private static void CommandHub3(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, 3);
    private static void CommandHub(KitParts p, float w, float d, float h) => CommandHub(p, w, d, h, BaseTier(w, d));

    private static void CommandHub(KitParts p, float w, float d, float h, int tier)
    {
        bool tall = tier > BaseTier(w, d);
        HubInterior(p, w, d, decks: tier >= 2);
        p.Layer = KitParts.Layers.Inside;
        if (tier >= 2 && !tall) p.OpsConsoles(w, d, tier);
        RecyclerRacksLook(p, w, d);   // the base's water recycler and brine tray (asset pass 10, Models.Water.cs)
        CdraRackLook(p, w, d);   // the base's CO2 scrubber, an ISS CDRA-style rack (night lighting pass, Models.Cdra.cs)
        p.Layer = KitParts.Layers.Body;
        if (tier >= 2 && !tall) p.RegolithBerm(w, d, rows: tier);
        p.CommandHull(w, d, h, tier);
    }

    private sealed partial class KitParts
    {
        public void CommandHull(float w, float d, float h, int tier)
        {
            var k = ViewStyle.Kit;
            var cmd = ViewStyle.Command;
            float length = Mathf.Max(w, d), across = Mathf.Min(w, d);
            float y0 = KitWallM + 0.08f, top = Mathf.Max(h, tier switch { 1 => 3.4f, 2 => 3.6f, _ => 3.7f });
            const float fillet = 0.55f;
            Turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);   // built along x, turned when the footprint runs north-south
            var hullWhite = ViewStyle.HullWhite;
            var keep = Layer;
            Layer = Layers.Roof;
            var (profile, normals) = HullProfile(across, y0, top, fillet);
            Roof.Add((Extrude(profile, normals, length, 0f), new Transform3D(Turn, Vector3.Zero), hullWhite));
            int ribs = Math.Max(2, (int)Mathf.Round(length / 2.0f));
            for (int i = 0; i <= ribs; i++)
            {
                float x = -length / 2 + 0.07f + (length - 0.14f) * i / ribs;
                Roof.Add((Extrude(profile, normals, 0.1f, 0.03f), new Transform3D(Turn, Turn * new Vector3(x, 0, 0)), hullWhite.Darkened(0.1f)));
            }
            // the orange bands near each end, the same safety orange as every hull (target art)
            float bandX = length / 2 - 0.75f;
            foreach (float side in new[] { -1f, 1f })
                Roof.Add((Extrude(profile, normals, 0.5f, 0.05f), new Transform3D(Turn, Turn * new Vector3(side * bandX, 0, 0)), ViewStyle.HullBand));
            // the navy ops band round the shoulder on both long sides and both ends, and its ribbon of windows (the shared glass, lit at night)
            float bandY = top - fillet - 0.28f, bandH = 0.5f, sideZ = across / 2 + 0.03f, endX = length / 2 + 0.03f;
            float run = 2 * bandX - 0.5f - 0.2f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(run, bandH, 0.04f, 0, bandY, s * sideZ, cmd.Navy);
                Box(0.04f, bandH, across - 2 * fillet - 0.2f, s * endX, bandY, 0, cmd.Navy);
            }
            float pitch = tier == 1 ? 0.75f : 0.7f;
            for (float x = -run / 2 + 0.4f; x <= run / 2 - 0.35f; x += pitch)
                if (Mathf.Abs(x) > 0.55f)   // clear of the port collar
                foreach (float s in new[] { -1f, 1f })
                    Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.04f) }, T(x, bandY, s * (sideZ + 0.025f), default), k.Dark));
            for (float z = -(across / 2 - fillet - 0.5f); z <= across / 2 - fillet - 0.45f; z += pitch)
                if (Mathf.Abs(z) > 0.55f)
                foreach (float s in new[] { -1f, 1f })
                    Windows.Add((new BoxMesh { Size = new Vector3(0.04f, 0.3f, 0.5f) }, T(s * (endX + 0.025f), bandY, z, default), k.Dark));

            // the decks under the top one, each with a band and its own row of windows
            for (int deck = 1; bandY - deck * 3.1f > y0 + 0.8f; deck++)
            {
                float y = bandY - deck * 3.1f;
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(run, 0.12f, 0.06f, 0, y + 0.55f, s * sideZ, ViewStyle.HullBand);
                    for (float x = -run / 2 + 0.4f; x <= run / 2 - 0.35f; x += pitch * 2)
                        if (Mathf.Abs(x) > 0.9f) Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.42f, 0.05f) }, T(x, y, s * (sideZ + 0.02f), default), k.Dark));
                }
            }

            // the roof: the flat top between the fillets, so the kit stands on it
            float roofY = top, west = -length / 2, east = length / 2, north = -across / 2, south = across / 2;
            // T3: the raised ops deck in the middle, windows all round, its own orange cap band; the cupola stands on it
            float deckEast = 0;
            float cupX = west + 0.8f + (tier switch { 1 => 0.8f, 2 => 1.0f, _ => 0f }), cupY = roofY, cupR = tier switch { 1 => 0.8f, 2 => 1.0f, _ => 1.3f };
            if (tier >= 3)
            {
                float deckL = length * 0.42f, deckA = across - 2 * fillet - 0.5f, deckH = 1.1f, deckX = -length * 0.12f;
                Box(deckL, deckH, deckA, deckX, roofY + deckH / 2, 0, hullWhite);
                foreach (float s in new[] { -1f, 1f })   // the orange rim round the deck's top
                {
                    Box(deckL + 0.1f, 0.12f, 0.2f, deckX, roofY + deckH + 0.06f, s * (deckA / 2 - 0.05f), ViewStyle.HullBand);
                    Box(0.2f, 0.12f, deckA - 0.3f, deckX + s * (deckL / 2 - 0.05f), roofY + deckH + 0.06f, 0, ViewStyle.HullBand);
                }
                Box(deckL + 0.02f, 0.42f, deckA + 0.02f, deckX, roofY + deckH * 0.55f, 0, cmd.Navy);
                for (float x = deckX - deckL / 2 + 0.45f; x <= deckX + deckL / 2 - 0.4f; x += 0.65f)
                    foreach (float s in new[] { -1f, 1f })
                        Windows.Add((new BoxMesh { Size = new Vector3(0.48f, 0.3f, 0.04f) }, T(x, roofY + deckH * 0.55f, s * (deckA / 2 + 0.03f), default), k.Dark));
                for (float z = -deckA / 2 + 0.45f; z <= deckA / 2 - 0.4f; z += 0.65f)
                    foreach (float s in new[] { -1f, 1f })
                        Windows.Add((new BoxMesh { Size = new Vector3(0.04f, 0.3f, 0.48f) }, T(deckX + s * (deckL / 2 + 0.03f), roofY + deckH * 0.55f, z, default), k.Dark));
                (cupX, cupY) = (deckX, roofY + deckH + 0.12f);
                deckEast = deckX + deckL / 2;
                foreach (float s in new[] { -1f, 1f })
                    foreach (float e in new[] { -1f, 1f })
                        LampBox(0.16f, 0.1f, 0.16f, deckX + e * (deckL / 2 - 0.1f), roofY + deckH + 0.2f, s * (deckA / 2 - 0.1f), cmd.Flood);
            }
            Cupola(cupX, cupY, cupR, tier);

            // the comms mast at the east end on the north side (behind the hull from the default camera), its beacon red
            float mastH = tier switch { 1 => 3.6f, 2 => 4.8f, _ => 6.0f };
            Mast(east - 0.8f, roofY, north + fillet + 0.35f, mastH);
            if (tier >= 3) Mast(west + 0.9f, roofY, north + fillet + 0.35f, mastH * 0.7f);
            // the dish: on the south side of the roof, its bowl turned up to the sky and toward the camera
            float dishR = tier switch { 1 => 0.7f, 2 => 1.05f, _ => 1.45f };
            Dish(east - 1.0f - dishR, roofY, south - fillet - dishR * 0.75f, dishR, tiltDeg: 38f, yawDeg: 20f);
            if (tier >= 3) Dish(east - 1.2f, roofY, north + fillet + 1.6f, 0.55f, tiltDeg: 50f, yawDeg: -30f);
            // radiators: white panels standing on the north edge of the roof, along the hull
            float radW = tier >= 3 ? 1.2f : 1.3f;
            for (int i = 0; i < tier; i++)
                Radiator(tier >= 3 ? deckEast + 0.4f + radW / 2 + i * (radW + 0.25f) : east - 2.3f - radW / 2 - i * (radW + 0.25f), roofY, north + fillet + 0.2f, radW);
            // floodlights at the hull's top corners (T2 on), and a small amber ops lamp by the hatch
            if (tier >= 2)
                foreach (float s in new[] { -1f, 1f })
                    foreach (float e in new[] { -1f, 1f })
                    {
                        Box(0.08f, 0.3f, 0.08f, e * (length / 2 - 0.35f), roofY + 0.15f, s * (across / 2 - fillet - 0.1f), k.Dark);
                        LampBox(0.22f, 0.12f, 0.14f, e * (length / 2 - 0.35f), roofY + 0.33f, s * (across / 2 - fillet - 0.1f), cmd.Flood);
                    }
            // the roof hatch
            float hatchX = tier >= 3 ? east - 2.6f : (cupX + east) / 2 - 0.4f;
            Cyl(0.42f, 0.1f, hatchX, roofY + 0.05f, 0.2f, k.Steel, seg: 16);
            Cyl(0.3f, 0.12f, hatchX, roofY + 0.1f, 0.2f, k.Dark.Lightened(0.2f), seg: 16);
            Lamp(0.07f, hatchX + 0.5f, roofY + 0.07f, 0.2f, cmd.Ops);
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
        p.Box(CdraW, 0.08f, CdraD, r.X, r.Y + 0.04f, r.Z, k.Dark);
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
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        var (north, south) = RecyclerRacks(w, d);
        foreach (var r in new[] { north, south })
        {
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
        }
        // WRS 1: the multifiltration beds behind a window; WRS 2: the distiller drum lying in its upper bay
        p.Box(0.02f, 0.5f, 0.6f, north.X + RackD / 2 + 0.005f, north.Y + 1.15f, north.Z, k.Glass.Darkened(0.4f));
        foreach (float z in new[] { -0.18f, 0f, 0.18f }) p.Cyl(0.06f, 0.42f, north.X + RackD / 2 - 0.05f, north.Y + 1.15f, north.Z + z, s.Shell, seg: 10);
        p.Cyl(0.2f, 0.55f, south.X + RackD / 2 - 0.12f, south.Y + 1.25f, south.Z, s.Shell, new Vector3(90, 0, 0), seg: 16);
        // the brine tray: a shallow drawer pulled out of WRS 2's foot, on its runners
        p.Box(0.55f, 0.12f, 0.75f, south.X + RackD / 2 + 0.2f, south.Y + 0.22f, south.Z, k.Steel);
        p.Box(0.5f, 0.02f, 0.7f, south.X + RackD / 2 + 0.2f, south.Y + 0.17f, south.Z, k.Dark);
    }

}
