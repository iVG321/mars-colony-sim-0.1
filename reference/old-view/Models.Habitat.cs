namespace MarsColony.Game.View;

/// The habitats (asset pass 2, Ivo 2026-12-06: "proper individual 3D assets for every building, tiers 1/2/3"): H1 (<c>cylinder</c>), the habitat
/// module (<c>habitat_room</c>, habitat_8) and the habitat pod (<c>pod_room</c>, habitat_probe).
public static partial class Models
{
    public static bool Tiered(string idOrKind) => KindLook.Model(idOrKind) is "cylinder" or "habitat_room" or "pod_room" or "suitport_shell" or "workshop_shell" or "drill_mast" or "melter" or "lab_room" || IsIndustry(idOrKind) || IsOutpost(idOrKind);   // and the airlock (asset pass 3), the workshop (asset pass 4), the industry chain (asset pass 11), the outpost looks and the lab (asset pass 12)

    private static void HabitatRoom(KitParts p, float w, float d, float h)
    {
        const float t = KitWallT;
        float y = KitFloorM;
        p.PortRoom(w, d, FloorOf(p.Accent), sideDoors: p.Tier >= 2);
        p.Layer = KitParts.Layers.Inside;
        int perSide = Math.Max(1, (int)((w / 2 - t - KitDoorM / 2 - 0.1f) / 2.05f));
        var rows = d >= 3.2f ? new[] { -d / 2 + t + 0.48f, d / 2 - t - 0.48f } : new[] { -d / 2 + t + 0.48f };
        foreach (float z in rows)
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < perSide; i++)
                    p.Bunks(new Vector3(sx * (KitDoorM / 2 + 1.05f + i * 2.05f), y, z), 90f);
        p.Floor = (Vector3.Zero, 0.55f);   // the free floor: the aisle between the rows
        p.Layer = KitParts.Layers.Body;
        if (p.Tier >= 2) p.Paving(w, d, rows: 2);
        p.HabitatHull(w, d, h, p.Tier);
    }

    private static void PodRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        float r = Mathf.Min(w, d) / 2 - 0.1f, side = 2 * r * Mathf.Tan(Mathf.Pi / 8), apothem = r * Mathf.Cos(Mathf.Pi / 8);
        bool printed = p.Tier >= 3;
        float low = printed ? KitWallM : h * 0.55f, band = h * 0.2f, top = h - low - band;
        var print = HullLook.Dull(ViewStyle.Hab.Print);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Pi / 4;
            float x = Mathf.Sin(a) * apothem, z = Mathf.Cos(a) * apothem;
            var turn = new Vector3(0, Mathf.RadToDeg(a), 0);
            p.Layer = KitParts.Layers.Body;
            if (printed)
                for (int layer = 0; layer < 5; layer++)   // the low wall in print layers, a shade apart
                    p.Box(side + 0.02f, low / 5, 0.16f, x, low / 5 * (layer + 0.5f), z, layer % 2 == 0 ? print : HullLook.Dull(ViewStyle.Hab.Print.Lightened(0.07f)), turn);
            else p.Box(side, low, 0.1f, x, low / 2, z, ViewStyle.CrewWall(p.Accent), turn);
            p.Box(side, 0.12f, 0.12f, x, 0.06f, z, p.Accent, turn);
            p.Box(side, KitStripH, printed ? 0.24f : 0.2f, x, KitStripY, z, p.Accent, turn);   // the hip strip, as on the other crewed rooms
            if (printed) continue;
            p.Layer = KitParts.Layers.Roof;
            p.Windows.Add((new BoxMesh { Size = new Vector3(side - 0.12f, band, 0.06f) }, p.At(x, low + band / 2, z, turn), k.Dark));   // the window band: lit at night
            p.Box(side, 0.06f, 0.1f, x, low + 0.03f, z, ViewStyle.HullWhite, turn);
            p.Box(side, top, 0.1f, x, low + band + top / 2, z, ViewStyle.CrewWall(p.Accent), turn);
        }
        p.Layer = KitParts.Layers.Roof;
        if (printed) p.PrintedShell(r + 0.02f, low, h * 1.5f);
        else
        {
            p.Cyl(r, 0.08f, 0, h - 0.04f, 0, ViewStyle.CrewRoof(p.Accent), new Vector3(0, 22.5f, 0), seg: 8);   // the lid, turned so its flats meet the walls
            p.Cyl(r + 0.02f, 0.14f, 0, h - 0.1f, 0, ViewStyle.HullBand, new Vector3(0, 22.5f, 0), seg: 8);   // an orange band round the lid
            p.Cyl(r * 0.6f, 0.02f, 0, h + 0.01f, 0, p.Accent, new Vector3(0, 22.5f, 0), seg: 8);   // the accent on the lid: the category from above, roof on
            p.Cyl(0.08f, 0.35f, r * 0.35f, h + 0.17f, -r * 0.2f, ViewStyle.Kit.Steel, seg: 8);   // the air vent
            p.Cyl(0.12f, 0.05f, r * 0.35f, h + 0.36f, -r * 0.2f, ViewStyle.Kit.Dark, seg: 8);
        }
        p.Layer = KitParts.Layers.Body;
        if (p.Tier >= 2) p.PavingRing(r + 0.15f);
        p.Layer = KitParts.Layers.Inside;
        p.Cyl(apothem - 0.05f, KitFloorM, 0, KitFloorM / 2, 0, FloorOf(p.Accent), new Vector3(0, 22.5f, 0), seg: 8);
        p.Bunks(new Vector3(-0.3f, KitFloorM, 0), 0f);   // one double bunk fits the pod; its other two seats stand on the floor
        p.Box(0.5f, 0.05f, 0.45f, 0.75f, KitFloorM + 0.72f, -0.55f, c.Table);   // the fold-down table on the east wall
        p.Box(0.06f, 0.7f, 0.06f, 0.75f, KitFloorM + 0.36f, -0.55f, c.Frame);
        p.Floor = (new Vector3(0.65f, 0, 0.45f), 0.35f);
    }

    /// Homes T1: a fabric drum on a steel ring, two decks high, webbing straps down its sides and round its dome.
    private static void InflatableHab(KitParts p, float w, float d, float h)
    {
        var hab = ViewStyle.Hab;
        var k = ViewStyle.Kit;
        p.PortRoom(w, d, FloorOf(p.Accent));
        HomeFloor(p, w, d);
        p.Layer = KitParts.Layers.Body;
        p.Paving(w, d, rows: 2);
        p.Layer = KitParts.Layers.Roof;
        float r = Mathf.Min(w, d) / 2 - 0.1f, y0 = KitWallM + 0.1f, rise = r * 0.42f, drum = h - rise - y0;
        var fabric = HullLook.Dull(hab.Fabric);
        var strap = HullLook.Dull(hab.Strap);
        p.Cyl(r + 0.08f, 0.22f, 0, y0 + 0.11f, 0, k.Steel, seg: 32);
        p.Cyl(r, drum, 0, y0 + drum / 2, 0, fabric, seg: 32);
        p.Cyl(r + 0.1f, 0.3f, 0, y0 + drum / 2, 0, ViewStyle.HullBand, seg: 32);   // the deck line
        p.Cyl(r + 0.06f, 0.2f, 0, y0 + drum / 2 + 0.3f, 0, p.Accent, seg: 32);
        p.Dome(r, rise, y0 + drum, fabric);
        for (int i = 0; i < 16; i++)
        {
            float a = (i + 0.5f) * Mathf.Tau / 16;
            p.Box(0.12f, drum, 0.08f, Mathf.Sin(a) * (r + 0.01f), y0 + drum / 2, Mathf.Cos(a) * (r + 0.01f), strap, new Vector3(0, Mathf.RadToDeg(a), 0));
        }
        foreach (float f in new[] { 0.55f, 0.82f }) p.Cyl(r * f + 0.05f, 0.1f, 0, y0 + drum + rise * Mathf.Sqrt(1 - f * f), 0, strap, seg: 32);   // straps round the dome
        for (int i = 0; i < 16; i++)
            foreach (float y in new[] { 0.24f, 0.8f })
            {
                float a = i * Mathf.Tau / 16;
                var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                p.Porthole(new Vector3(0, y0 + drum * y, 0) + n * r, n, 0.2f, hood: false);
            }
        p.Cyl(0.7f, 0.25f, 0, h + 0.05f, 0, ViewStyle.HullWhite, seg: 16);   // the core's top hatch and vent
        p.Cyl(0.12f, 0.7f, 0.3f, h + 0.45f, 0.2f, k.Steel, seg: 8);
        p.Layer = KitParts.Layers.Body;
    }

    /// Homes T2 (2026-12-13): a Mars-steel pressure barrel in the old corrugated-hut manner, ring stiffeners over a thin skin, round ends, on a brick plinth.
    private static void HallHab(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var hab = ViewStyle.Hab;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d), r = span / 2 - 0.2f, from = Mathf.DegToRad(112), barrel = length - 2.2f;
        p.PortRoom(w, d, FloorOf(p.Accent));
        HomeFloor(p, w, d);
        p.Layer = KitParts.Layers.Body;
        p.Paving(w, d, rows: 2);
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        var skin = HullLook.Dull(k.Steel);
        void Ring(float radius, float x, float long_, Color c)
        {
            var (arc, arcN) = HallArc(h - r + radius, radius, -from, from, 24);
            p.Roof.Add((Extrude(arc, arcN, long_, 0f), new Transform3D(turn, turn * new Vector3(x, 0, 0)), c));
        }
        Ring(r, 0, barrel, skin);
        int ribs = (int)(barrel / 0.55f);
        for (int i = 1; i < ribs; i++) Ring(r + (i % 4 == 0 ? 0.13f : 0.05f), -barrel / 2 + barrel * i / ribs, i % 4 == 0 ? 0.16f : 0.2f, i % 4 == 0 ? k.Dark : skin);   // the corrugation, and every fourth a ring frame
        foreach (float end in new[] { -1f, 1f })
        {
            for (int i = 0; i < 6; i++)   // the dished end, in steps
            {
                float f = (i + 0.5f) / 6, x0 = 0.9f * i / 6;
                Ring(r * Mathf.Sqrt(1 - f * f), end * (barrel / 2 + x0 + 0.075f), 0.16f, skin);
            }
            Ring(r + 0.1f, end * (barrel / 2 - 0.15f), 0.3f, ViewStyle.HullWhite);
            Ring(r + 0.08f, end * (barrel / 2 - 1.1f), 0.35f, p.Accent);
        }
        p.Layer = KitParts.Layers.Roof;
        p.Turn = turn;
        p.Box(length - 0.2f, 0.12f, span - 0.2f, 0, KitWallM - 0.02f, 0, k.Brick.Darkened(0.15f));   // the plinth the barrel lies on
        p.Box(barrel - 1f, 0.1f, 0.7f, 0, h + 0.1f, 0, k.Dark);   // the crest walkway
        float mid = h - r;
        int ports = Math.Max(2, (int)(barrel / 2.2f) / 2 * 2);
        foreach (float s in new[] { -1f, 1f })
        {
            for (int i = 0; i < ports; i++)
            {
                float a = Mathf.DegToRad(62), x = -barrel / 2 + barrel * (i + 0.5f) / ports;
                var n = new Vector3(0, Mathf.Cos(a), s * Mathf.Sin(a));
                p.Porthole(new Vector3(x, mid, 0) + n * (r + 0.06f), n, 0.26f, hood: false);
            }
            p.Box(2.0f, 2.6f, 1.1f, 0, 1.3f, s * (span / 2 - 0.5f), ViewStyle.HullWhite);   // the side doors' porches
            p.Box(2.1f, 0.25f, 1.16f, 0, 2.5f, s * (span / 2 - 0.5f), p.Accent);
            p.Cyl(0.15f, 0.9f, s * barrel * 0.32f, h + 0.45f, 0, ViewStyle.HullWhite, seg: 8);   // the air vents
            p.Cyl(0.24f, 0.08f, s * barrel * 0.32f, h + 0.92f, 0, k.Dark, seg: 8);
            p.Box(1.5f, 2.5f, 1.7f, s * (length / 2 - 0.75f), 1.25f, 0, ViewStyle.HullWhite);   // the end doors' locks through the dish
            p.LampBox(0.06f, 0.1f, 0.22f, s * (length / 2 + 0.04f), KitTubeM + 0.75f, 0.65f, hab.Porch);
        }
        p.Turn = Basis.Identity;
        p.Layer = KitParts.Layers.Body;
    }

    /// Homes T3: a long steel vault under a soil bank, ribs showing at the crest, light wells along the top and white portals at the doors.
    private static void VaultHab(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d);
        p.PortRoom(w, d, FloorOf(p.Accent));
        HomeFloor(p, w, d);
        p.Layer = KitParts.Layers.Body;
        p.Paving(w, d, rows: 2);
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        var (berm, bermN) = BermProfile(span, h - 0.7f);
        p.Roof.Add((Extrude(berm, bermN, length, 0f), new Transform3D(turn, Vector3.Zero), HullLook.Dull(k.Brick.Darkened(0.08f))));
        foreach (float end in new[] { -1f, 1f })
        {
            p.Roof.Add((Extrude(berm, bermN, 0.5f, 0.16f), new Transform3D(turn, turn * new Vector3(end * (length / 2 - 0.25f), 0, 0)), ViewStyle.HullWhite));
            p.Roof.Add((Extrude(berm, bermN, 0.3f, 0.12f), new Transform3D(turn, turn * new Vector3(end * (length / 2 - 1.1f), 0, 0)), ViewStyle.HullBand));
        }
        p.Layer = KitParts.Layers.Roof;
        p.Turn = turn;
        p.Box(length - 3.4f, 0.22f, 1.7f, 0, h + 0.02f, 0, k.Steel);   // the crest plate: bare Mars steel
        int wells = Math.Max(2, (int)(length / 3.2f));
        for (int i = 0; i < wells; i++)
        {
            float x = -(length - 4.6f) / 2 + (length - 4.6f) * i / (wells - 1);
            p.Porthole(new Vector3(x, h + 0.13f, 0), Vector3.Up, 0.55f, hood: false);
            if (i < wells - 1) p.Box(0.25f, 0.4f, 1.9f, x + (length - 4.6f) / (wells - 1) / 2, h + 0.05f, 0, ViewStyle.HullWhite);
        }
        foreach (float s in new[] { -1f, 1f })   // the side doors' porches through the bank
        {
            p.Box(2.2f, 2.7f, 1.5f, 0, 1.35f, s * (span / 2 - 0.62f), ViewStyle.HullWhite);
            p.Box(2.3f, 0.3f, 1.56f, 0, 2.6f, s * (span / 2 - 0.62f), p.Accent);
            p.Cyl(0.16f, 1.1f, length * 0.3f, h + 0.35f, s * 0.9f, k.Steel, seg: 8);   // air vents
            p.Cyl(0.22f, 0.08f, length * 0.3f, h + 0.9f, s * 0.9f, k.Dark, seg: 8);
            foreach (float x in new[] { -length / 2 - 0.1f, length / 2 + 0.1f }) p.LampBox(0.06f, 0.1f, 0.22f, x, KitTubeM + 0.75f, s * 0.65f, ViewStyle.Hab.Porch);
        }
        p.Turn = Basis.Identity;
        p.Layer = KitParts.Layers.Body;
    }

    /// The lower deck of a big home: bunk rows along the long walls, galley tables down the middle, the doors kept clear.
    private static void HomeFloor(KitParts p, float w, float d)
    {
        const float t = KitWallT;
        float y = KitFloorM;
        var c = ViewStyle.Inside;
        p.Layer = KitParts.Layers.Inside;
        int rows = d >= 11 ? 4 : 2, perSide = Math.Max(1, (int)((w / 2 - t - KitDoorM / 2 - 0.1f) / 2.05f));
        for (int row = 0; row < rows; row++)
        {
            float z = (d / 2 - t - 0.48f - (row / 2) * 1.9f) * (row % 2 == 0 ? -1 : 1);
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < perSide; i++) p.Bunks(new Vector3(sx * (KitDoorM / 2 + 1.05f + i * 2.05f), y, z), 90f);
        }
        for (float x = -w / 2 + 2.2f; x <= w / 2 - 2.2f; x += 2.6f)
        {
            p.Box(1.4f, 0.05f, 0.7f, x, y + 0.72f, 0.55f, c.Table);
            p.Box(0.1f, 0.7f, 0.1f, x, y + 0.36f, 0.55f, c.Frame);
        }
        p.Floor = (new Vector3(0, 0, -0.6f), 0.55f);
    }

    private static readonly Dictionary<int, KitBake> H1Kit = new();

    private static Model Habitat(Color accent, int tier)
    {
        var s = ViewStyle.Habitat;
        var m = new Model();
        const float y = 2.6f, r = 2.3f, half = 5.5f, shellStart = -3.6f;
        var alongX = new Vector3(0, 0, 90);
        float shell = half - shellStart;
        m.Add(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = shell, RadialSegments = 32 }, ViewStyle.CrewRoof(accent), new Vector3(shellStart + shell / 2, y, 0), alongX, body: true, roof: true);   // tinted by the category (review 2026-11-16)
        m.Add(new CylinderMesh { TopRadius = r + 0.05f, BottomRadius = r + 0.05f, Height = 1.3f, RadialSegments = 32 }, ViewStyle.WorldTextures ? ViewStyle.HullBand.LinearToSrgb() : accent, new Vector3(0.9f, y, 0), alongX, roof: true);   // world graphics 3: the safety-orange band
        ShellStrip(m, accent, r, y, shellStart + shell / 2, shell, alongX: true);
        foreach (float x in new[] { shellStart + 0.1f, -1.6f, 3.0f, half - 0.08f })
            m.Add(new CylinderMesh { TopRadius = r + 0.03f, BottomRadius = r + 0.03f, Height = 0.12f, RadialSegments = 32, Rings = 1 }, ViewStyle.CrewRoof(accent).Darkened(0.1f), new Vector3(x, y, 0), alongX, body: true, roof: true);
        m.Add(new SphereMesh { Radius = r, Height = 1.1f, IsHemisphere = true, RadialSegments = 32, Rings = 6 }, ViewStyle.CrewRoof(accent), new Vector3(half, y, 0), new Vector3(0, 0, -90), body: true, roof: true);
        // the connector tube and its dark ring on the end facing the hub (-x)
        m.Add(new CylinderMesh { TopRadius = 1.3f, BottomRadius = 1.3f, Height = shellStart + half }, s.Shell, new Vector3((shellStart - half) / 2, y, 0), alongX, body: true);
        m.Add(new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.45f }, s.Dark, new Vector3(-half + 0.225f, y, 0), alongX);
        // the power and data junction on the ground, tucked under the shell's front corner
        m.Add(new BoxMesh { Size = new Vector3(0.9f, 0.7f, 0.7f) }, s.Junction, new Vector3(4.7f, 0.35f, 2.0f));
        // the tier's kit, baked once per tier
        if (!H1Kit.TryGetValue(tier, out var kit))
        {
            var p = new KitParts(accent) { Tier = tier };
            p.H1Kit(y, r, shellStart, half, tier);
            kit = H1Kit[tier] = new KitBake
            {
                Body = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures), Roof = p.Roof.Count > 0 ? MeshMerge.Build(p.Roof) : null,
                Windows = p.Windows.Count > 0 ? MeshMerge.Build(p.Windows) : null, Lamps = p.Lamps.Count > 0 ? MeshMerge.Build(p.Lamps) : null,
                Places = new(),
            };
        }
        m.AddKitMesh(kit.Body, accent, body: true);
        if (kit.Roof is { } roof) m.AddKitMesh(roof, accent, body: true, roof: true);
        if (kit.Windows is { } windows) m.AddKitMesh(windows, accent, body: false, roof: true, window: true);
        if (kit.Lamps is { } lamps) m.AddKitMesh(lamps, accent, body: false, roof: true, lamp: true);
        // the floor plate on the shell's bottom, shown in a cutaway
        m.AddFloor(new BoxMesh { Size = new Vector3(shell, 0.12f, 2 * r - 0.3f) }, ViewStyle.WorldTextures ? ViewStyle.CutDeck : s.Dark, new Vector3(shellStart + shell / 2, y - r + 0.06f, 0));
        if (ViewStyle.WorldTextures)   // the lower hull stays in a cutaway, cut ViewStyle.CutRimM above the floor
            m.AddCutShell(CutHull(shell, r - 0.15f, ViewStyle.CutRimM), ViewStyle.CrewWall(accent), new Vector3(shellStart + shell / 2, y - r + 0.12f, 0));
        HabitatInside(m, y - r + 0.12f);
        return m;
    }

    private sealed partial class KitParts
    {
        public Transform3D At(float x, float y, float z, Vector3 rotDeg = default) => T(x, y, z, rotDeg);

        public void HabitatHull(float w, float d, float h, int tier)
        {
            var k = ViewStyle.Kit;
            var hab = ViewStyle.Hab;
            float y0 = KitWallM + 0.08f, length = Mathf.Max(w, d), across = Mathf.Min(w, d);
            float r = Mathf.Min((h - y0) * 0.9f, across * 0.32f);
            Turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
            var (profile, normals) = HullProfile(across, y0, h, r);
            var hull = ViewStyle.CrewRoof(Accent);
            var keep = Layer;
            Layer = Layers.Roof;
            Roof.Add((Extrude(profile, normals, length, 0f), new Transform3D(Turn, Vector3.Zero), hull));
            int ribs = Math.Max(1, (int)Mathf.Round(length / 1.6f));
            for (int i = 0; i <= ribs; i++)
            {
                float x = -length / 2 + 0.07f + (length - 0.14f) * i / ribs;
                Roof.Add((Extrude(profile, normals, 0.1f, 0.03f), new Transform3D(Turn, Turn * new Vector3(x, 0, 0)), hull.Darkened(0.1f)));
            }
            const float bandW = 0.5f, stripeW = 0.35f, stripeGap = 0.08f;
            float bandX = Mathf.Min(Mathf.Max(length / 4, 1.3f), length / 2 - 0.55f);
            float stripeX = bandX - bandW / 2 - stripeGap - stripeW / 2;
            foreach (float s in new[] { -1f, 1f })
            {
                Roof.Add((Extrude(profile, normals, bandW, 0.05f), new Transform3D(Turn, Turn * new Vector3(s * bandX, 0, 0)), ViewStyle.HullBand));
                RoofLit.Add((Extrude(profile, normals, stripeW, 0.05f), new Transform3D(Turn, Turn * new Vector3(s * stripeX, 0, 0)), Accent));
            }
            // the portholes: round, low on each curve, clear of the side doors' collars (T2 on), the bands and the stripes
            const float portR = 0.21f;
            float a = Mathf.DegToRad(28f);
            for (float x = -length / 2 + 0.55f; x <= length / 2 - 0.5f; x += 0.62f)
            {
                if (tier >= 2 && Mathf.Abs(x) < KitDoorM / 2 + 0.3f) continue;
                if (Mathf.Abs(Mathf.Abs(x) - bandX) < bandW / 2 + 0.28f || Mathf.Abs(Mathf.Abs(x) - stripeX) < stripeW / 2 + 0.26f) continue;
                foreach (float s in new[] { -1f, 1f })
                {
                    var n = new Vector3(0, Mathf.Sin(a), s * Mathf.Cos(a));
                    var at = new Vector3(x, h - r + Mathf.Sin(a) * r, s * (across / 2 - r + Mathf.Cos(a) * r));
                    Porthole(at, n, portR, hood: tier >= 2);
                }
            }
            // the life support on the flat top: a vent stack and an air unit with its grille, off centre; a whip; a hatch ring at T1-T2
            float flatHalf = Mathf.Max(0.2f, across / 2 - r);
            float unitX = -length / 2 + 1.1f;
            Box(1.0f, 0.42f, Mathf.Min(0.9f, 2 * flatHalf + 0.5f), unitX, h + 0.21f, 0, ViewStyle.HullWhite);
            for (int i = 0; i < 4; i++) Box(0.06f, 0.26f, 0.04f, unitX - 0.3f + i * 0.2f, h + 0.22f, Mathf.Min(0.45f, flatHalf + 0.25f) + 0.01f, k.Dark);   // the grille, toward the camera
            Cyl(0.11f, 0.55f, length / 2 - 1.0f, h + 0.27f, -flatHalf * 0.4f, k.Steel, seg: 10);
            Cyl(0.15f, 0.07f, length / 2 - 1.0f, h + 0.58f, -flatHalf * 0.4f, k.Dark, seg: 10);
            Cyl(0.025f, 1.1f, unitX + 0.2f, h + 0.42f + 0.55f, -0.25f, k.Steel, seg: 4);
            if (tier < 3)
            {
                Cyl(0.38f, 0.1f, 0.6f, h + 0.05f, 0, k.Steel, seg: 16);
                Cyl(0.27f, 0.12f, 0.6f, h + 0.1f, 0, k.Dark.Lightened(0.2f), seg: 16);
            }
            else Loft(0.35f, h - 0.08f, Mathf.Min(across * 0.42f, length * 0.27f), 0.75f);
            // warm porch lamps over the doors: the two ends, and the sides from T2
            foreach (float s in new[] { -1f, 1f })
            {
                LampBox(0.06f, 0.1f, 0.22f, s * (length / 2 + 0.05f), KitTubeM + 0.75f, 0.65f, hab.Porch);
                if (tier >= 2) LampBox(0.22f, 0.1f, 0.06f, 0.75f, KitTubeM + 0.6f, s * (across / 2 + 0.05f), hab.Porch);
            }
            Turn = Basis.Identity;
            Layer = keep;
        }

        public void Dome(float radius, float rise, float y, Color c) =>
            Put(new SphereMesh { Radius = radius, Height = rise, IsHemisphere = true, RadialSegments = 32, Rings = 8 }, T(0, y, 0, default), c);

        public void Porthole(Vector3 at, Vector3 n, float radius, bool hood)
        {
            var x = (n - new Vector3(0, n.Y, 0)).Length() < 0.01f ? Vector3.Right : Vector3.Up.Cross(n).Normalized();
            var face = new Basis(x, n, x.Cross(n));   // a cylinder's +y along the hull's normal
            Put(new CylinderMesh { TopRadius = radius + 0.07f, BottomRadius = radius + 0.07f, Height = 0.06f, RadialSegments = 14, Rings = 1 },
                new Transform3D(Turn * face, Turn * (at + n * 0.02f)), ViewStyle.Hab.Frame);
            Windows.Add((new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = 0.04f, RadialSegments = 14, Rings = 1 },
                new Transform3D(Turn * face, Turn * (at + n * 0.045f)), ViewStyle.Kit.Dark));
            if (!hood) return;
            var up = face.Z.Cross(n).Normalized();   // along the hull, up its curve
            if (up.Y < 0) up = -up;
            Put(new BoxMesh { Size = new Vector3(2 * radius + 0.16f, 0.04f, 0.16f) },
                new Transform3D(Turn * new Basis(face.Z.Normalized(), n, up).Orthonormalized(), Turn * (at + up * (radius + 0.1f) + n * 0.09f)), ViewStyle.Kit.Dark.Lightened(0.15f));
        }

        public void Loft(float x, float y, float radius, float drumH)
        {
            var hab = ViewStyle.Hab;
            var fabric = HullLook.Dull(hab.Fabric);
            Cyl(radius + 0.04f, 0.14f, x, y + 0.07f, 0, ViewStyle.HullBand, seg: 24);
            Cyl(radius, drumH, x, y + drumH / 2, 0, fabric, seg: 24);
            Put(new SphereMesh { Radius = radius, Height = radius * 0.7f, IsHemisphere = true, RadialSegments = 24, Rings = 6 }, T(x, y + drumH, 0, default), fabric);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.Pi / 6;
                Box(0.07f, drumH, 0.05f, x + Mathf.Sin(a) * (radius + 0.01f), y + drumH / 2, Mathf.Cos(a) * (radius + 0.01f), HullLook.Dull(hab.Strap), new Vector3(0, Mathf.RadToDeg(a), 0));
            }
            Cyl(radius * 0.72f, 0.06f, x, y + drumH + radius * 0.5f, 0, HullLook.Dull(hab.Strap), seg: 24);   // a strap ring round the dome
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) * Mathf.Pi / 3;
                var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                Porthole(new Vector3(x, y + drumH * 0.55f, 0) + n * radius, n, 0.13f, hood: false);
            }
            Cyl(0.2f, 0.12f, x, y + drumH + radius * 0.7f + 0.04f, 0, ViewStyle.HullWhite, seg: 12);
        }

        public void Paving(float w, float d, int rows)
        {
            const float brickL = 0.48f, brickW = 0.26f, gap = 0.03f, high = 0.05f;
            var tones = new[] { HullLook.Dull(ViewStyle.Hab.Paving), HullLook.Dull(ViewStyle.Hab.Paving.Lightened(0.08f)), HullLook.Dull(ViewStyle.Hab.Paving.Darkened(0.06f)) };
            for (int row = 0; row < rows; row++)
            {
                float off = 0.04f + row * (brickW + gap) + brickW / 2;
                foreach (var (len, alongX, across) in new[] { (w + 2 * off + brickW, true, -d / 2 - off), (w + 2 * off + brickW, true, d / 2 + off),
                                                             (d + 2 * off - brickW, false, -w / 2 - off), (d + 2 * off - brickW, false, w / 2 + off) })
                {
                    int n = Math.Max(1, (int)(len / (brickL + gap)));
                    float step = len / n, shift = row % 2 == 0 ? 0 : step / 2;
                    for (int i = 0; i < n; i++)
                    {
                        float a = -len / 2 + step * (i + 0.5f) + (i == n - 1 && shift > 0 ? 0 : shift);
                        var tone = tones[(i * 7 + row * 3 + (alongX ? 1 : 0)) % 3];
                        if (alongX) Box(step - gap, high, brickW, a, high / 2, across, tone);
                        else Box(brickW, high, step - gap, across, high / 2, a, tone);
                    }
                }
            }
        }

        public void PavingRing(float radius)
        {
            const float brickW = 0.3f, high = 0.05f;
            float mid = radius + brickW / 2;
            int n = Math.Max(8, (int)(2 * Mathf.Pi * mid / 0.5f));
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.Tau / n;
                var tone = HullLook.Dull(i % 3 == 0 ? ViewStyle.Hab.Paving.Lightened(0.08f) : ViewStyle.Hab.Paving);
                Box(2 * Mathf.Pi * mid / n - 0.03f, high, brickW, Mathf.Sin(a) * mid, high / 2, Mathf.Cos(a) * mid, tone, new Vector3(0, Mathf.RadToDeg(a), 0));
            }
        }

        public void PrintedShell(float radius, float y0, float top)
        {
            var print = ViewStyle.Hab.Print;
            const float layerH = 0.16f;
            int layers = Math.Max(4, (int)((top - y0) / layerH));
            float RadiusAt(float t) => radius * (1f + 0.07f * Mathf.Sin(Mathf.Pi * Mathf.Min(t * 1.6f, 1f))) * Mathf.Sqrt(Mathf.Max(0.05f, 1f - 0.82f * t * t));
            for (int i = 0; i < layers; i++)
            {
                float t0 = (float)i / layers, t1 = (float)(i + 1) / layers;
                float yA = y0 + (top - y0) * t0, yB = y0 + (top - y0) * t1;
                Put(new CylinderMesh { BottomRadius = RadiusAt(t0), TopRadius = RadiusAt(t1), Height = yB - yA, RadialSegments = 24, Rings = 1 },
                    T(0, (yA + yB) / 2, 0, default), HullLook.Dull(i % 2 == 0 ? print : print.Lightened(0.07f)));
            }
            float rt = RadiusAt(1f);
            Put(new SphereMesh { Radius = rt, Height = rt * 0.6f, IsHemisphere = true, RadialSegments = 20, Rings = 4 }, T(0, top, 0, default), HullLook.Dull(print));
            Windows.Add((new CylinderMesh { TopRadius = rt * 0.55f, BottomRadius = rt * 0.55f, Height = 0.04f, RadialSegments = 16, Rings = 1 }, T(0, top + rt * 0.6f, 0, default), ViewStyle.Kit.Dark));   // the skylight
            Cyl(rt * 0.62f, 0.05f, 0, top + rt * 0.6f - 0.02f, 0, ViewStyle.HullWhite, seg: 16);
            // the slot windows: tall and narrow, set into the shell where it is widest
            float yMid = y0 + (top - y0) * 0.32f, slotH = (top - y0) * 0.38f, rMid = RadiusAt(0.32f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.Pi / 2;
                var n = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var at = n * (rMid + 0.01f);
                Windows.Add((new BoxMesh { Size = new Vector3(0.22f, slotH, 0.06f) }, T(at.X, yMid, at.Z, new Vector3(0, Mathf.RadToDeg(a), 0)), ViewStyle.Kit.Dark));
                Box(0.32f, 0.06f, 0.1f, at.X, yMid + slotH / 2 + 0.03f, at.Z, ViewStyle.HullWhite, new Vector3(0, Mathf.RadToDeg(a), 0));
                Box(0.32f, 0.06f, 0.1f, at.X, yMid - slotH / 2 - 0.03f, at.Z, ViewStyle.HullWhite, new Vector3(0, Mathf.RadToDeg(a), 0));
            }
        }

        public void H1Kit(float y, float r, float shellStart, float half, int tier)
        {
            var k = ViewStyle.Kit;
            var hab = ViewStyle.Hab;
            Layer = Layers.Body;
            // the skid: two rails under the shell, cross members, saddles up to the hull, four legs on striped pads
            const float railZ = 1.35f, railY = 0.42f;
            float x0 = shellStart + 0.4f, x1 = half - 0.6f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(x1 - x0, 0.16f, 0.16f, (x0 + x1) / 2, railY, s * railZ, k.Dark.Lightened(0.1f));
                foreach (float x in new[] { x0 + 0.3f, x1 - 0.3f })
                {
                    Box(0.18f, railY, 0.18f, x, railY / 2, s * railZ, k.Dark.Lightened(0.1f));
                    Box(0.55f, 0.07f, 0.55f, x, 0.035f, s * railZ, k.Dark);
                    for (int i = 0; i < 3; i++) Box(0.11f, 0.075f, 0.56f, x - 0.18f + i * 0.18f, 0.04f, s * railZ, new Color(0.95f, 0.75f, 0.12f));   // hazard stripes
                }
                foreach (float x in new[] { -1.9f, 0.9f, 3.6f })
                    Box(0.35f, 0.32f, 0.2f, x, railY + 0.2f, s * (railZ - 0.08f), k.Dark.Lightened(0.2f));   // the saddles under the hull
            }
            foreach (float x in new[] { x0 + 0.3f, (x0 + x1) / 2, x1 - 0.3f }) Box(0.12f, 0.12f, 2 * railZ, x, railY, 0, k.Dark.Lightened(0.1f));
            if (tier >= 2) Paving(2 * half, 2 * r + 0.4f, rows: 2);
            Layer = Layers.Roof;
            // the portholes: three pairs down each side, clear of the orange band (0.25 to 1.55 m) and the panel rings
            foreach (float x in new[] { -2.7f, -0.6f, 2.2f, 3.9f })
                foreach (float s in new[] { -1f, 1f })
                {
                    float a = Mathf.DegToRad(14f);
                    var n = new Vector3(0, Mathf.Sin(a), s * Mathf.Cos(a));
                    Porthole(new Vector3(x, y, 0) + n * r, n, 0.24f, hood: tier >= 2);
                }
            float top = y + r;
            // the roof array (h1_roof_array, 10 m2): a framed panel tilted 15 degrees to the south on four posts, toward the far (dome) end
            float panelX = tier >= 3 ? 3.3f : 2.6f;
            foreach (float px in new[] { panelX - 1.7f, panelX + 1.7f })
                foreach (float pz in new[] { -0.7f, 0.7f })
                    Box(0.07f, 0.4f - pz * 0.25f, 0.07f, px, top - 0.05f + (0.4f - pz * 0.25f) / 2, pz, k.Steel);
            Box(4.0f, 0.06f, 2.5f, panelX, top + 0.33f, 0, HullLook.Glazed(ViewStyle.Solar.Panel), new Vector3(15, 0, 0));
            Box(4.08f, 0.04f, 2.58f, panelX, top + 0.3f, 0, ViewStyle.Solar.Frame, new Vector3(15, 0, 0));
            // the water tanks (the clean, dirty and brine lines' buffers) on a cradle, with the pipe run down the hull
            float tankX = tier >= 3 ? -3.0f : -2.2f;
            int tanks = tier >= 3 ? 1 : 2;
            for (int i = 0; i < tanks; i++)
            {
                float tz = tanks == 1 ? 0 : -0.45f + i * 0.9f;
                Cyl(0.32f, 1.1f, tankX, top + 0.3f, tz, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 16);
                Cyl(0.33f, 0.12f, tankX + 0.3f, top + 0.3f, tz, i == 0 ? k.Water : k.DirtyWater, new Vector3(0, 0, 90), seg: 16);
            }
            Box(1.2f, 0.08f, 1.3f, tankX, top - 0.02f, 0, k.Dark.Lightened(0.1f));
            Cyl(0.05f, 2.2f, tankX + 1.1f, top + 0.12f, 0.75f, k.Steel, new Vector3(0, 0, 90), seg: 6);
            // the whip and a small dish at the connector end; at T3 they stand on the loft
            float commsX = tier >= 3 ? -0.8f : -3.0f, commsY = tier >= 3 ? top + 0.75f + 1.4f * 0.35f : top;
            Cyl(0.03f, 1.5f, commsX, commsY + 0.75f, -0.6f, k.Steel, seg: 4);
            Cyl(0.07f, 0.35f, commsX + 0.4f, commsY + 0.17f, -0.55f, k.Steel, seg: 6);
            Put(new SphereMesh { Radius = 0.35f, Height = 0.2f, IsHemisphere = true, RadialSegments = 14, Rings = 3 },
                new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(215f), 0, 0)), new Vector3(commsX + 0.4f, commsY + 0.45f, -0.55f)), k.Pale.Lightened(0.3f));
            if (tier >= 3) Loft(-0.8f, top - 0.12f, 1.4f, 0.75f);
            // the porch lamp over the connector end, and one on the dome end
            LampBox(0.2f, 0.1f, 0.08f, shellStart + 0.4f, y + 1.55f, 1.25f, hab.Porch);
            LampBox(0.08f, 0.1f, 0.2f, half + 0.35f, y + 0.9f, 0, hab.Porch);
        }
    }
}
