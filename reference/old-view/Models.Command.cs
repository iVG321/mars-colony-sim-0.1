namespace MarsColony.Game.View;

/// The colony base (asset pass 1, Ivo 2026-12-06: "it reads as a low tent; it must read as mission command and control, the hub of the colony").
public static partial class Models
{
    private static int BaseTier(float w, float d) => w * d >= 120f ? 3 : w * d >= 70f ? 2 : 1;

    private static void CommandHub(KitParts p, float w, float d, float h)
    {
        int tier = BaseTier(w, d);
        HubInterior(p, w, d);
        p.Layer = KitParts.Layers.Inside;
        if (tier >= 2) p.OpsConsoles(w, d, tier);
        RecyclerRacksLook(p, w, d);   // the base's water recycler and brine tray (asset pass 10, Models.Water.cs)
        CdraRackLook(p, w, d);   // the base's CO2 scrubber, an ISS CDRA-style rack (night lighting pass, Models.Cdra.cs)
        p.Layer = KitParts.Layers.Body;
        if (tier >= 2) p.RegolithBerm(w, d, rows: tier);
        p.CommandHull(w, d, h, tier);
    }

    private sealed partial class KitParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Lamps = new();   // beacons and floodlights: one unshaded material, with the roof

        public void Lamp(float r, float x, float y, float z, Color c) =>
            Lamps.Add((new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 8, Rings = 4 }, T(x, y, z, default), c));

        public void LampBox(float sx, float sy, float sz, float x, float y, float z, Color c, Vector3 rotDeg = default) =>
            Lamps.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, T(x, y, z, rotDeg), c));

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
}
