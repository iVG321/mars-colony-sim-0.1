namespace MarsColony.View.Models;

/// The habitats (asset pass 2, Ivo 2026-12-06: "proper individual 3D assets for every building, tiers 1/2/3"): H1 (<c>cylinder</c>), the habitat
/// module (<c>habitat_room</c>, habitat_8) and the habitat pod (<c>pod_room</c>, habitat_probe).
public static partial class Models
{
    private static readonly Dictionary<int, (KitBake Baked, KitParts Parts)> H1Kit = new();
    private static readonly Dictionary<string, (ArrayMesh Mesh, CutRoom Room)> H1Cut = new(StringComparer.Ordinal);

    private static Model Habitat(Color accent, int tier)
    {
        var s = ViewStyle.Habitat;
        var m = new Model();
        const float y = 2.6f, r = 2.3f, half = 5.5f, shellStart = -3.6f;
        var alongX = new Vector3(0, 0, 90);
        float shell = half - shellStart;
        // both ends are flat and stop at the footprint, with room for the hatch in a collar that ends on its line: a dome stood 1.1 m into whatever docked there
        const float endM = 0.34f, shellEnd = half - endM;
        Shell(m, shellEnd);
        // the hull from its west end to x. The room cut open runs on to the footprint's line, where the next room's wall is
        void Shell(Model to, float end)
        {
            float len = end - shellStart;
            to.Add(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = len, RadialSegments = 32 }, ViewStyle.CrewRoof(accent), new Vector3(shellStart + len / 2, y, 0), alongX, body: true, roof: true);   // tinted by the category (review 2026-11-16)
            // the category's band round the middle, between two of the dark frames the sheets are bolted to; one more at each end
            void Ring(float x, float wide, float proud, Color c, bool tints) =>
                to.Add(new CylinderMesh { TopRadius = r + proud, BottomRadius = r + proud, Height = wide, RadialSegments = 32, Rings = 1 }, c, new Vector3(x, y, 0), alongX, body: tints, roof: true);
            Ring(0.9f, 0.34f, 0.04f, accent, false);
            foreach (float x in new[] { 0.68f, 1.12f, shellStart + 0.1f, end - 0.10f }) Ring(x, x is > 0 and < 2 ? 0.09f : 0.16f, 0.06f, ViewStyle.HullFrame, true);   // the last one stops short of the shell's end: two discs in one plane flicker
            ShellStrip(to, accent, r, y, shellStart + len / 2, len, alongX: true);
            foreach (float x in new[] { -1.6f, 3.0f }) Ring(x, 0.12f, 0.03f, ViewStyle.CrewRoof(accent).Darkened(0.1f), true);
        }
        // the connector tube and its dark ring on the west end
        m.Add(new CylinderMesh { TopRadius = 1.3f, BottomRadius = 1.3f, Height = shellStart + half - 0.2f }, s.Shell, new Vector3((shellStart - half + 0.2f) / 2, y, 0), alongX, body: true, roof: true);
        m.Add(new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.6f, Height = 0.28f }, s.Dark, new Vector3(-half + 0.31f, y, 0), alongX, roof: true);
        // a hatch in each end, sunk in its collar: a pale door with a rim, a wheel to turn and a small window; nothing of it stands past the footprint
        foreach (float side in Sides)
        {
            void Disc(float radius, float thick, float deep, Color c) =>
                m.Add(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = thick, RadialSegments = 32 }, c, new Vector3(side * (half - deep), y, 0), alongX, roof: true);
            m.Add(new TorusMesh { InnerRadius = 1.28f, OuterRadius = 1.28f + endM, Rings = 40, RingSegments = 12 }, s.Dark, new Vector3(side * (half - endM / 2), y, 0), alongX, roof: true);
            Disc(1.32f, 0.10f, 0.17f, s.Shell);
            Disc(0.98f, 0.06f, 0.11f, s.Shell.Darkened(0.12f));
            m.Add(new TorusMesh { InnerRadius = 0.26f, OuterRadius = 0.33f, Rings = 24, RingSegments = 6 }, ViewStyle.Kit.Steel, new Vector3(side * (half - 0.045f), y - 0.1f, 0), alongX, roof: true);
            foreach (float turn in new[] { 0f, 60f, 120f }) m.Add(new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.58f) }, ViewStyle.Kit.Steel, new Vector3(side * (half - 0.05f), y - 0.1f, 0), new Vector3(turn, 0, 0), roof: true);
            m.Add(new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.16f, Height = 0.05f, RadialSegments = 16 }, s.Dark, new Vector3(side * (half - 0.07f), y + 0.55f, 0), alongX, roof: true, surface: HullLook.Glass);
        }
        // with the roof off the tube goes with it, or its end hangs in the air like a wheel: the way through shows as a low-walled landing instead
        float deck = y - r + 0.12f, from = -half + 0.05f, tube = shellStart - from;
        float rim = View.Inside.Book.Rooms.ContainsKey("habitat_h1") ? View.Inside.Book.SillM - 0.03f : ViewStyle.CutRimM;   // as low as the sill of the room it leads into
        void Low(float sx, float sy, float sz, float x, float up, float z, Color c) => m.AddCutShell(new BoxMesh { Size = new Vector3(sx, sy, sz) }, c, new Vector3(x, up, z));
        Low(tube, 0.12f, 2.2f, from + tube / 2, deck - 0.06f, 0, ViewStyle.CutDeck);
        foreach (float side in Sides)
        {
            Low(tube, rim, 0.12f, from + tube / 2, deck + rim / 2, side * 1.14f, ViewStyle.CrewWall(accent));
            Low(tube, 0.06f, 0.16f, from + tube / 2, deck + rim, side * 1.14f, ViewStyle.CutEdge);
            Low(0.16f, rim + 0.1f, 0.5f, from + 0.07f, deck + rim / 2, side * 0.98f, ViewStyle.HullFrame);
        }
        Low(0.10f, 0.02f, 1.4f, from + 0.22f, deck + 0.01f, 0, ViewStyle.Shop.Crane);
        // the power and data junction on the ground, tucked under the shell's front corner
        m.Add(new BoxMesh { Size = new Vector3(0.9f, 0.7f, 0.7f) }, s.Junction, new Vector3(4.7f, 0.35f, 2.0f), roof: true);
        // the tier's kit, baked once per tier
        if (!H1Kit.TryGetValue(tier, out var made))
        {
            var p = new KitParts(accent) { Tier = tier };
            p.H1Kit(y, r, shellStart, shellEnd, half, tier);
            made = H1Kit[tier] = (new KitBake
            {
                Body = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures), Roof = p.Roof.Count > 0 ? MeshMerge.Build(p.Roof) : null,
                Windows = p.Windows.Count > 0 ? MeshMerge.Build(p.Windows) : null, Lamps = p.Lamps.Count > 0 ? MeshMerge.Build(p.Lamps) : null,
                Places = new(),
            }, p);
        }
        var kit = made.Baked;
        m.AddKitMesh(kit.Body, accent, body: true);
        if (kit.Roof is { } roof) m.AddKitMesh(roof, accent, body: true, roof: true);
        if (kit.Windows is { } windows) m.AddKitMesh(windows, accent, body: false, roof: true, window: true);
        if (kit.Lamps is { } lamps) m.AddKitMesh(lamps, accent, body: false, roof: true, lamp: true);
        // the floor plate on the shell's bottom, shown in a cutaway
        float floorY = y - r + 0.12f;
        var furniture = new List<(Mesh, Transform3D, Color)>();
        int beds = HabitatInside(m, floorY, furniture);
        if (View.Inside.Book.Rooms.GetValueOrDefault("habitat_h1") is { } look)
        {
            string key = $"{tier}|{accent.ToHtml()}";
            if (!H1Cut.TryGetValue(key, out var cut))
            {
                var whole = new Model();
                Shell(whole, half);
                H1Cut[key] = cut = CutQuarters(look, accent, whole.Parts, made.Parts, furniture, beds, floorY + 0.005f, (shellStart + half) / 2, shell / 2, r, y);
            }
            m.Parts.Add(new ModelPart(cut.Mesh, Transform3D.Identity, null, PartLayer.Floor, 0f) { Room = cut.Room }); m.Doors.AddRange(made.Parts.Doors);
            m.AddKitMesh(MeshMerge.Build([.. furniture, (new BoxMesh { Size = new Vector3(shell - 0.02f, 0.12f, 2 * r - 0.3f) }, new Transform3D(Basis.Identity, new Vector3(shellStart + shell / 2, floorY - 0.06f, 0)), ViewStyle.CutDeck)]), accent, body: true, floor: true, openSite: true);
            return m;
        }
        m.AddFurniture(furniture);
        m.AddFloor(new BoxMesh { Size = new Vector3(shell - 0.02f, 0.12f, 2 * r - 0.3f) }, ViewStyle.WorldTextures ? ViewStyle.CutDeck : s.Dark, new Vector3(shellStart + shell / 2, y - r + 0.06f, 0));
        if (ViewStyle.WorldTextures)   // the lower hull stays in a cutaway, cut ViewStyle.CutRimM above the floor
            m.AddCutShell(CutHull(shell, r - 0.15f, ViewStyle.CutRimM), ViewStyle.CrewWall(accent), new Vector3(shellStart + shell / 2, y - r + 0.12f, 0));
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
            float bandX = Mathf.Min(Mathf.Max(length / 4, 1.3f), length / 2 - 0.55f);
            HullFrames(profile, normals, Turn, length, bandX, hull);
            // the portholes: round, low on each curve, clear of the side doors' collars (T2 on), the bands and the stripes
            const float portR = 0.21f;
            float a = Mathf.DegToRad(28f);
            for (float x = -length / 2 + 0.55f; x <= length / 2 - 0.5f; x += 0.62f)
            {
                if (tier >= 2 && Mathf.Abs(x) < KitDoorM / 2 + 0.3f) continue;
                if (Mathf.Abs(Mathf.Abs(x) - bandX) < 0.45f) continue;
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

        public void H1Kit(float y, float r, float shellStart, float shellEnd, float half, int tier)
        {
            var k = ViewStyle.Kit;
            var hab = ViewStyle.Hab;
            Layer = Layers.Body;
            // the skid: two rails under the shell, cross members, saddles up to the hull, four legs on striped pads
            const float railZ = 1.35f, railY = 0.28f;   // clear of the deck
            float x0 = shellStart + 0.4f, x1 = half - 0.6f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(x1 - x0, 0.16f, 0.16f, (x0 + x1) / 2, railY, s * railZ, k.Dark.Lightened(0.1f));
                foreach (float x in new[] { x0 + 0.3f, x1 - 0.3f })
                {
                    Box(0.18f, railY - 0.02f, 0.18f, x, railY / 2 - 0.01f, s * railZ, k.Dark.Lightened(0.1f));
                    Box(0.55f, 0.07f, 0.55f, x, 0.035f, s * railZ, k.Dark);
                    for (int i = 0; i < 3; i++) Box(0.11f, 0.075f, 0.56f, x - 0.18f + i * 0.18f, 0.04f, s * railZ, new Color(0.95f, 0.75f, 0.12f));   // hazard stripes
                }
                Layer = Layers.Roof;
                foreach (float x in new[] { -1.9f, 0.9f, 3.6f })
                    Box(0.35f, 0.46f, 0.2f, x, railY + 0.27f, s * (railZ - 0.08f), k.Dark.Lightened(0.2f));   // the saddles under the hull go with it, or they stand up through the deck
                Layer = Layers.Body;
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
            // the roof array (h1_roof_array, 10 m2): a framed panel tilted 15 degrees to the south on four posts, toward the east end
            float panelX = tier >= 3 ? 3.3f : 2.6f;
            foreach (float px in new[] { panelX - 1.7f, panelX + 1.7f })
                foreach (float pz in new[] { -0.7f, 0.7f })
                    Box(0.07f, 0.4f - pz * 0.25f, 0.07f, px, top - 0.05f + (0.4f - pz * 0.25f) / 2, pz, k.Steel);
            H1Dress(y, r, shellStart, shellEnd, panelX, top);   // Models.Outdoor.cs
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
            // the porch lamp over the connector end, and one over the hatch in the other
            LampBox(0.2f, 0.1f, 0.08f, shellStart + 0.4f, y + 1.55f, 1.25f, hab.Porch);
            LampBox(0.08f, 0.1f, 0.2f, shellEnd + 0.04f, y + 1.85f, 0, hab.Porch);
        }
    }
}
