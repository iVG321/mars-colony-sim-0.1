namespace MarsColony.View.Models;

/// <summary>
/// The buildings the M1 build menu adds: the grow module (the old game's Module greenhouse, asset pass 9, Models.Food.cs: racks of beds under
/// LED hoods in a white module hull), the wind turbine (the old T1 tilt-up tube tower, asset pass 12, Models.Outpost.cs, at this kind's real
/// rotor and hub height) and the cargo pad with its crates (old Models.Cargo.cs: the white ribbed crate with the orange band).
/// </summary>
public static partial class Models
{
    private static readonly Color FoodSoil = new(0.24f, 0.18f, 0.14f), FoodLeaf = new(0.26f, 0.52f, 0.20f), FoodLeafYoung = new(0.45f, 0.68f, 0.30f),
        FoodLed = new(0.92f, 0.30f, 0.78f);
    private static readonly Color OutBlade = new(0.93f, 0.93f, 0.91f), OutOrange = new(0.95f, 0.53f, 0.14f);
    private static readonly Color CgWhite = new(0.88f, 0.87f, 0.84f), CgRib = new(0.78f, 0.77f, 0.74f), CgFrame = new(0.3f, 0.31f, 0.33f),
        CgOrange = new(0.93f, 0.48f, 0.14f), CgLabel = new(0.95f, 0.95f, 0.93f), CgSteel = new(0.56f, 0.56f, 0.55f), PadDeck = new(0.47f, 0.41f, 0.36f), PadPaint = new(0.95f, 0.80f, 0.25f);

    // ---- the grow module ------------------------------------------------------------------------------------------------------------------

    private static void GrowModule(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        const float t = KitWallT;
        float y = KitFloorM;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        // each long wall's rack runs from the end wall to the side door's aisle, two tiers (old GreenBeds, Module form)
        float half = w / 2 - t - 0.15f - 0.75f;
        foreach (float z in new[] { -d / 2 + t + 0.4f, d / 2 - t - 0.4f })
            foreach (float x in new[] { -(0.75f + half / 2), 0.75f + half / 2 })
                foreach (float by in new[] { 0.48f, 1.32f })
                {
                    p.Box(half, 0.12f, 0.6f, x, y + by - 0.06f, z, c.Tray);                    // the tray
                    p.Box(half - 0.06f, 0.03f, 0.54f, x, y + by + 0.005f, z, FoodSoil);        // the root bed
                    for (float lx = x - half / 2 + 0.2f; lx < x + half / 2 - 0.1f; lx += 0.32f)   // the crop: potato haulm in rows
                        p.Box(0.26f, 0.22f, 0.44f, lx, y + by + 0.13f, z, ((int)(lx * 7) & 1) == 0 ? FoodLeaf : FoodLeafYoung);
                    foreach (float px in new[] { x - half / 2 + 0.03f, x + half / 2 - 0.03f })
                        p.Box(0.05f, 0.84f, 0.05f, px, y + by - 0.06f, z - 0.27f, c.Frame);     // the rack's posts
                    p.Box(half, 0.06f, 0.6f, x, y + by + 0.72f, z, k.Dark);                     // the LED hood
                    p.Box(half - 0.1f, 0.015f, 0.5f, x, y + by + 0.685f, z, FoodLed);          // its light
                }
        p.Layer = KitParts.Layers.Body;
        p.ModuleHull(w, d, h, windows: false);
        // the roof kit: the heat-rejection box with its fans, the nutrient tank lying on the roof and the condensate line
        p.Layer = KitParts.Layers.Roof;
        float rx = w / 2 - 1.1f, across = Mathf.Min(w, d);
        p.Box(1.3f, 0.45f, across * 0.5f, rx, h + 0.2f, 0, k.Pale);
        foreach (float fz in new[] { -across * 0.12f, across * 0.12f })
        {
            p.Cyl(0.24f, 0.05f, rx, h + 0.45f, fz, k.Dark, seg: 14);
            p.Cyl(0.06f, 0.06f, rx, h + 0.47f, fz, k.Steel, seg: 8);
        }
        p.Box(1.32f, 0.06f, across * 0.5f + 0.02f, rx, h + 0.02f, 0, p.Accent);
        p.Cyl(0.28f, 0.7f, -w / 2 + 1.0f, h + 0.05f, 0, k.Pale, new Vector3(0, 0, 90), seg: 14);
        p.Cyl(0.285f, 0.1f, -w / 2 + 1.0f, h + 0.05f, 0, p.Accent, new Vector3(0, 0, 90), seg: 14);
        p.Cyl(0.04f, w - 3.0f, 0, h - 0.02f, across * 0.18f, k.Steel, new Vector3(0, 0, 90), seg: 6);
        // the grow light through the hull's glazing: a magenta ribbon each side, the module's tell at night
        foreach (float s in new[] { -1f, 1f })
            p.Windows.Add((new BoxMesh { Size = new Vector3(w - 2.4f, 0.32f, 0.05f) }, new Transform3D(Basis.Identity, new Vector3(0, KitWallM + 0.45f, s * (d / 2 - 0.22f))), FoodLed.Darkened(0.35f)));
        p.Layer = KitParts.Layers.Body;
        p.Floor = (new Vector3(0, 0, 0), 0.4f);
    }

    // ---- the wind turbine -----------------------------------------------------------------------------------------------------------------

    /// <summary>The variant carries the rotor: "r10h20" is a 10 m blade on a 20 m hub (from the kind's generator part in data).</summary>
    public static string TurbineVariant(double rotorM, double hubM) => FormattableString.Invariant($"r{rotorM:0.##}h{hubM:0.##}");

    private static void WindTurbine(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        var k = ViewStyle.Kit;
        float r = 10f, hubY = 20f;
        if (p.Variant is { } v && v.StartsWith('r') && v.IndexOf('h') is int at and > 1)
        {
            r = float.Parse(v[1..at], System.Globalization.CultureInfo.InvariantCulture);
            hubY = float.Parse(v[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        }
        float girth = Mathf.Max(1f, hubY / 12f);
        // the tower: a tapered tube on its hinge plate (tilt-up), guyed to the footprint's corners
        p.Box(0.9f * girth, 0.12f, 0.9f * girth, 0, 0.06f, 0, s.Skid);
        p.Box(0.1f, 0.3f, 0.36f, 0, 0.27f, 0, s.Dark);
        p.Cyl(0.17f * girth, hubY - 0.3f, 0, 0.12f + (hubY - 0.3f) / 2, 0, s.Shell, topR: 0.17f * girth * 0.6f, seg: 12);
        foreach (var (ax, az) in new[] { (-w / 2 + 0.3f, -d / 2 + 0.2f), (w / 2 - 0.3f, -d / 2 + 0.2f), (-w / 2 + 0.3f, d / 2 - 0.2f), (w / 2 - 0.3f, d / 2 - 0.2f) })
        {
            p.Strut(new Vector3(0, hubY * 0.66f, 0), new Vector3(ax, 0.1f, az), 0.025f, s.Dark);
            p.Box(0.22f, 0.12f, 0.22f, ax, 0.06f, az, s.Dark);
        }
        // the nacelle and its ring generator, facing south (the default camera)
        float n = Mathf.Max(1f, r / 5f);
        p.Cyl(0.16f * n, 0.35f * n, 0, hubY - 0.22f * n, 0.05f * n, s.Dark, seg: 12);
        p.Box(0.36f * n, 0.34f * n, 0.9f * n, 0, hubY, -0.05f * n, s.Shell);
        p.Cyl(0.46f * n, 0.32f * n, 0, hubY, 0.36f * n, s.Shell, new Vector3(90, 0, 0), seg: 24);
        p.Cyl(0.47f * n, 0.05f * n, 0, hubY, 0.36f * n, OutOrange, new Vector3(90, 0, 0), seg: 24);
        // the rotor: three blades and the spinner, turning while the turbine runs
        float hubZ = 0.6f * n;
        int rotor = p.Parts.Count;
        p.Ball(0.3f * n, 0, hubY, hubZ, OutBlade);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f + 15f;
            var dir = new Vector3(Mathf.Sin(Mathf.DegToRad(a)), Mathf.Cos(Mathf.DegToRad(a)), 0);
            var mid = new Vector3(0, hubY, hubZ) + dir * (r * 0.5f + 0.15f * n);
            p.Box(0.5f * n * 0.8f, r, 0.08f * n, mid.X, mid.Y, mid.Z, OutBlade, new Vector3(0, 8, -a));
            p.Box(0.08f, r * 0.08f, 0.09f * n, mid.X + dir.X * r * 0.44f, mid.Y + dir.Y * r * 0.44f, mid.Z, OutOrange, new Vector3(0, 0, -a));   // the tip mark
        }
        p.MakeRotor(rotor, new Vector3(0, hubY, hubZ), 5f / r);   // about 30 turns a minute for a 10 m blade, quicker for a small one
        // the converter cabinet at the foot, and the cable to it
        float cx = w / 2 - 0.75f;
        p.Strut(new Vector3(0.12f, 0.25f, 0.1f), new Vector3(cx - 0.3f, 0.2f, 0.25f), 0.03f, s.Dark);
        p.Box(0.7f, 1.0f, 0.5f, cx, 0.5f, 0.25f, k.Pale);
        p.Box(0.72f, 0.06f, 0.52f, cx, 1.03f, 0.25f, p.Accent);
        p.Lamp(0.12f, 0, hubY + 0.25f * n, -0.4f * n, ViewStyle.Command.Beacon);
    }

    // ---- the cargo pad --------------------------------------------------------------------------------------------------------------------

    private static void CargoPad(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        // a graded, rolled regolith pad with a steel kerb and yellow corner marks; the crates on it are drawn by the view from the pad's kit stores
        p.Box(w, 0.08f, d, 0, 0.04f, 0, PadDeck);
        foreach (float s in new[] { -1f, 1f })
        {
            p.Box(w + 0.1f, 0.14f, 0.12f, 0, 0.07f, s * (d / 2), k.Steel);
            p.Box(0.12f, 0.14f, d, s * (w / 2), 0.07f, 0, k.Steel);
        }
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                p.Box(1.0f, 0.02f, 0.12f, sx * (w / 2 - 0.65f), 0.09f, sz * (d / 2 - 0.2f), PadPaint);
                p.Box(0.12f, 0.02f, 1.0f, sx * (w / 2 - 0.2f), 0.09f, sz * (d / 2 - 0.65f), PadPaint);
            }
        // a light mast at one corner, so the pad reads at night
        p.Cyl(0.05f, 3.2f, -w / 2 + 0.4f, 1.6f, -d / 2 + 0.4f, k.Steel, seg: 6);
        p.LampBox(0.3f, 0.12f, 0.2f, -w / 2 + 0.4f, 3.25f, -d / 2 + 0.4f, ViewStyle.Command.Flood);
    }

    /// <summary>A vehicle charging pad: its footprint is the bay and the straight lane in (nothing may be built on it). A rolled lane with
    /// dashed edges, a sintered bay slab at the far end (sim +y, model -z) with a stop bar, and the charging post beside the bay.</summary>
    private static void ChargingPad(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        float bay = Math.Min(8f, d * 0.3f), bayZ = -d / 2 + bay / 2;
// the lane itself is the ground, scuffed flat by the wheels (BaseSheet)
        for (float z = -d / 2 + bay + 1f; z < d / 2 - 1f; z += 3f)
            foreach (float s in new[] { -1f, 1f })
                p.Box(0.12f, 0.02f, 1.5f, s * (w / 2 - 0.3f), 0.04f, z, PadPaint);
        p.Box(w, 0.1f, bay, 0, 0.05f, bayZ, PadDeck);
        p.Box(w - 0.6f, 0.02f, 0.25f, 0, 0.11f, -d / 2 + bay - 0.2f, PadPaint);
        foreach (float s in new[] { -1f, 1f }) p.Box(0.12f, 0.14f, bay, s * (w / 2), 0.07f, bayZ, k.Steel);
        // the post: a cabinet on the bay's left with its cable boom
        p.Box(0.6f, 1.4f, 0.5f, -w / 2 - 0.5f, 0.7f, bayZ - bay * 0.2f, k.Steel);
        p.Box(0.5f, 0.3f, 0.06f, -w / 2 - 0.5f, 1.1f, bayZ - bay * 0.2f + 0.27f, PadPaint);
        p.Box(1.2f, 0.06f, 0.06f, -w / 2, 1.35f, bayZ - bay * 0.2f, k.Steel);
        p.Cyl(0.05f, 3.0f, w / 2 + 0.3f, 1.5f, -d / 2 + 0.3f, k.Steel, seg: 6);
        p.LampBox(0.3f, 0.12f, 0.2f, w / 2 + 0.3f, 3.05f, -d / 2 + 0.3f, ViewStyle.Command.Flood);
    }

    private static ArrayMesh? _crate;

    /// <summary>One kit crate (old Models.Cargo.cs), 0.9 x 0.75 x 0.9 m: white with a ribbed face, a frame on its edges and the orange band.
    /// Its origin is the middle of its foot.</summary>
    public static ArrayMesh Crate()
    {
        if (_crate != null) return _crate;
        // a flight case: a ribbed tub and its lid, corner castings to stack and lash it by, clips along the seam, slots for a fork under it
        const float W = 0.92f, H = 0.75f, D = 0.92f, Seam = 0.20f;
        var parts = new List<(Mesh, Transform3D, Color)>();
        void Box(float x, float y, float z, float ax, float ay, float az, Color c) => parts.Add((new BoxMesh { Size = new Vector3(x, y, z) }, new Transform3D(Basis.Identity, new Vector3(ax, ay, az)), c));
        Box(W - 0.05f, H - Seam - 0.09f, D - 0.05f, 0, 0.07f + (H - Seam - 0.09f) / 2, 0, CgWhite);       // the tub
        Box(W - 0.03f, Seam - 0.02f, D - 0.03f, 0, H - Seam / 2, 0, CgWhite.Lightened(0.15f));               // the lid
        Box(W - 0.09f, 0.03f, D - 0.09f, 0, H - Seam - 0.005f, 0, CgFrame);                                    // the seal between them
        Box(W - 0.26f, 0.012f, D - 0.26f, 0, H + 0.002f, 0, CgRib);                                             // a tread plate on top, its label
        Box(0.34f, 0.006f, 0.20f, -0.08f, H + 0.010f, 0.12f, CgLabel);
        Box(0.10f, 0.007f, 0.20f, 0.17f, H + 0.010f, 0.12f, CgOrange);
        foreach (float s in Sides)
        {
            Box(W - 0.10f, 0.07f, 0.14f, 0, 0.035f, s * (D / 2 - 0.09f), CgFrame);                             // skids, the fork's slots between them
            foreach (float t in Sides)
            {
                Box(0.10f, 0.10f, 0.10f, s * (W / 2 - 0.05f), 0.05f, t * (D / 2 - 0.05f), CgFrame);
                Box(0.10f, 0.08f, 0.10f, s * (W / 2 - 0.05f), H - 0.035f, t * (D / 2 - 0.05f), CgFrame);
                Box(0.055f, H - 0.14f, 0.055f, s * (W / 2 - 0.03f), H / 2, t * (D / 2 - 0.03f), CgFrame);      // the posts
            }
        }
        for (int face = 0; face < 4; face++)
        {
            var turn = new Basis(Vector3.Up, face * Mathf.Pi / 2);
            void On(float x, float y, float deep, float ax, float ay, float outM, Color c) => parts.Add((new BoxMesh { Size = new Vector3(x, y, deep) }, new Transform3D(turn, turn * new Vector3(ax, ay, W / 2 - 0.025f + outM)), c));
            for (int i = -2; i <= 2; i++) On(0.05f, H - Seam - 0.15f, 0.025f, i * 0.155f, 0.09f + (H - Seam - 0.09f) / 2, 0.005f, CgRib);
            On(W - 0.12f, 0.085f, 0.008f, 0, 0.36f, 0.018f, CgOrange);
            foreach (float s in Sides) { On(0.07f, 0.11f, 0.03f, s * 0.24f, H - Seam, 0.015f, CgSteel); On(0.05f, 0.03f, 0.04f, s * 0.24f, H - Seam + 0.05f, 0.018f, CgFrame); }
            if (face % 2 == 0) { On(0.22f, 0.03f, 0.03f, 0, 0.22f, 0.035f, CgFrame); foreach (float s in Sides) On(0.03f, 0.06f, 0.04f, s * 0.10f, 0.235f, 0.02f, CgFrame); }   // a handle at each end
            else On(0.24f, 0.15f, 0.008f, 0.12f, 0.20f, 0.018f, CgLabel);
        }
        return _crate = MeshMerge.Build(parts);
    }

    private sealed partial class KitParts
    {
        /// <summary>A thin rod from a to b (guy wires, cables).</summary>
        public void Strut(Vector3 a, Vector3 b, float r, Color c)
        {
            var dir = (b - a).Normalized();
            var basis = dir.IsEqualApprox(Vector3.Up) ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, dir));
            Put(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = a.DistanceTo(b), RadialSegments = 4, Rings = 1 },
                new Transform3D(Turn * basis, Turn * ((a + b) / 2)), c);
        }
    }
}
