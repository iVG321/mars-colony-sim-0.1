namespace MarsColony.View.Models;

/// <summary>
/// The buildings the M1 build menu adds: the grow module (the old game's Module greenhouse, asset pass 9, Models.Food.cs: racks of beds under
/// LED hoods in a white module hull) and the cargo pad with its crates (old Models.Cargo.cs: the white ribbed crate with the orange band).
/// </summary>
public static partial class Models
{
    private static readonly Color FoodSoil = new(0.24f, 0.18f, 0.14f), FoodLed = new(0.92f, 0.30f, 0.78f);
    private static readonly Color OutOrange = new(0.95f, 0.53f, 0.14f);
    private static readonly Color CgWhite = new(0.88f, 0.87f, 0.84f), CgRib = new(0.78f, 0.77f, 0.74f), CgFrame = new(0.3f, 0.31f, 0.33f),
        CgOrange = new(0.93f, 0.48f, 0.14f), CgLabel = new(0.95f, 0.95f, 0.93f), CgSteel = new(0.56f, 0.56f, 0.55f);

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
                    p.Box(half - 0.06f, 0.03f, 0.54f, x, y + by + 0.005f, z, FoodSoil);        // the root bed (the potatoes on it: Models.Crops.cs)
                    foreach (float px in new[] { x - half / 2 + 0.03f, x + half / 2 - 0.03f })
                        p.Box(0.05f, 0.84f, 0.05f, px, y + by - 0.06f, z - 0.27f, c.Frame);     // the rack's posts
                    p.Box(half - 0.02f, 0.06f, 0.58f, x, y + by + 0.69f, z, k.Dark);             // the LED hood, under the next tray
                    p.Box(half - 0.1f, 0.015f, 0.5f, x, y + by + 0.655f, z, FoodLed);          // its light
                }
        p.Layer = KitParts.Layers.Body;
        GrowHull(p, w, d, h);   // Models.Cabins.cs
        p.Layer = KitParts.Layers.Body;
        CutOpen(p, CutSpec.Strapped(w, d, h) with { Into = 0.09f, IntoTop = 0.09f, AllWhole = true, Deck = new Color(0.46f, 0.52f, 0.46f) }, (on, _) => GreenDress(on, w, d, ends: true));
        p.Floor = (new Vector3(0, 0, 0), 0.4f);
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
        static readonly ArrayMesh[] s_flakes = Enumerable.Range(0, 5).Select(k => MarsColony.View.Stones.Flake(ViewStyle.PebbleSeed + 700 + (ulong)k, 6)).ToArray();
        /// <summary>A stone of about radius r lying there, as the loose ones on the plain are; its number turns and shapes it.</summary>
        public void Stone(int own, float r, Vector3 at, Color c) =>
            Mesh(s_flakes[own % s_flakes.Length], new Transform3D(new Basis(Vector3.Up, own * 2.4f) * new Basis(Vector3.Right, 0.16f * Mathf.Sin(own * 1.7f)) * Basis.FromScale(new Vector3(r, r * (0.4f + 0.4f * (own * 0.618f % 1f)), r * 0.8f)), at), c);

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
