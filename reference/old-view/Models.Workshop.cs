namespace MarsColony.Game.View;

/// The workshop (asset pass 4, Ivo 2026-12-06: the first thing a player builds still wore the old pale cylinder).
public static partial class Models
{
    private const float ShopTop = 2.9f, ShopFillet = 0.32f, ShopDoorX = -1.2f, ShopDoorW = 1.05f, ShopDoorH = 1.95f;

    private static readonly Dictionary<(int, int), ArrayMesh> ShopLights = new();

    public static ArrayMesh WorkshopLight(int tier, int state)
    {
        tier = Math.Clamp(tier, 1, 3);
        state = Math.Clamp(state, 0, 3);
        if (ShopLights.TryGetValue((tier, state), out var mesh)) return mesh;
        var shop = ViewStyle.Shop;
        var colour = shop.Light[state == 3 ? 1 : state];
        const float half = 1.5f;
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            (new SphereMesh { Radius = 0.12f, Height = 0.17f, IsHemisphere = true, RadialSegments = 10, Rings = 3 }, At(ShopDoorX + 0.55f, ShopTop + 0.12f, half - 0.3f), colour),
            (new BoxMesh { Size = new Vector3(0.5f, 0.07f, 0.06f) }, At(ShopDoorX, ShopDoorH + 0.42f, half + 0.13f), colour),
        };
        if (state == 3) parts.Add((new BoxMesh { Size = new Vector3(0.46f, 0.26f, 0.02f) }, At(1.25f, 2.1f, half + 0.075f), shop.Weld));
        return ShopLights[(tier, state)] = MeshMerge.Build(parts);
    }

    private static void WorkshopShop(KitParts p, float w, float d, float h)
    {
        float length = Mathf.Max(w, d), across = Mathf.Min(w, d);
        p.Turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        p.Layer = KitParts.Layers.Body;
        p.PortRoom(length, across, FloorOf(p.Accent));
        p.ShopInside(length, across, p.Tier);
        p.Layer = KitParts.Layers.Body;
        if (p.Tier >= 2) p.Paving(length, across, rows: 2);
        if (p.Tier >= 3) p.PrintedBerm(length, across);
        p.ShopYard(length, across, p.Tier);
        p.Layer = KitParts.Layers.Roof;
        p.ShopHull(length, across, p.Tier);
        p.Layer = KitParts.Layers.Body;
        p.Turn = Basis.Identity;
    }

    private sealed partial class KitParts
    {
        public void ShopHull(float length, float across, int tier)
        {
            var k = ViewStyle.Kit;
            var shop = ViewStyle.Shop;
            float y0 = KitWallM + 0.08f, top = ShopTop, half = across / 2, end = length / 2;
            var (profile, normals) = HullProfile(across, y0, top, ShopFillet);
            var hull = HullLook.Dull(shop.Hull);
            Roof.Add((Extrude(profile, normals, length, 0f), new Transform3D(Turn, Vector3.Zero), hull));
            // the corrugation: close proud ribs, a shade under the hull; heavier frames at the ends
            int ribs = (int)(length / 0.36f);
            for (int i = 0; i <= ribs; i++)
            {
                float x = -end + 0.05f + (length - 0.1f) * i / ribs;
                bool frame = i == 0 || i == ribs;
                Roof.Add((Extrude(profile, normals, frame ? 0.12f : 0.05f, frame ? 0.04f : 0.018f), new Transform3D(Turn, Turn * new Vector3(x, 0, 0)), frame ? shop.Hull.Darkened(0.2f) : shop.Hull.Darkened(0.08f)));
            }
            // the rust fascia of the category along both shoulders (it keeps its colour), a dark line under it
            foreach (float s in new[] { -1f, 1f })
            {
                Box(length - 0.3f, 0.3f, 0.04f, 0, top - ShopFillet - 0.22f, s * (half + 0.03f), Accent);
                Box(length - 0.3f, 0.04f, 0.045f, 0, top - ShopFillet - 0.39f, s * (half + 0.03f), k.Dark);
            }
            // the cargo hatch, toward the camera, west of the south port: chevron posts, the shutter's slats, the roll box, a kick plate
            float doorY0 = 0.12f, z = half + 0.05f;
            Box(ShopDoorW + 0.3f, 0.26f, 0.2f, ShopDoorX, doorY0 + ShopDoorH + 0.12f, half + 0.08f, k.Dark.Lightened(0.12f));   // the roll box
            int slats = 14;
            for (int i = 0; i < slats; i++)
            {
                float sy = doorY0 + (ShopDoorH - 0.05f) * (i + 0.5f) / slats;
                Box(ShopDoorW, ShopDoorH / slats - 0.015f, 0.04f, ShopDoorX, sy, z, i % 2 == 0 ? shop.Slat : shop.Slat.Darkened(0.1f));
            }
            Box(ShopDoorW, 0.16f, 0.05f, ShopDoorX, doorY0 + 0.08f, z + 0.005f, k.Dark);   // the kick plate
            foreach (float s in new[] { -1f, 1f })
            {
                float px = ShopDoorX + s * (ShopDoorW / 2 + 0.08f);
                Box(0.14f, ShopDoorH + 0.1f, 0.12f, px, doorY0 + ShopDoorH / 2, half + 0.06f, k.Dark);
                for (int i = 0; i < 8; i++)   // hazard chevrons up each post
                    Box(0.15f, 0.1f, 0.13f, px, doorY0 + 0.15f + i * 0.24f, half + 0.065f, ViewStyle.Lock.Hazard, new Vector3(0, 0, s * 35f));
            }
            // the windows: a pair on the south side east of the port, one on the north side, a slot in each end
            Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.04f) }, T(1.25f, 2.1f, half + 0.05f, default), k.Dark));
            Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.04f) }, T(-1.25f, 2.1f, -half - 0.05f, default), k.Dark));
            Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.04f) }, T(1.25f, 2.1f, -half - 0.05f, default), k.Dark));
            // the roof: floodlights at the south corners, aimed down at the yard
            foreach (float e in new[] { -1f, 1f })
            {
                float fx = e * (end - 0.35f);
                Box(0.07f, 0.35f, 0.07f, fx, top + 0.17f, half - ShopFillet, k.Dark);
                Box(0.07f, 0.07f, 0.35f, fx, top + 0.33f, half - ShopFillet + 0.15f, k.Dark);
                LampBox(0.3f, 0.1f, 0.18f, fx, top + 0.3f, half - ShopFillet + 0.33f, ViewStyle.Command.Flood, new Vector3(-30, 0, 0));
            }
            // the beacon's base (the dome is the instance's node: WorkshopLight), by the hatch
            Cyl(0.13f, 0.08f, ShopDoorX + 0.55f, top + 0.04f, half - 0.3f, k.Dark, seg: 10);
            // the fume stack on the north-east of the roof: a pipe with a rust band and a rain cap; T2 on a taller one with a scrubber box
            float stackH = tier >= 2 ? 1.5f : 1.1f;
            if (tier >= 2) Box(0.5f, 0.4f, 0.5f, end - 0.7f, top + 0.2f, -0.55f, k.Steel);
            Cyl(0.13f, stackH, end - 0.7f, top + stackH / 2, -0.55f, k.Steel, seg: 12);
            Cyl(0.14f, 0.16f, end - 0.7f, top + stackH * 0.7f, -0.55f, Accent, seg: 12);
            Cyl(0.06f, 0.18f, end - 0.7f, top + stackH + 0.12f, -0.55f, k.Dark, topR: 0.26f, seg: 12);
            // the radiator(s) on the north edge (the work heat: a welder or a printer is kilowatts)
            Radiator(-0.35f, top, -half + ShopFillet + 0.15f, 1.3f);
            if (tier >= 2) Radiator(-1.75f + 0.1f, top, -half + ShopFillet + 0.15f, 0.9f);
            // a roof vent grille by the beacon
            Box(0.55f, 0.18f, 0.4f, 0.55f, top + 0.09f, 0.35f, k.Steel.Darkened(0.1f));
            for (int i = 0; i < 4; i++) Box(0.04f, 0.04f, 0.38f, 0.38f + i * 0.11f, top + 0.19f, 0.35f, k.Dark);
            switch (tier)
            {
                case 1: JibCrane(half, top); break;
                case 2: BridgeCrane(length, across, top); break;
                default: PrinterGantry(length, across, top); break;
            }
        }

        private void JibCrane(float half, float top)
        {
            var k = ViewStyle.Kit;
            var crane = ViewStyle.Shop.Crane;
            float px = ShopDoorX + 0.85f, pz = half - 0.45f, postH = 1.15f;
            Box(0.4f, 0.1f, 0.4f, px, top + 0.05f, pz, k.Dark);
            Cyl(0.08f, postH, px, top + postH / 2, pz, crane, seg: 10);
            // the boom: from the post's top out to the south-west over the hatch, level
            var tip = new Vector3(ShopDoorX - 0.1f, top + postH - 0.05f, half + 0.3f);
            var root = new Vector3(px, top + postH - 0.05f, pz);
            Beam(root, tip, 0.1f, crane);
            Beam(new Vector3(px, top + 0.45f, pz), (root + tip) / 2 + new Vector3(0, -0.06f, 0), 0.05f, crane);   // the brace
            Box(0.18f, 0.14f, 0.18f, tip.X + 0.1f, tip.Y - 0.12f, tip.Z - 0.05f, k.Dark);   // the hoist
            float hookY = ShopDoorH + 0.75f;
            Box(0.015f, tip.Y - 0.2f - hookY, 0.015f, tip.X + 0.1f, (tip.Y - 0.2f + hookY) / 2, tip.Z - 0.05f, k.Dark);   // the cable
            Box(0.14f, 0.16f, 0.1f, tip.X + 0.1f, hookY, tip.Z - 0.05f, ViewStyle.Lock.Hazard);   // the hook block
        }

        private void BridgeCrane(float length, float across, float top)
        {
            var k = ViewStyle.Kit;
            var steel = HullLook.Dull(ViewStyle.Shop.MarsSteel);
            float colH = 3.75f, cx = length / 2 + 0.08f, cz = across / 2 + 0.08f;
            var keep = Layer;
            Layer = Layers.Body;   // the columns stand on the ground and stay in a cutaway
            foreach (float e in new[] { -1f, 1f })
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(0.16f, colH, 0.16f, e * cx, colH / 2, s * cz, steel);
                    Box(0.34f, 0.06f, 0.34f, e * cx, 0.03f, s * cz, k.Dark);
                    Box(0.06f, 0.6f, 0.06f, e * (cx - 0.25f), colH - 0.35f, s * cz, steel, new Vector3(0, 0, e * 45f));   // knee braces
                }
            Layer = keep;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(length + 0.32f, 0.22f, 0.14f, 0, colH + 0.11f, s * cz, steel);   // the runway beams
                Box(length + 0.32f, 0.04f, 0.16f, 0, colH + 0.02f, s * cz, steel.Darkened(0.2f));
            }
            // the bridge over the hatch, yellow-striped ends, the trolley and hook toward the camera
            float bx = ShopDoorX + 0.1f;
            Box(0.24f, 0.3f, across + 0.3f, bx, colH + 0.37f, 0, ViewStyle.Shop.Crane);
            foreach (float s in new[] { -1f, 1f }) Box(0.4f, 0.2f, 0.2f, bx, colH + 0.3f, s * cz, k.Dark);
            Box(0.36f, 0.2f, 0.32f, bx, colH + 0.12f, across / 2 - 0.1f, k.Dark.Lightened(0.1f));   // the trolley
            float hookY = ShopDoorH + 0.7f;
            Box(0.015f, colH - hookY, 0.015f, bx, (colH + hookY) / 2, across / 2 - 0.1f, k.Dark);
            Box(0.14f, 0.16f, 0.1f, bx, hookY, across / 2 - 0.1f, ViewStyle.Lock.Hazard);
            // a plate in the slings under the hook, Mars steel on its way in
            Box(0.7f, 0.04f, 0.5f, bx, hookY - 0.35f, across / 2 - 0.1f, steel.Lightened(0.08f));
            foreach (float s in new[] { -1f, 1f }) Box(0.012f, 0.4f, 0.012f, bx + s * 0.3f, hookY - 0.17f, across / 2 - 0.1f, k.Dark, new Vector3(0, 0, -s * 35f));
        }

        private void PrinterGantry(float length, float across, float top)
        {
            var k = ViewStyle.Kit;
            var crane = ViewStyle.Shop.Crane;
            float legH = 4.2f, lx = length / 2 + 0.12f, lz = across / 2 + 0.1f;
            var keep = Layer;
            Layer = Layers.Body;
            foreach (float e in new[] { -1f, 1f })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Box(0.18f, legH, 0.18f, e * lx, legH / 2 + 0.1f, s * lz, crane);
                    Box(0.3f, 0.12f, 0.5f, e * lx, 0.06f, s * lz, k.Dark);   // the bogie on its rail
                }
                Box(0.12f, 0.12f, across + 0.4f, e * lx, 0.15f, 0, steelRail());   // the rail under each frame
                Box(0.06f, Mathf.Sqrt(legH * legH * 0.25f + across * across), 0.06f, e * lx, legH * 0.55f, 0, crane.Darkened(0.12f), new Vector3(Mathf.RadToDeg(Mathf.Atan2(across, legH * 0.5f)), 0, 0));   // a diagonal brace
            }
            Layer = keep;
            foreach (float e in new[] { -1f, 1f }) Box(0.24f, 0.26f, across + 0.4f, e * lx, legH + 0.23f, 0, crane);   // each frame's top beam
            // the bridge along the module and the carriage with the print head over the roof's south half
            Box(length + 0.4f, 0.22f, 0.26f, 0, legH + 0.48f, 0.3f, crane);
            Box(0.5f, 0.36f, 0.5f, 0.7f, legH + 0.2f, 0.3f, k.Dark.Lightened(0.1f));
            Cyl(0.09f, 0.7f, 0.7f, legH - 0.3f, 0.3f, k.Steel, seg: 10);
            Cyl(0.05f, 0.18f, 0.7f, legH - 0.74f, 0.3f, k.Dark, topR: 0.09f, seg: 10);   // the nozzle
            // the feed hose from the carriage to the hopper on the north-east corner, in three straight runs
            var hopper = new Vector3(length / 2 - 0.2f, 0, -across / 2 - 0.05f);
            Beam(new Vector3(0.95f, legH + 0.3f, 0.3f), new Vector3(1.6f, legH + 0.75f, -0.2f), 0.05f, k.Dark);
            Beam(new Vector3(1.6f, legH + 0.75f, -0.2f), new Vector3(hopper.X, 3.4f, hopper.Z + 0.1f), 0.05f, k.Dark);
            static Color steelRail() => ViewStyle.Kit.Steel.Darkened(0.25f);
        }

        private void Beam(Vector3 a, Vector3 b, float thick, Color c)
        {
            var dir = b - a;
            float len = dir.Length();
            if (len < 0.01f) return;
            var basis = new Basis(new Quaternion(Vector3.Up, dir / len));
            Put(new BoxMesh { Size = new Vector3(thick, len, thick) }, new Transform3D(Turn * basis, Turn * ((a + b) / 2)), c);
        }

        public void ShopYard(float length, float across, int tier)
        {
            var k = ViewStyle.Kit;
            var shop = ViewStyle.Shop;
            float half = across / 2, end = length / 2;
            // the pallet: just past the south face, east of the port's collar
            float px = 1.35f, pz = half + 0.27f;
            Box(0.95f, 0.1f, 0.42f, px, 0.05f, pz, k.Dark.Lightened(0.15f));
            switch (tier)
            {
                case 1:
                    Box(0.5f, 0.42f, 0.38f, px - 0.2f, 0.31f, pz, HullLook.Dull(shop.Crate));
                    Box(0.52f, 0.08f, 0.4f, px - 0.2f, 0.35f, pz, Accent);
                    Box(0.36f, 0.3f, 0.32f, px + 0.25f, 0.25f, pz, HullLook.Dull(shop.Crate.Darkened(0.08f)));
                    Box(0.3f, 0.26f, 0.28f, px - 0.15f, 0.65f, pz, HullLook.Dull(shop.Crate.Darkened(0.04f)));
                    break;
                case 2:
                    var steel = HullLook.Dull(shop.MarsSteel.Lightened(0.06f));
                    for (int i = 0; i < 3; i++) Box(0.9f, 0.08f, 0.1f, px, 0.14f + i * 0.09f, pz - 0.1f, steel);   // I-beams, stacked
                    for (int i = 0; i < 4; i++) Box(0.8f, 0.03f, 0.18f, px, 0.12f + i * 0.035f, pz + 0.1f, steel.Darkened(0.1f + 0.04f * (i % 2)));   // plate
                    break;
                default:
                    var print = HullLook.Dull(ViewStyle.Hab.Print);
                    var print2 = HullLook.Dull(ViewStyle.Hab.Print.Lightened(0.08f));
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 3 - row; i++)
                            Box(0.28f, 0.2f, 0.36f, px - 0.3f + i * 0.3f + row * 0.15f, 0.2f + row * 0.2f, pz, (i + row) % 2 == 0 ? print : print2);
                    break;
            }
            // the gas bottles on the east end, south of the port: three in a frame with a chain bar
            float bx = end + 0.2f;
            Box(0.06f, 1.0f, 0.06f, bx + 0.1f, 0.5f, 0.6f, k.Dark);
            Box(0.06f, 1.0f, 0.06f, bx + 0.1f, 0.5f, 1.3f, k.Dark);
            Box(0.05f, 0.05f, 0.8f, bx + 0.12f, 0.95f, 0.95f, k.Dark);
            Box(0.4f, 0.05f, 0.8f, bx, 0.025f, 0.95f, k.Dark.Lightened(0.15f));
            for (int i = 0; i < 3; i++)
            {
                float bz = 0.72f + i * 0.23f;
                Cyl(0.1f, 1.0f, bx - 0.02f, 0.55f, bz, shop.Bottles[i], seg: 10);
                Ball(0.1f, bx - 0.02f, 1.05f, bz, shop.Bottles[i], half: true);
                Cyl(0.03f, 0.1f, bx - 0.02f, 1.18f, bz, k.Steel, seg: 6);
            }
            if (tier < 3) return;
            // T3: the regolith feedstock hopper at the north-east corner: a cone bin on four legs, a chute down to a skip
            var hop = new Vector3(end - 0.2f, 0, -half - 0.05f);
            foreach (float a in new[] { -1f, 1f })
                foreach (float b in new[] { -1f, 1f })
                    Box(0.07f, 2.6f, 0.07f, hop.X + a * 0.32f, 1.3f, hop.Z + b * 0.22f, k.Steel);
            Cyl(0.24f, 0.6f, hop.X, 2.75f, hop.Z, HullLook.Dull(ViewStyle.Shop.Crane.Darkened(0.1f)), topR: 0.5f, seg: 16);   // the cone, wide end up
            Cyl(0.5f, 0.5f, hop.X, 3.3f, hop.Z, HullLook.Dull(ViewStyle.Shop.Crane), seg: 16);
            Cyl(0.51f, 0.08f, hop.X, 3.4f, hop.Z, Accent, seg: 16);
            Box(0.6f, 0.3f, 0.3f, hop.X, 0.15f, hop.Z, HullLook.Dull(ViewStyle.Hab.Print));   // the skip of sieved regolith under it
        }

        public void PrintedBerm(float length, float across)
        {
            var print = HullLook.Dull(ViewStyle.Hab.Print);
            var print2 = HullLook.Dull(ViewStyle.Hab.Print.Lightened(0.07f));
            const float thick = 0.26f, high = 1.1f, gap = KitDoorM + 0.5f;
            int layers = 7;
            for (int i = 0; i < layers; i++)
            {
                float y = high / layers * (i + 0.5f), t = high / layers, inset = i * 0.012f;
                var c = i % 2 == 0 ? print : print2;
                float side = (length + 2 * thick - gap) / 2;
                foreach (float s in new[] { -1f, 1f })
                    Box(side, t, thick - inset, s * (gap / 2 + side / 2), y, -across / 2 - thick / 2 - 0.02f, c);   // the north run, either side of its door
                float endSide = (across - gap) / 2;
                foreach (float e in new[] { -1f, 1f })
                    foreach (float s in new[] { -1f, 1f })
                    {
                        if (e > 0 && s > 0) continue;   // the south-east end is the gas bottles' bay
                        Box(thick - inset, t, endSide, e * (length / 2 + thick / 2 + 0.02f), y, s * (gap / 2 + endSide / 2), c);
                    }
            }
        }

        public void ShopInside(float length, float across, int tier)
        {
            var k = ViewStyle.Kit;
            var c = ViewStyle.Inside;
            var keep = Layer;
            Layer = Layers.Inside;
            float y = KitFloorM, north = -across / 2 + KitWallT, south = across / 2 - KitWallT, west = -length / 2 + KitWallT, east = length / 2 - KitWallT;
            foreach (float s in new[] { -1f, 1f })
            {
                float bx = s * 1.02f;
                Box(0.9f, 0.08f, 0.6f, bx, y + 0.82f, north + 0.32f, c.Desk);   // the bench top
                Box(0.84f, 0.55f, 0.5f, bx, y + 0.36f, north + 0.3f, c.Frame);   // its drawers
                Box(0.9f, 0.32f, 0.04f, bx, y + 1.02f, north + 0.03f, k.Dark.Lightened(0.15f));   // the tool board on the wall's top
                for (int i = 0; i < 4; i++) Box(0.04f, 0.18f, 0.03f, bx - 0.3f + i * 0.2f, y + 1.0f, north + 0.07f, i % 2 == 0 ? Accent : k.Steel);
            }
            // the vise on the west bench, the printer on the east bench (the ISS AMF's box; T3 a bigger metal printer with its window)
            Box(0.2f, 0.14f, 0.16f, -1.25f, y + 0.93f, north + 0.38f, k.Dark);
            if (tier < 3)
            {
                Box(0.46f, 0.42f, 0.42f, 1.1f, y + 1.07f, north + 0.3f, k.Pale);
                Box(0.3f, 0.22f, 0.02f, 1.1f, y + 1.1f, north + 0.52f, c.Screen.Darkened(0.35f));
            }
            else
            {
                Box(0.62f, 0.62f, 0.5f, 1.05f, y + 1.17f, north + 0.32f, k.Steel.Darkened(0.1f));
                Box(0.42f, 0.32f, 0.02f, 1.05f, y + 1.2f, north + 0.58f, ViewStyle.Shop.Weld.Darkened(0.2f));
                Box(0.64f, 0.06f, 0.52f, 1.05f, y + 1.5f, north + 0.32f, Accent);
            }
            // the lathe in the south-west: a dark base, the bed, the headstock with its chuck, the tailstock
            float lx = west + 0.55f, lz = south - 0.35f;
            Box(0.95f, 0.6f, 0.42f, lx + 0.05f, y + 0.3f, lz, k.Dark.Lightened(0.1f));
            Box(0.9f, 0.1f, 0.22f, lx + 0.05f, y + 0.68f, lz, k.Steel);
            Box(0.26f, 0.32f, 0.3f, lx - 0.3f, y + 0.85f, lz, Accent.Darkened(0.1f));
            Cyl(0.08f, 0.1f, lx - 0.13f, y + 0.85f, lz, k.Steel, new Vector3(0, 0, 90), seg: 10);
            Box(0.14f, 0.2f, 0.2f, lx + 0.35f, y + 0.83f, lz, k.Steel.Darkened(0.15f));
            // the parts rack in the south-east: posts, three shelves, bins on them
            float rx = east - 0.5f, rz = south - 0.25f;
            foreach (float e in new[] { -1f, 1f }) Box(0.05f, 1.35f, 0.4f, rx + e * 0.4f, y + 0.675f, rz, k.Steel);
            for (int i = 0; i < 3; i++)
            {
                float sy = y + 0.25f + i * 0.45f;
                Box(0.8f, 0.04f, 0.38f, rx, sy, rz, k.Steel.Darkened(0.1f));
                for (int b = 0; b < 3; b++) Box(0.2f, 0.14f, 0.26f, rx - 0.25f + b * 0.25f, sy + 0.09f, rz, (b + i) % 3 == 0 ? Accent : (b + i) % 3 == 1 ? ViewStyle.Shop.Bottles[1] : k.Pale);
            }
            // the welding cart by the west wall: a box on wheels, a bottle on its back
            Box(0.4f, 0.5f, 0.3f, west + 0.3f, y + 0.33f, -0.05f + 0.6f, k.Dark.Lightened(0.05f));
            Cyl(0.08f, 0.7f, west + 0.18f, y + 0.6f, 0.55f, ViewStyle.Shop.Bottles[0], seg: 8);
            // the two seats at the benches, facing the wall; the free floor in the middle of the room
            foreach (float s in new[] { -1f, 1f }) Station(new Vector3(s * 1.02f, y, north + 0.95f), 180f);
            Floor = (new Vector3(0.15f, y, 0.3f), 0.5f);
            Layer = keep;
        }
    }
}
