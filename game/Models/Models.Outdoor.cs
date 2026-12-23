using Godot;

namespace MarsColony.View.Models;

/// <summary>The model pass, outdoor works: the machines and yards that stood plainest beside the paintings, on the plan their placeholders had.</summary>
public static partial class Models
{
    /// <summary>The atmosphere processor (docs/art-target/atmosphere_processor.png): a white cabinet with its corners cut off, open to the south on three gas bottles
    /// under a row of screens, the filter tower beside them, the radiator grille on its east side, the vent for the carbon dioxide behind.</summary>
    private static void AtmosphereCabinet(KitParts p, float w, float d, float h)
    {
        var s = ViewStyle.AirLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float deck = p.Bed(w, d), hw = w / 2 - 0.08f, back = -d / 2 + 0.10f, front = d / 2 - 0.14f, high = 1.86f, mid = (front + back) / 2, deep = front - back, set = 0.62f;
        float x0 = -hw + 0.56f, x1 = hw - 0.17f, open = x1 - x0, ox = (x0 + x1) / 2, wall = front - set;
        // the body in its pieces round the opening, one cut roof over all of them
        p.Mesh(CutBox((hw, (wall - back) / 2, 0.10f, 0), (hw, (wall - back) / 2, 0.10f, high - 0.2f)), new Transform3D(Basis.Identity, new Vector3(0, deck, (wall + back) / 2)), white);
        p.Mesh(CutBox((0.28f, set / 2 + 0.04f, 0.09f, 0), (0.28f, set / 2 + 0.04f, 0.09f, high - 0.2f)), new Transform3D(Basis.Identity, new Vector3(-hw + 0.28f, deck, front - set / 2 - 0.04f)), white);
        p.Mesh(CutBox((0.085f, set / 2 + 0.04f, 0.03f, 0), (0.085f, set / 2 + 0.04f, 0.03f, high - 0.2f)), new Transform3D(Basis.Identity, new Vector3(hw - 0.085f, deck, front - set / 2 - 0.04f)), white);
        p.Mesh(CutBox((hw + 0.03f, deep / 2 + 0.03f, 0.14f, 0), (hw + 0.03f, deep / 2 + 0.03f, 0.14f, 0.16f), (hw - 0.12f, deep / 2 - 0.12f, 0.12f, 0.30f)), new Transform3D(Basis.Identity, new Vector3(0, deck + high - 0.24f, mid)), white);
        foreach (float y in new[] { 0.03f, high - 0.25f }) foreach (float z in new[] { back - 0.005f, front + 0.005f }) p.Box(2 * hw - 0.24f, 0.06f, 0.03f, 0, deck + y, z, f);
        // inside the opening: a dark back, a shelf, the bottles, pipes over them, the screens
        p.Box(open, high - 0.24f, 0.03f, ox, deck + (high - 0.24f) / 2, wall + 0.02f, WorksBlack);
        p.Box(open, 0.05f, set, ox, deck + 0.03f, front - set / 2 - 0.02f, f);
        for (int i = 0; i < 3; i++)
        {
            float x = x0 + 0.20f + i * 0.30f, z = front - 0.26f;
            p.Cyl(0.125f, 0.86f, x, deck + 0.49f, z, i == 1 ? white : white.Darkened(0.10f), seg: 18);
            p.Mesh(new SphereMesh { Radius = 0.125f, Height = 0.14f, IsHemisphere = true, RadialSegments = 18, Rings = 4 }, new Transform3D(Basis.Identity, new Vector3(x, deck + 0.92f, z)), white.Darkened(0.05f));
            p.Cyl(0.131f, 0.10f, x, deck + 0.62f, z, i < 2 ? clip : s.BufferBand, seg: 18); p.Cyl(0.131f, 0.03f, x, deck + 0.24f, z, f, seg: 18);
            p.Cyl(0.035f, 0.12f, x, deck + 1.10f, z, steel, seg: 8);
            p.Cyl(0.055f, 0.03f, x, deck + 1.13f, z + 0.05f, clip, new Vector3(90, 0, 0), seg: 10);
        }
        p.Pipe(0.03f, steel, new Vector3(x0 + 0.10f, deck + 1.17f, front - 0.26f), new Vector3(x1 - 0.12f, deck + 1.17f, front - 0.26f), new Vector3(x1 - 0.12f, deck + 0.10f, front - 0.26f));
        for (int i = 0; i < 4; i++) p.Cyl(0.052f, 0.05f, x1 - 0.12f, deck + 0.22f + i * 0.24f, front - 0.26f, i % 2 == 0 ? clip : f, seg: 12);
        p.Box(open, 0.34f, 0.24f, ox, deck + 1.42f, front - 0.36f, f);
        for (int i = 0; i < 4; i++)
        {
            float sw = (open - 0.12f) / 4;
            p.Box(sw - 0.05f, 0.18f + 0.05f * (i % 2), 0.03f, x0 + 0.06f + (i + 0.5f) * sw, deck + 1.42f, front - 0.235f, new Color(0.11f + 0.13f * i, 0.32f, 0.36f, 0.12f));
        }
        // the filter tower's door: a tall grille, a lit slot over it, clips on its edge
        float tx = -hw + 0.28f, face = front + 0.005f;
        p.Box(0.30f, 0.92f, 0.03f, tx, deck + 0.72f, face, f);
        for (int i = 0; i < 9; i++) p.Box(0.25f, 0.045f, 0.04f, tx, deck + 0.34f + i * 0.095f, face + 0.012f, i == 7 ? clip : steel, new Vector3(25, 0, 0));
        p.Box(0.24f, 0.14f, 0.03f, tx, deck + 1.36f, face, f); p.LampBox(0.18f, 0.05f, 0.02f, tx, deck + 1.36f, face + 0.02f, s.Lamp[1]);
        foreach (float y in new[] { 0.16f, 1.52f }) foreach (float a in Sides) p.Box(0.07f, 0.09f, 0.05f, tx + a * 0.17f, deck + y, face, clip);
        p.Hazard(0.13f, 0.40f, new Vector3(hw - 0.085f, deck + 0.34f, face + 0.005f));
        foreach (float y in new[] { 0.80f, 1.40f }) p.Box(0.10f, 0.12f, 0.05f, hw - 0.085f, deck + y, face, clip);
        // the east side: the reject heat's grille in its frame, a porthole, a plate; the west side: louvres and a hatch
        p.Turned(0.72f, 0.74f, 0.05f, new Vector3(hw + 0.01f, deck + 0.62f, back + 0.62f), 90, f); p.Turned(0.60f, 0.62f, 0.04f, new Vector3(hw + 0.03f, deck + 0.62f, back + 0.62f), 90, WorksBlack);
        for (int i = 0; i < 8; i++) p.Turned(0.60f, 0.03f, 0.05f, new Vector3(hw + 0.045f, deck + 0.36f + i * 0.075f, back + 0.62f), 90, steel, -25);
        p.Turned(0.34f, 0.30f, 0.05f, new Vector3(hw + 0.01f, deck + 1.30f, back + 0.46f), 90, white.Darkened(0.12f)); p.Turned(0.18f, 0.16f, 0.05f, new Vector3(hw + 0.03f, deck + 1.30f, back + 0.46f), 90, f);
        p.Turned(0.10f, 0.22f, 0.05f, new Vector3(hw + 0.01f, deck + 1.30f, back + 0.92f), 90, clip);
        p.Turned(0.70f, 0.96f, 0.04f, new Vector3(-hw - 0.005f, deck + 0.80f, back + 0.52f), 270, white.Darkened(0.07f)); p.Turned(0.05f, 0.20f, 0.07f, new Vector3(-hw - 0.02f, deck + 0.80f, back + 0.78f), 270, f);
        p.Louvres(0.40f, 5, -hw - 0.02f, deck + 0.90f, front - 0.42f, west: true);
        // the roof: the big grating, the instrument box and its whip, a stub or two, the vent
        float top = deck + high + 0.06f;
        p.Skylight(0.20f, top, mid - 0.18f, 0.84f, 0.62f);
        p.Box(0.30f, 0.16f, 0.30f, -hw + 0.36f, top + 0.08f, mid + 0.30f, white.Darkened(0.05f)); p.Box(0.32f, 0.04f, 0.32f, -hw + 0.36f, top + 0.14f, mid + 0.30f, f);
        p.Cyl(0.015f, 0.62f, -hw + 0.62f, top + 0.31f, mid + 0.42f, steel, seg: 6); p.Lamp(0.04f, -hw + 0.62f, top + 0.64f, mid + 0.42f, ViewStyle.Command.Beacon);
        p.Cyl(0.09f, 0.10f, hw - 0.36f, top + 0.05f, mid + 0.44f, f, seg: 12); p.Cyl(0.06f, 0.14f, hw - 0.36f, top + 0.08f, mid + 0.44f, clip, seg: 12);
        p.Cyl(0.07f, 0.62f, -hw + 0.34f, top + 0.30f, back + 0.32f, steel, seg: 12); p.Cyl(0.078f, 0.10f, -hw + 0.34f, top + 0.42f, back + 0.32f, s.CoBand, seg: 12); p.Cyl(0.13f, 0.09f, -hw + 0.34f, top + 0.66f, back + 0.32f, f, topR: 0.04f, seg: 12);
        p.Vent(-hw + 0.34f, top + 0.72f, back + 0.32f, 0.05f);
        // the line out along the bed
        p.Pipe(0.045f, s.BufferBand, new Vector3(x1 - 0.12f, deck + 0.10f, front - 0.2f), new Vector3(x1 - 0.12f, deck + 0.10f, d / 2 - 0.05f), new Vector3(w / 2 - 0.06f, deck + 0.10f, d / 2 - 0.05f), new Vector3(w / 2 - 0.06f, 0.04f, d / 2 - 0.05f));
    }

    /// <summary>The slag bay after regolith_wall.png: rough blocks pressed from the plain in steel brackets, bags along the top, and in them the smelter's slag,
    /// black as glass, still red in the cracks where the last ladle went.</summary>
    private static void SlagHeap(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, block = new(0.47f, 0.25f, 0.17f, HullLook.Matte), bag = new(0.62f, 0.42f, 0.30f, HullLook.Matte);
        const float t = 0.36f, high = 1.16f;
        void Wall(float len, Vector3 mid, float yawDeg, int own)
        {
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg));
            int n = Math.Max(2, (int)Mathf.Round(len / 0.95f)); float b = len / n;
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) * b - len / 2;
                for (int row = 0; row < 2; row++)
                {
                    float jut = 0.018f * ((i * 5 + row * 3 + own) % 3 - 1);
                    p.Turned(b - 0.04f, high / 2 - 0.035f, t, mid + turn * new Vector3(a, high * (0.25f + 0.5f * row), jut), yawDeg, block.Darkened(0.06f * ((i * 3 + row * 2 + own) % 4)));
                    for (int c = 0; c < 3; c++)   // the rough face: lumps standing out of it
                    {
                        float q = ((i * 7 + c * 5 + row * 3 + own) % 9) / 9f - 0.44f, up = ((i * 4 + c * 7 + own) % 7) / 7f - 0.43f;
                        p.Turned(0.20f + 0.10f * (c % 2), 0.12f + 0.05f * ((c + i) % 2), t + 0.05f, mid + turn * new Vector3(a + q * (b - 0.35f), high * (0.25f + 0.5f * row) + up * 0.3f, jut), yawDeg + 3 * (c - 1), block.Darkened(0.05f * ((i + c * 2) % 4)));
                    }
                }
                foreach (float s in Sides)
                    p.Mesh(new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 5 }, new Transform3D(turn * new Basis(Vector3.Up, 0.12f * ((i * 3 + own) % 3 - 1)) * Basis.FromScale(new Vector3(b * 0.54f, 0.21f, t + 0.12f)), mid + turn * new Vector3(a + s * b / 4, high + 0.07f, 0.01f * (i % 3))), bag.Darkened(0.05f * ((i * 2 + (s > 0 ? 1 : 0) + own) % 4)));
                if (i == 0) continue;
                float x = a - b / 2;   // the bracket on every joint: a strap over both faces, a foot out on the ground
                foreach (float s in Sides)
                {
                    p.Turned(0.11f, high * 0.52f, 0.03f, mid + turn * new Vector3(x, high * 0.28f, s * (t / 2 + 0.025f)), yawDeg, f);
                    p.Turned(0.16f, 0.04f, 0.30f, mid + turn * new Vector3(x, 0.02f, s * (t / 2 + 0.15f)), yawDeg, f);
                    p.Beam(mid + turn * new Vector3(x, high * 0.40f, s * (t / 2 + 0.03f)), mid + turn * new Vector3(x, 0.05f, s * (t / 2 + 0.26f)), 0.05f, steel);
                }
            }
        }
        float back = -d / 2 + t / 2 + 0.06f, side = w / 2 - t / 2 - 0.06f;
        Wall(w - 0.1f, new Vector3(0, 0, back), 0, 0);
        foreach (float s in Sides) Wall(d - t - 0.35f, new Vector3(s * side, 0, t / 2 + 0.02f), 90, s > 0 ? 2 : 1);
        p.Hazard(0.9f, 0.24f, new Vector3(0, 0.80f, back + t / 2 + 0.05f));
        // the slag: poured against the back, glassy slabs that slid off it, the last pour red in its cracks
        Color slag = new(0.105f, 0.10f, 0.105f, 0.41f), glass = new(0.085f, 0.085f, 0.10f, HullLook.Glass);   // glassy: the dust does not hold on it
        float r = Mathf.Min(w, d) / 2 - 0.72f;
        float On(float far) { float q = Mathf.Min(1, far / r); return r * 0.68f * (0.55f * (1 - q) + 0.45f * (1 - q * q)); }
        p.Heap(r, r * 0.68f, 0.05f, 0, -0.30f, slag);
        p.Heap(r * 0.56f, r * 0.36f, -w * 0.20f, 0, d * 0.18f, slag.Darkened(0.1f));
        p.Heap(r * 0.40f, r * 0.26f, w * 0.23f, 0, d * 0.16f, slag);
        for (int i = 0; i < 40; i++)
        {
            float a = i * 2.4f, far = r * (0.24f + 0.62f * ((i * 0.618f) % 1f)), size = 0.14f + 0.16f * ((i * 0.37f) % 1f), y = On(far);
            p.Box(size * 1.6f, size * 0.55f, size * 1.2f, 0.05f + Mathf.Cos(a) * far, y + size * 0.14f, -0.30f + Mathf.Sin(a) * far, i % 3 == 0 ? glass.Lightened(0.06f) with { A = HullLook.Glass } : glass, new Vector3(18 * Mathf.Sin(a) + 9 * (i % 3), 47 * i, -18 * Mathf.Cos(a)));
        }
        for (int i = 0; i < 9; i++)
        {
            float t0 = i / 9f, a = 0.9f + 0.35f * Mathf.Sin(i * 1.7f), far = r * (0.10f + 0.62f * t0), y = On(far);
            p.Lamps.Add((new BoxMesh { Size = new Vector3(0.05f + 0.03f * (i % 2), 0.10f, 0.30f) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(34), a + 0.5f * (i % 3 - 1), 0)), new Vector3(0.05f + Mathf.Sin(a) * far, y + 0.05f, -0.30f + Mathf.Cos(a) * far)), IndHot.Darkened(0.25f + 0.3f * t0)));
        }
        // the ladle it came in, tipped by the open side, and the skull that came out of it
        float lx = w * 0.24f, lz = d / 2 - 0.62f;
        p.Cyl(0.27f, 0.46f, lx, 0.30f, lz, steel.Darkened(0.3f), new Vector3(68, 0, 24), topR: 0.36f, seg: 18); p.Cyl(0.375f, 0.06f, lx - 0.09f, 0.39f, lz + 0.20f, f, new Vector3(68, 0, 24), seg: 18);
        p.Cyl(0.24f, 0.20f, lx - 0.72f, 0.11f, lz + 0.05f, slag, new Vector3(6, 0, 5), topR: 0.17f, seg: 14);
    }

    /// <summary>The supply works: a long hall open to the south, white sheets and saw-tooth lights over its back half, two furnaces under their hoods, a row of
    /// mills, a gantry with a load on it, and the racks where the finished spares wait.</summary>
    private static void SupplyWorks(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit; var s = ViewStyle.Shop;
        Color f = ViewStyle.HullFrame, steel = k.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, slab = SinterSlab;
        const float floor = 0.16f, top = 3.5f; const int bays = 4;
        float px = w / 2 - 0.25f, pz = d / 2 - 0.25f, bay = 2 * px / bays, deep = d * 0.50f, wall = -pz;
        // the floor: fired slabs in a steel edge, yellow lines, a barred lip along the open side
        p.Box(w - 0.1f, floor - 0.02f, d - 0.1f, 0, (floor - 0.02f) / 2, 0, f);
        int nx = 7, nz = 4; float sx = (w - 0.3f) / nx, sz = (d - 0.3f) / nz;
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) p.Box(sx - 0.03f, 0.05f, sz - 0.03f, (i - (nx - 1) / 2f) * sx, floor - 0.025f, (j - (nz - 1) / 2f) * sz, slab.Darkened(0.05f * ((i * 3 + j * 5) % 4)));
        p.Box(w - 1.2f, 0.012f, 0.08f, 0, floor + 0.004f, 0.35f, s.Crane); p.Box(w - 1.2f, 0.012f, 0.08f, 0, floor + 0.004f, pz - 0.35f, s.Crane);
        for (int i = 0; i < 5; i++) p.Hazard(0.9f, 0.12f, new Vector3((i - 2) * w / 5.4f, 0.09f, d / 2 - 0.045f));
        // posts, braces and the two crane beams
        for (int i = 0; i <= bays; i++)
        {
            float x = -px + i * bay;
            foreach (float z in new[] { wall, wall + deep, pz })
            {
                if (z > 1 && i is 1 or 3 && z == pz) continue;   // the front stays open to the haulers
                p.Box(0.17f, top, 0.17f, x, floor + top / 2 - 0.05f, z, f); p.Box(0.34f, 0.06f, 0.34f, x, floor + 0.02f, z, steel);
                p.Box(0.20f, 0.24f, 0.20f, x, floor + 0.9f, z, i % 2 == 0 ? clip : f);
            }
            p.Beam(new Vector3(x, floor + top - 0.75f, wall + 0.05f), new Vector3(x, top + 0.05f, wall + 0.75f), 0.08f, f);
            p.Beam(new Vector3(x, floor + top - 0.75f, pz - 0.05f), new Vector3(x, top + 0.05f, pz - 0.7f), 0.08f, f);
            p.Box(0.13f, 0.18f, 2 * pz, x, top + 0.10f, 0, f);
        }
        foreach (float z in new[] { wall, wall + deep, pz }) { p.Box(2 * px + 0.17f, 0.20f, 0.16f, 0, top + 0.10f, z, f); }
        foreach (float z in new[] { wall + 0.24f, pz - 0.24f }) p.Box(2 * px, 0.10f, 0.12f, 0, top - 0.12f, z, s.Crane.Darkened(0.3f));
        // the back wall: white sheets between the posts, a strip of glass high up, grilles and plates; short returns at the ends
        for (int i = 0; i < bays; i++)
        {
            float x = -px + (i + 0.5f) * bay;
            p.Box(bay - 0.18f, 2.15f, 0.08f, x, floor + 1.10f, wall, white.Darkened(0.02f * (i % 3))); p.Box(bay - 0.18f, 0.08f, 0.12f, x, floor + 2.20f, wall, f);
            p.Windows.Add((new BoxMesh { Size = new Vector3(bay - 0.3f, 0.75f, 0.05f) }, new Transform3D(Basis.Identity, new Vector3(x, floor + 2.68f, wall)), ViewStyle.KitWindowGlass));
            for (int m = 1; m < 3; m++) p.Box(0.05f, 0.75f, 0.09f, x - bay / 2 + m * bay / 3, floor + 2.68f, wall, f);
            p.Turned(0.7f, 0.5f, 0.05f, new Vector3(x - 0.4f, floor + 0.7f, wall - 0.06f), 180, i % 2 == 0 ? f : white.Darkened(0.12f)); p.Hazard(0.6f, 0.14f, new Vector3(x + 0.5f, floor + 0.4f, wall - 0.06f), 180);
        }
        foreach (float e in Sides) { p.Box(0.08f, 2.15f, deep - 0.2f, e * px, floor + 1.10f, wall + deep / 2, white.Darkened(0.05f)); p.Box(0.05f, 0.5f, 0.7f, e * (px + 0.05f), floor + 1.3f, wall + deep * 0.36f, f); p.Box(0.12f, 0.08f, deep - 0.2f, e * px, floor + 2.20f, wall + deep / 2, f); }
        // the saw teeth: a white sheet leaning up to a row of panes that look east, ribs over it
        for (int i = 0; i < bays; i++)
        {
            float x = -px + (i + 0.5f) * bay, rise = 0.82f, deg = Mathf.RadToDeg(Mathf.Atan2(rise, bay)), run = Mathf.Sqrt(rise * rise + bay * bay), z = wall + deep / 2;
            p.Box(run + 0.04f, 0.07f, deep + 0.3f, x, top + 0.22f + rise / 2, z, white, new Vector3(0, 0, deg));
            for (int m = 0; m < 4; m++) p.Box(0.06f, 0.06f, deep + 0.32f, x - bay / 2 + (m + 0.5f) * bay / 4, top + 0.27f + rise * (m + 0.5f) / 4, z, steel, new Vector3(0, 0, deg));
            p.Windows.Add((new BoxMesh { Size = new Vector3(0.05f, rise - 0.16f, deep + 0.1f) }, new Transform3D(Basis.Identity, new Vector3(x + bay / 2 - 0.02f, top + 0.18f + rise / 2, z)), ViewStyle.KitWindowGlass));
            for (int m = 0; m <= 3; m++) p.Box(0.09f, rise, 0.06f, x + bay / 2 - 0.01f, top + 0.20f + rise / 2, z + (m / 3f - 0.5f) * (deep + 0.1f), f);
            foreach (float e in Sides)   // the tooth's gable
                p.Mesh(Block(0.05f, [new(-bay / 2, 0), new(bay / 2, 0), new(bay / 2, rise)]), new Transform3D(Basis.Identity, new Vector3(x, top + 0.20f, z + e * (deep / 2 + 0.12f))), white.Darkened(0.12f));
            p.Box(0.12f, 0.09f, deep + 0.34f, x + bay / 2 - 0.03f, top + 0.24f + rise, z, clip.Darkened(0.05f));
        }
        // the gantry: a box girder on its two trucks, the trolley, a bundle of bar on the hook
        float gx = 0.95f, gy = top - 0.02f;
        foreach (float z in new[] { wall + 0.24f, pz - 0.24f }) p.Box(0.70f, 0.18f, 0.20f, gx, gy - 0.02f, z, f);
        p.Box(0.28f, 0.30f, 2 * pz - 0.35f, gx, gy - 0.20f, 0, s.Crane); p.Box(0.30f, 0.05f, 2 * pz - 0.35f, gx, gy - 0.34f, 0, f);
        p.Box(0.52f, 0.28f, 0.52f, gx, gy - 0.46f, 1.25f, f); p.Cyl(0.13f, 0.44f, gx, gy - 0.46f, 1.25f, s.Crane, new Vector3(0, 0, 90), seg: 14);
        foreach (float z in Sides) p.Cyl(0.014f, 0.95f, gx, gy - 1.05f, 1.25f + z * 0.10f, WorksBlack, seg: 5);
        p.Box(0.16f, 0.22f, 0.28f, gx, gy - 1.55f, 1.25f, s.Crane);
        foreach (float e in Sides) p.Beam(new Vector3(gx, gy - 1.66f, 1.25f), new Vector3(gx + e * 0.62f, gy - 2.02f, 1.25f), 0.03f, WorksBlack);
        for (int i = 0; i < 5; i++) p.Cyl(0.05f, 1.75f, gx, gy - 2.10f - 0.09f * (i / 3), 1.15f + (i % 3) * 0.10f + (i / 3) * 0.05f, s.MarsSteel.Lightened(0.05f * (i % 3)), new Vector3(0, 0, 90), seg: 8);
        // the furnaces: a ringed pot on a stand, copper coil, the melt, its hood on a duct through the roof
        for (int i = 0; i < 2; i++)
        {
            float x = -px + 0.95f + i * 1.75f, z = wall + 1.15f, stack = top + 2.0f;
            p.Cyl(0.68f, 0.14f, x, floor + 0.07f, z, f, seg: 22); p.Cyl(0.56f, 0.88f, x, floor + 0.56f, z, steel.Darkened(0.2f), seg: 22);
            foreach (float y in new[] { 0.26f, 0.46f, 0.66f }) p.Cyl(0.59f, 0.07f, x, floor + y, z, WorksCopper, seg: 22);
            p.Cyl(0.63f, 0.12f, x, floor + 1.02f, z, f, seg: 22); p.Cyl(0.60f, 0.05f, x, floor + 0.87f, z, p.Accent, seg: 22);
            p.Lamps.Add((new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 0.02f, RadialSegments = 22 }, new Transform3D(Basis.Identity, new Vector3(x, floor + 1.09f, z)), IndHot));
            p.Cyl(0.62f, 0.42f, x, floor + 2.05f, z, white.Darkened(0.1f), topR: 0.20f, seg: 22); p.Cyl(0.64f, 0.06f, x, floor + 1.85f, z, f, seg: 22);
            p.Cyl(0.18f, stack - floor - 2.2f, x, (stack + floor + 2.2f) / 2, z, steel, seg: 16); p.Cyl(0.19f, 0.14f, x, stack - 0.45f, z, clip, seg: 16); p.Cyl(0.27f, 0.12f, x, stack + 0.06f, z, f, topR: 0.10f, seg: 16);
            p.Vent(x, stack + 0.14f, z, 0.16f);
            p.Case(0.62f, 1.25f, 0.40f, x + 0.86f, floor, wall + 0.34f, white, 0.05f); p.Box(0.34f, 0.22f, 0.02f, x + 0.86f, floor + 0.92f, wall + 0.55f, new Color(0.62f + 0.1f * i, 0.32f, 0.26f, 0.12f));
        }
        // the mills: a bed, the white head over it, a screen on an arm
        for (int i = 0; i < 3; i++)
        {
            float x = 0.62f + i * 1.42f, z = wall + 0.95f;
            p.Box(1.12f, 0.58f, 0.86f, x, floor + 0.29f, z, k.Cabinet.Darkened(0.35f)); p.Box(1.20f, 0.08f, 0.60f, x, floor + 0.63f, z + 0.08f, steel); p.Box(0.30f, 0.14f, 0.22f, x + 0.12f, floor + 0.74f, z + 0.10f, i == 1 ? WorksCopper : steel.Lightened(0.2f));
            p.Box(0.50f, 1.30f, 0.38f, x - 0.1f, floor + 1.10f, z - 0.30f, white); p.Box(0.42f, 0.44f, 0.56f, x + 0.05f, floor + 1.52f, z + 0.04f, white.Darkened(0.05f)); p.Box(0.44f, 0.08f, 0.58f, x + 0.05f, floor + 1.40f, z + 0.04f, p.Accent);
            p.Cyl(0.08f, 0.26f, x + 0.08f, floor + 1.18f, z + 0.10f, steel, seg: 12); p.Cyl(0.03f, 0.18f, x + 0.08f, floor + 0.98f, z + 0.10f, WorksBlack, seg: 8);
            p.Turned(0.34f, 0.26f, 0.05f, new Vector3(x + 0.50f, floor + 1.18f, z + 0.42f), 18, f); p.Turned(0.29f, 0.21f, 0.02f, new Vector3(x + 0.51f, floor + 1.18f, z + 0.45f), 18, new Color(0.12f + 0.2f * i, 0.32f, 0.36f, 0.12f)); p.Box(0.05f, 0.55f, 0.05f, x + 0.50f, floor + 0.85f, z + 0.38f, f);
        }
        // finished spares at the east end in crates and drums, plate in a rack at the west
        float ex = px - 0.85f, ez = pz - 1.05f;
        p.Trunk(0.95f, 0.50f, 0.62f, ex, floor, ez, k.Cabinet.Darkened(0.25f), 90); p.Trunk(0.95f, 0.50f, 0.62f, ex - 0.80f, floor, ez + 0.02f, white.Darkened(0.12f), 90); p.Trunk(0.85f, 0.42f, 0.56f, ex - 0.35f, floor + 0.50f, ez - 0.02f, k.Dark.Lightened(0.08f), 86);
        for (int i = 0; i < 3; i++) { float x = ex - 1.55f - (i % 2) * 0.30f, z = ez - 0.30f + i * 0.34f; p.Cyl(0.22f, 0.62f, x, floor + 0.31f, z, i == 1 ? clip : white.Darkened(0.08f), seg: 16); foreach (float y in new[] { 0.16f, 0.46f }) p.Cyl(0.228f, 0.03f, x, floor + y, z, f, seg: 16); }
        float wx = -px + 1.35f, wz = pz - 1.0f;
        p.Box(1.7f, 0.10f, 0.72f, wx, floor + 0.05f, wz, f); foreach (float e in Sides) p.Beam(new Vector3(wx + e * 0.78f, floor, wz + 0.30f), new Vector3(wx + e * 0.78f, floor + 0.95f, wz - 0.22f), 0.07f, clip);
        for (int i = 0; i < 6; i++) p.Box(1.45f - 0.07f * i, 0.86f - 0.05f * (i % 3), 0.035f, wx + 0.03f * i, floor + 0.50f, wz - 0.12f + i * 0.075f, s.MarsSteel.Lightened(0.06f * (i % 4)), new Vector3(-24, 0, 0));
        p.LightMast(px + 0.02f, pz - 0.02f, 4.2f, 0, 0.5f);
        foreach (float x in new[] { -bay, bay }) p.LampBox(0.5f, 0.05f, 0.18f, x, top - 0.05f, wall + deep - 0.2f, ViewStyle.Command.Flood);
    }

    /// <summary>The pipeline's pump house: a small white cut-cornered house on a steel bed, a hatch and a warm window, the pump and its finned motor beside it, the
    /// lagged line going down into the ground.</summary>
    private static void PumpHouse(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, steel = k.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, lag = white.Darkened(0.08f);
        float deck = p.Bed(w - 0.1f, d - 0.1f), cw = Mathf.Min(1.62f, w * 0.55f), cd = Mathf.Min(1.9f, d - 0.5f), cx = -w / 2 + 0.20f + cw / 2, cz = -0.18f, high = 1.62f, top = deck + high, face = cz + cd / 2;
        var at = new Transform3D(Basis.Identity, new Vector3(cx, deck, cz)); float hw = cw / 2, hd = cd / 2;
        p.Mesh(CutBox((hw + 0.04f, hd + 0.04f, 0.18f, 0), (hw + 0.04f, hd + 0.04f, 0.18f, 0.10f), (hw, hd, 0.18f, 0.13f)), at, f);
        p.Mesh(CutBox((hw, hd, 0.18f, 0.10f), (hw, hd, 0.18f, high - 0.24f), (hw - 0.22f, hd - 0.22f, 0.14f, high)), at, white);
        p.Mesh(CutBox((hw + 0.014f, hd + 0.014f, 0.18f, high - 0.46f), (hw + 0.014f, hd + 0.014f, 0.18f, high - 0.32f), (hw - 0.02f, hd - 0.02f, 0.18f, high - 0.30f)), at, p.Accent);
        foreach (float a in Sides) foreach (float b in Sides) { float yaw = Mathf.RadToDeg(Mathf.Atan2(a, b)); Vector3 o = new Vector3(cx + a * (hw - 0.09f), 0, cz + b * (hd - 0.09f)) + Radial(yaw) * 0.01f; p.Turned(0.16f, 0.20f, 0.06f, o + Vector3.Up * (deck + 0.26f), yaw, clip); }
        // the south face: the hatch with its wheel, a window over the valves, bars at the foot
        p.Box(0.66f, 1.10f, 0.05f, cx - 0.24f, deck + 0.66f, face + 0.01f, f); p.Box(0.56f, 1.00f, 0.07f, cx - 0.24f, deck + 0.66f, face + 0.015f, white.Darkened(0.05f));
        p.Cyl(0.12f, 0.04f, cx - 0.24f, deck + 0.70f, face + 0.07f, f, new Vector3(90, 0, 0), seg: 16); for (int i = 0; i < 3; i++) p.Box(0.24f, 0.025f, 0.025f, cx - 0.24f, deck + 0.70f, face + 0.10f, steel, new Vector3(0, 0, i * 60));
        p.Windows.Add((new BoxMesh { Size = new Vector3(0.34f, 0.26f, 0.05f) }, new Transform3D(Basis.Identity, new Vector3(cx + 0.38f, deck + 0.92f, face + 0.02f)), ViewStyle.KitWindowGlass)); p.Box(0.44f, 0.36f, 0.04f, cx + 0.38f, deck + 0.92f, face + 0.005f, f);
        p.Hazard(0.42f, 0.14f, new Vector3(cx + 0.38f, deck + 0.36f, face + 0.015f)); p.LampBox(0.30f, 0.05f, 0.06f, cx - 0.24f, deck + 1.27f, face + 0.05f, ViewStyle.Command.Flood); p.Box(0.40f, 0.05f, 0.12f, cx - 0.24f, deck + 1.32f, face + 0.04f, f);
        p.Turned(0.62f, 0.56f, 0.05f, new Vector3(cx - hw - 0.01f, deck + 0.72f, cz), 270, f); for (int i = 0; i < 6; i++) p.Turned(0.54f, 0.035f, 0.05f, new Vector3(cx - hw - 0.03f, deck + 0.52f + i * 0.08f, cz), 270, steel, 25);
        // the roof: the air unit, a heater's flue, a whip
        p.AirUnit(cx - 0.12f, top, cz - 0.22f, 0.66f); p.Cowl(cx + 0.36f, top, cz + 0.42f, 0.075f, 0.36f); p.Cyl(0.014f, 0.9f, cx - 0.42f, top + 0.45f, cz + 0.44f, steel, seg: 5); p.Lamp(0.04f, cx - 0.42f, top + 0.92f, cz + 0.44f, ViewStyle.Command.Beacon);
        // pump and motor on their plinth
        float mx = w / 2 - 0.58f;
        p.Box(0.64f, 0.12f, 1.50f, mx, deck + 0.06f, cz - 0.05f, f);
        p.Cyl(0.23f, 0.70f, mx, deck + 0.42f, cz - 0.38f, k.Water.Darkened(0.12f), new Vector3(90, 0, 0), seg: 18); for (int i = 0; i < 6; i++) p.Cyl(0.255f, 0.025f, mx, deck + 0.42f, cz - 0.64f + i * 0.10f, f, new Vector3(90, 0, 0), seg: 18);
        p.Cyl(0.20f, 0.08f, mx, deck + 0.42f, cz - 0.76f, f, new Vector3(90, 0, 0), seg: 18); p.Box(0.18f, 0.14f, 0.24f, mx, deck + 0.68f, cz - 0.38f, white);
        p.Cyl(0.30f, 0.24f, mx, deck + 0.42f, cz + 0.20f, steel, new Vector3(90, 0, 0), seg: 20); foreach (float z in Sides) p.Cyl(0.33f, 0.04f, mx, deck + 0.42f, cz + 0.20f + z * 0.12f, f, new Vector3(90, 0, 0), seg: 20);
        // the line: out of the house, through the pump, down into the ground, a wheel on it and orange bands on its lagging
        p.Pipe(0.085f, lag, new Vector3(cx + hw - 0.02f, deck + 1.04f, cz + 0.20f), new Vector3(mx, deck + 1.04f, cz + 0.20f), new Vector3(mx, deck + 0.70f, cz + 0.20f));
        p.Pipe(0.12f, lag, new Vector3(mx, deck + 0.42f, cz + 0.33f), new Vector3(mx, deck + 0.42f, d / 2 - 0.18f), new Vector3(mx, 0.02f, d / 2 - 0.18f));
        foreach (float z in new[] { 0.52f, 0.82f }) p.Cyl(0.13f, 0.06f, mx, deck + 0.42f, cz + z, clip, new Vector3(90, 0, 0), seg: 14);
        p.Cyl(0.24f, 0.08f, mx, 0.05f, d / 2 - 0.18f, f, seg: 16);
        p.Cyl(0.15f, 0.035f, mx, deck + 1.30f, cz + 0.20f, clip, seg: 16); p.Cyl(0.022f, 0.22f, mx, deck + 1.19f, cz + 0.20f, f, seg: 6);
        p.Cyl(0.08f, 0.04f, mx - 0.34f, deck + 1.20f, cz + 0.20f, white, new Vector3(90, 0, 0), seg: 14); p.Cyl(0.02f, 0.12f, mx - 0.34f, deck + 1.10f, cz + 0.20f, steel, seg: 6);
    }

    /// <summary>The battery hall: a long white container with its corners cut off behind a bank of soil on its north side, its south side open on five racks of cells,
    /// each lit from its own bar; fans and fins on the roof, the inverter with its heavy orange leads at the west end.</summary>
    private static void BatteryHall(KitParts p, float w, float d, float h)
    {
        var b = ViewStyle.BatteryLook;
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        const float pad = 0.14f, high = 2.35f;
        p.Box(w - 0.05f, pad - 0.02f, d - 0.05f, 0, (pad - 0.02f) / 2, 0, f);
        int nx = (int)(w / 1.3f); float sx = (w - 0.2f) / nx; for (int i = 0; i < nx; i++) p.Box(sx - 0.03f, 0.05f, d - 0.25f, (i - (nx - 1) / 2f) * sx, pad - 0.025f, 0, SinterSlab.Darkened(0.05f * (i % 3)));
        float x0 = -w / 2 + 1.55f, x1 = w / 2 - 0.30f, len = x1 - x0, cx = (x0 + x1) / 2, back = -d / 2 + 0.72f, front = d / 2 - 0.62f, deep = front - back, cz = (front + back) / 2;
        // the bank of soil it leans on
        p.Mesh(Block(len + 0.2f, [new(-0.10f, 0), new(0.95f, 0), new(0.62f, 0.95f), new(0.22f, 1.62f), new(-0.10f, 1.70f)]), new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(cx + (len + 0.2f) / 2, 0, back)), HullLook.Earthy(SoilCap));
        // the container
        var at = new Transform3D(Basis.Identity, new Vector3(cx, pad, cz));
        p.Mesh(CutBox((len / 2 + 0.05f, deep / 2 + 0.05f, 0.2f, 0), (len / 2 + 0.05f, deep / 2 + 0.05f, 0.2f, 0.14f), (len / 2, deep / 2, 0.2f, 0.17f)), at, f);
        p.Mesh(CutBox((len / 2, deep / 2, 0.2f, 0.14f), (len / 2, deep / 2, 0.2f, high - 0.24f), (len / 2 - 0.24f, deep / 2 - 0.24f, 0.16f, high)), at, white);
        p.Mesh(CutBox((len / 2 + 0.02f, deep / 2 + 0.02f, 0.2f, high - 0.34f), (len / 2 + 0.02f, deep / 2 + 0.02f, 0.2f, high - 0.26f), (len / 2 - 0.02f, deep / 2 - 0.02f, 0.2f, high - 0.24f)), at, f);
        // the racks behind their dark mouths
        const int bays = 5; float run = len - 0.55f, bay = run / bays, foot = pad + 0.34f, tall = high - 0.82f;
        for (int i = 0; i < bays; i++)
        {
            float x = cx - run / 2 + (i + 0.5f) * bay, bw = bay - 0.20f;
            p.Box(bay - 0.10f, tall + 0.10f, 0.05f, x, foot + tall / 2, front, f); p.Box(bw, tall, 0.06f, x, foot + tall / 2, front + 0.003f, WorksBlack);
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 2; c++)
                {
                    float mw = bw / 2 - 0.05f, mh = tall / 4 - 0.07f, mx = x + (c - 0.5f) * bw / 2, my = foot + (r + 0.5f) * tall / 4;
                    p.Box(mw, mh, 0.14f, mx, my, front + 0.02f, b.Unit.Lightened(((i + r + c) % 2) * 0.10f)); p.Box(mw - 0.05f, 0.025f, 0.15f, mx, my - mh * 0.24f, front + 0.025f, f);
                    p.Box(0.05f, 0.05f, 0.05f, mx + (c - 0.5f) * mw * 0.6f, my + mh * 0.28f, front + 0.10f, c == 0 ? b.HighVolt : b.Copper);
                    p.LampBox(0.03f, 0.03f, 0.02f, mx, my + mh * 0.06f, front + 0.095f, ViewStyle.ReactorLook.Lamp[2]);
                }
            p.Box(0.03f, tall - 0.1f, 0.03f, x, foot + tall / 2, front + 0.13f, b.Copper);
            foreach (float e in Sides) p.Box(0.07f, 0.16f, 0.05f, x + e * (bay / 2 - 0.03f), foot + tall * 0.86f, front + 0.02f, clip);
            p.Hazard(bw, 0.13f, new Vector3(x, pad + 0.24f, front + 0.012f));
            // over each rack a fan in its housing, fins either side
            p.Cyl(0.36f, 0.14f, x, pad + high + 0.05f, cz + 0.12f, f, seg: 20); p.Cyl(0.30f, 0.02f, x, pad + high + 0.125f, cz + 0.12f, WorksBlack, seg: 20);
            for (int n = 0; n < 3; n++) p.Turned(0.56f, 0.02f, 0.045f, new Vector3(x, pad + high + 0.14f, cz + 0.12f), i * 11 + n * 60, steel); p.Cyl(0.07f, 0.04f, x, pad + high + 0.15f, cz + 0.12f, clip, seg: 10);
            if (i > 0) for (int n = -1; n <= 1; n++) p.Box(0.03f, 0.22f, deep - 0.9f, x - bay / 2 + n * 0.09f, pad + high + 0.11f, cz, b.Fin.Lightened(0.10f));
        }
        // a rail along the front under a lamp strip, bollards at its ends
        p.LampBox(run * 0.9f, 0.04f, 0.05f, cx, pad + high - 0.36f, front + 0.06f, ViewStyle.Command.Flood); p.Box(run * 0.94f, 0.05f, 0.14f, cx, pad + high - 0.31f, front + 0.05f, f);
        foreach (float x in new[] { x0 + 0.05f, cx, x1 - 0.05f }) p.Bollard(x, d / 2 - 0.22f, 0.66f);
        // the inverter: its own cabinet, a screen, a red breaker, three leads over to the container and three down into the ground box
        float ix = -w / 2 + 0.72f, iz = -0.10f, face = iz + 0.62f;
        p.Case(1.05f, 1.75f, 1.24f, ix, pad, iz, white, 0.08f); p.Box(0.42f, 0.30f, 0.04f, ix - 0.18f, pad + 1.36f, face, f); p.Box(0.36f, 0.24f, 0.05f, ix - 0.18f, pad + 1.36f, face + 0.003f, new Color(0.24f, 0.16f, 0.20f, HullLook.Screen));
        p.Box(0.20f, 0.28f, 0.08f, ix + 0.26f, pad + 1.34f, face, b.Unit); p.Box(0.05f, 0.18f, 0.07f, ix + 0.26f, pad + 1.37f, face + 0.06f, new Color(0.80f, 0.10f, 0.08f));
        for (int i = 0; i < 6; i++) p.Box(0.78f, 0.035f, 0.05f, ix, pad + 0.55f + i * 0.085f, face, steel, new Vector3(25, 0, 0)); p.Hazard(0.78f, 0.16f, new Vector3(ix, pad + 0.26f, face + 0.012f));
        for (int i = 0; i < 9; i++) p.Box(0.03f, 0.24f, 0.95f, ix - 0.40f + i * 0.10f, pad + 1.87f, iz, b.Fin.Lightened(0.10f));
        for (int i = -1; i <= 1; i++)
        {
            p.Pipe(0.05f, b.HighVolt, new Vector3(ix + 0.5f, pad + 0.95f + i * 0.2f, iz - 0.30f), new Vector3(x0 + 0.03f, pad + 0.95f + i * 0.2f, iz - 0.30f));
            p.Pipe(0.045f, b.HighVolt, new Vector3(ix + i * 0.22f, pad + 0.8f, iz - 0.60f), new Vector3(ix + i * 0.22f, pad + 0.8f, iz - 0.98f), new Vector3(ix + i * 0.22f, pad + 0.05f, iz - 0.98f));
        }
        p.Box(0.86f, 0.24f, 0.42f, ix, pad + 0.10f, iz - 1.0f, b.Unit);
        p.LightMast(-w / 2 + 0.22f, d / 2 - 0.25f, 2.9f, cx, front);
    }

    /// <summary>The ice well: a braced derrick over the hot hole with its string, the hose drum and the pump's little house beside it, the 5 t tank in ribs and straps
    /// along the front with a catwalk on its back, and the arm the haulers fill at.</summary>
    private static void IceWell(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, steel = k.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float dx = w / 2 - 1.45f, dz = -d / 2 + 1.45f; const float top = 5.0f, wide = 0.98f, neck = 0.34f;
        // the derrick: four legs leaning in, rings and crosses between, a crown block under a small roof
        Vector3 Leg(float a, float b, float y) { float r = Mathf.Lerp(wide, neck, y / top); return new Vector3(dx + a * r, y, dz + b * r); }
        foreach (float a in Sides) foreach (float b in Sides) { p.Beam(Leg(a, b, 0.04f), Leg(a, b, top), 0.12f, f); p.Box(0.42f, 0.06f, 0.42f, dx + a * wide, 0.03f, dz + b * wide, steel); }
        float[] rings = [0.75f, 1.75f, 2.65f, 3.45f, 4.2f, top];
        for (int i = 0; i < rings.Length; i++)
            foreach (var (a0, b0, a1, b1) in new[] { (-1f, -1f, 1f, -1f), (1f, -1f, 1f, 1f), (1f, 1f, -1f, 1f), (-1f, 1f, -1f, -1f) })
            {
                p.Beam(Leg(a0, b0, rings[i]), Leg(a1, b1, rings[i]), 0.07f, i % 2 == 1 ? clip : f);
                if (i + 1 < rings.Length) p.Beam(i % 2 == 0 ? Leg(a0, b0, rings[i]) : Leg(a1, b1, rings[i]), i % 2 == 0 ? Leg(a1, b1, rings[i + 1]) : Leg(a0, b0, rings[i + 1]), 0.045f, steel);
            }
        p.Box(0.86f, 0.12f, 0.86f, dx, top + 0.06f, dz, f); p.Box(0.62f, 0.34f, 0.46f, dx, top + 0.29f, dz, clip); foreach (float s in Sides) p.Cyl(0.20f, 0.06f, dx, top + 0.34f, dz + s * 0.26f, f, new Vector3(90, 0, 0), seg: 18);
        p.Cyl(0.02f, 0.8f, dx + 0.32f, top + 0.5f, dz - 0.3f, steel, seg: 5); p.Lamp(0.08f, dx + 0.32f, top + 0.94f, dz - 0.3f, ViewStyle.Command.Beacon);
        p.Box(0.30f, 0.62f, 0.30f, dx, 3.05f, dz, white); p.Box(0.34f, 0.10f, 0.34f, dx, 2.80f, dz, clip); foreach (float s in Sides) p.Beam(new Vector3(dx + s * 0.08f, top, dz), new Vector3(dx + s * 0.08f, 3.36f, dz), 0.022f, WorksBlack);
        p.Cyl(0.065f, 2.75f, dx, 1.40f, dz, steel, seg: 12); for (int i = 0; i < 3; i++) p.Cyl(0.09f, 0.10f, dx, 0.95f + i * 0.7f, dz, f, seg: 12);
        // the wellhead: a collar with its bolts, the warm ring, a valve tree
        p.Cyl(0.58f, 0.12f, dx, 0.06f, dz, f, seg: 22); p.Cyl(0.44f, 0.30f, dx, 0.24f, dz, white, seg: 22); p.Cyl(0.47f, 0.06f, dx, 0.36f, dz, f, seg: 22); p.Cyl(0.36f, 0.04f, dx, 0.41f, dz, WaterHeat, seg: 22);
        p.Lamp(0.05f, dx + 0.46f, 0.52f, dz + 0.2f, WaterHeat); p.Vent(dx, 0.5f, dz, 0.12f);   // the warm hole breathes
        // the hose drum on its stand, the hose up over the crown
        float rx = dx - 2.05f;
        foreach (float z in Sides)
        {
            p.Cyl(0.84f, 0.06f, rx, 1.02f, dz + z * 0.42f, clip, new Vector3(90, 0, 0), seg: 26); p.Cyl(0.30f, 0.08f, rx, 1.02f, dz + z * 0.43f, f, new Vector3(90, 0, 0), seg: 18);
            for (int i = 0; i < 3; i++) p.Box(1.55f, 0.07f, 0.04f, rx, 1.02f, dz + z * 0.46f, f, new Vector3(0, 0, i * 60));
            foreach (float x in Sides) p.Beam(new Vector3(rx + x * 0.62f, 0.05f, dz + z * 0.56f), new Vector3(rx, 1.02f, dz + z * 0.56f), 0.09f, f);
            p.Box(1.6f, 0.08f, 0.16f, rx, 0.05f, dz + z * 0.56f, f);
        }
        for (int i = 0; i < 7; i++) p.Cyl(0.62f, 0.105f, rx, 1.02f, dz - 0.33f + i * 0.11f, i % 2 == 0 ? k.Water.Darkened(0.25f) : k.Water.Darkened(0.38f), new Vector3(90, 0, 0), seg: 24);
        p.Beam(new Vector3(rx + 0.42f, 1.48f, dz), new Vector3(dx - 0.22f, top + 0.22f, dz), 0.05f, k.Water.Darkened(0.25f));
        // the pump's house and the switchboard
        float hx = -w / 2 + 1.35f, hz = dz; var at = new Transform3D(Basis.Identity, new Vector3(hx, 0, hz));
        p.Mesh(CutBox((0.99f, 0.77f, 0.16f, 0), (0.99f, 0.77f, 0.16f, 0.14f), (0.95f, 0.73f, 0.16f, 0.17f)), at, f); p.Mesh(CutBox((0.95f, 0.73f, 0.16f, 0.14f), (0.95f, 0.73f, 0.16f, 1.45f), (0.76f, 0.54f, 0.13f, 1.66f)), at, white);
        p.Mesh(CutBox((0.965f, 0.745f, 0.16f, 1.16f), (0.965f, 0.745f, 0.16f, 1.30f), (0.93f, 0.71f, 0.16f, 1.32f)), at, p.Accent);
        p.Box(0.56f, 0.86f, 0.05f, hx - 0.30f, 0.66f, hz + 0.735f, white.Darkened(0.08f)); p.Box(0.05f, 0.16f, 0.07f, hx - 0.10f, 0.66f, hz + 0.755f, f); p.Box(0.56f, 0.56f, 0.04f, hx + 0.40f, 0.78f, hz + 0.73f, f); for (int i = 0; i < 6; i++) p.Box(0.48f, 0.035f, 0.05f, hx + 0.40f, 0.58f + i * 0.08f, hz + 0.75f, steel, new Vector3(25, 0, 0));
        p.Hazard(0.56f, 0.13f, new Vector3(hx + 0.40f, 0.36f, hz + 0.745f)); p.LampBox(0.36f, 0.05f, 0.06f, hx - 0.30f, 1.40f, hz + 0.72f, ViewStyle.Command.Flood); p.AirUnit(hx - 0.2f, 1.66f, hz, 0.56f); p.Cowl(hx + 0.45f, 1.66f, hz - 0.1f, 0.07f, 0.34f);
        p.Pipe(0.07f, k.Water, new Vector3(rx - 0.5f, 0.30f, dz + 0.30f), new Vector3(hx + 0.93f, 0.30f, dz + 0.30f)); p.Pipe(0.07f, k.Water, new Vector3(hx + 0.2f, 0.30f, hz + 0.70f), new Vector3(hx + 0.2f, 0.30f, d / 2 - 2.35f), new Vector3(hx + 0.2f, 0.62f, d / 2 - 1.85f));
        // the tank on three saddles: ribs, blue bands, domed ends, straps, a level gauge that glows, the catwalk and its ladder
        float tz = d / 2 - 1.35f, tx = -0.75f; const float r = 1.0f, ty = 1.36f, len = 4.6f;
        p.Cyl(r, len, tx, ty, tz, white, new Vector3(0, 0, 90), seg: 30);
        foreach (float s in Sides) { p.Mesh(new SphereMesh { Radius = r, Height = 0.62f, IsHemisphere = true, RadialSegments = 30, Rings = 6 }, new Transform3D(Basis.FromEuler(new Vector3(0, 0, -s * Mathf.Pi / 2)), new Vector3(tx + s * len / 2, ty, tz)), white); p.Cyl(r + 0.04f, 0.10f, tx + s * len / 2, ty, tz, f, new Vector3(0, 0, 90), seg: 30); p.Cyl(0.20f, 0.10f, tx + s * (len / 2 + 0.58f), ty, tz, f, new Vector3(0, 0, 90), seg: 16); p.Cyl(r + 0.022f, 0.30f, tx + s * 1.45f, ty, tz, k.Water, new Vector3(0, 0, 90), seg: 30); }
        foreach (float x in new[] { -0.95f, 0f, 0.95f }) p.Cyl(r + 0.03f, 0.06f, tx + x, ty, tz, white.Darkened(0.3f), new Vector3(0, 0, 90), seg: 30);
        foreach (float x in new[] { -1.85f, 0f, 1.85f }) { p.Box(0.26f, 0.72f, 1.70f, tx + x, 0.36f, tz, f); p.Box(0.42f, 0.06f, 1.95f, tx + x, 0.03f, tz, steel); p.Cyl(r + 0.045f, 0.09f, tx + x, ty, tz, f, new Vector3(0, 0, 90), seg: 30); p.Box(0.13f, 0.14f, 0.12f, tx + x, ty + 0.62f, tz + 0.86f, clip); }
        p.Box(0.16f, 1.0f, 0.10f, tx + 0.48f, ty, tz + 0.98f, f); p.LampBox(0.07f, 0.72f, 0.03f, tx + 0.48f, ty - 0.08f, tz + 1.04f, k.Water.Lightened(0.2f)); p.Hazard(0.62f, 0.26f, new Vector3(tx - 0.45f, ty + 0.02f, tz + 1.02f));
        p.Box(3.3f, 0.05f, 0.62f, tx, ty + r + 0.10f, tz, steel.Darkened(0.2f)); foreach (float s in Sides) { p.Box(3.3f, 0.03f, 0.03f, tx, ty + r + 0.80f, tz + s * 0.30f, clip); p.Box(3.3f, 0.03f, 0.03f, tx, ty + r + 0.46f, tz + s * 0.30f, steel); for (int i = 0; i < 4; i++) p.Box(0.04f, 0.74f, 0.04f, tx - 1.62f + i * 1.08f, ty + r + 0.45f, tz + s * 0.30f, steel); }
        p.Cyl(0.26f, 0.16f, tx + 0.5f, ty + r + 0.15f, tz, white, seg: 18); p.Cyl(0.28f, 0.05f, tx + 0.5f, ty + r + 0.22f, tz, f, seg: 18);
        float ladder = tx - 1.35f; foreach (float s in Sides) p.Beam(new Vector3(ladder + s * 0.19f, 0.04f, tz + 1.18f), new Vector3(ladder + s * 0.19f, ty + r + 0.10f, tz + 0.34f), 0.045f, steel); for (int i = 1; i < 9; i++) p.Box(0.38f, 0.03f, 0.03f, ladder, 0.04f + (ty + r + 0.06f) * i / 9f, tz + 1.18f - 0.84f * i / 9f, steel);
        // the filling arm: a post, a boom out over the lane, the hose hanging from it, posts to stop the rover
        float ax = w / 2 - 0.95f; p.Cyl(0.24f, 0.08f, ax, 0.04f, tz, f, seg: 14); p.Cyl(0.09f, 2.75f, ax, 1.38f, tz, white, seg: 14); p.Cyl(0.11f, 0.16f, ax, 1.5f, tz, clip, seg: 14); p.Box(0.36f, 0.46f, 0.22f, ax, 0.98f, tz + 0.14f, white); p.Box(0.24f, 0.16f, 0.02f, ax, 1.06f, tz + 0.26f, new Color(0.14f, 0.32f, 0.38f, HullLook.Screen));
        p.Pipe(0.06f, k.Water, new Vector3(tx + len / 2 + 0.3f, ty + 0.52f, tz), new Vector3(ax, ty + 0.52f, tz), new Vector3(ax, 2.72f, tz), new Vector3(ax, 2.72f, tz + 1.05f)); p.Beam(new Vector3(ax, 2.35f, tz), new Vector3(ax, 2.70f, tz + 0.62f), 0.06f, f); p.Box(0.13f, 0.13f, 0.7f, ax, 2.80f, tz + 0.6f, clip);
        p.Cyl(0.045f, 1.05f, ax, 2.15f, tz + 1.08f, WorksBlack, seg: 8); p.Cyl(0.075f, 0.18f, ax, 1.60f, tz + 1.08f, clip, seg: 12);
        foreach (float x in new[] { ax - 0.62f, ax + 0.62f }) p.Bollard(x, d / 2 - 0.2f); p.LightMast(-w / 2 + 0.25f, d / 2 - 0.3f, 3.6f, 0, 0);
    }

    /// <summary>The storage yard: a floor of fired slabs, a steel rack along the back half under a tarpaulin on bows, plate and beams on trestles, trunks,
    /// strapped bricks, a rack of flasks and drums, and a small orange hoist that reaches the lot.</summary>
    private static void StorageYard(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit; var s = ViewStyle.Shop;
        Color f = ViewStyle.HullFrame, steel = k.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, plate = s.MarsSteel;
        const float floor = 0.12f;
        p.Box(w - 0.1f, floor - 0.02f, d - 0.1f, 0, (floor - 0.02f) / 2, 0, f);
        int nx = 6, nz = 4; float sx = (w - 0.3f) / nx, sz = (d - 0.3f) / nz;
        for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) p.Box(sx - 0.03f, 0.05f, sz - 0.03f, (i - (nx - 1) / 2f) * sx, floor - 0.025f, (j - (nz - 1) / 2f) * sz, SinterSlab.Darkened(0.05f * ((i * 3 + j * 5) % 4)));
        foreach (float e in Sides) p.Hazard(0.9f, 0.09f, new Vector3(e * (w / 2 - 0.55f), 0.055f, d / 2 - 0.045f));
        p.Box(w - 1.5f, 0.012f, 0.06f, -0.3f, floor + 0.004f, d * 0.17f, s.Crane);

        // the rack: three bays, two shelves, the tarpaulin over the west two
        const int bays = 3; const float tall = 1.72f, deep = 0.92f;
        float x0 = -w / 2 + 0.3f, x1 = w / 2 - 1.55f, bay = (x1 - x0) / bays, rz = -d / 2 + 0.72f;
        for (int i = 0; i <= bays; i++)
        {
            float x = x0 + i * bay;
            foreach (float e in Sides) { p.Box(0.09f, tall, 0.09f, x, floor + tall / 2, rz + e * deep / 2, f); p.Box(0.2f, 0.04f, 0.2f, x, floor + 0.02f, rz + e * deep / 2, steel); p.Box(0.105f, 0.14f, 0.105f, x, floor + tall - 0.3f, rz + e * deep / 2, clip); }
            p.Beam(new Vector3(x, floor + 0.2f, rz - deep / 2), new Vector3(x, floor + tall - 0.2f, rz + deep / 2), 0.05f, f);
        }
        foreach (float y in new[] { 0.24f, 0.98f })
        {
            foreach (float e in Sides) p.Box(x1 - x0, 0.10f, 0.06f, (x0 + x1) / 2, floor + y, rz + e * deep / 2, s.Crane);
            p.Box(x1 - x0, 0.03f, deep - 0.06f, (x0 + x1) / 2, floor + y + 0.04f, rz, steel.Darkened(0.35f));
        }
        for (int i = 0; i < bays; i++)
            for (int up = 0; up < 2; up++)
            {
                float x = x0 + (i + 0.5f) * bay, y = floor + (up == 0 ? 0.30f : 1.04f);
                switch (i * 2 + up)
                {
                    case 0: foreach (float e in Sides) p.Trunk(bay * 0.42f, 0.46f, 0.66f, x + e * bay * 0.23f, y, rz, e < 0 ? white.Darkened(0.08f) : f.Lightened(0.06f)); break;
                    case 1: p.Trunk(bay * 0.8f, 0.42f, 0.66f, x, y, rz, white.Darkened(0.04f)); break;
                    case 2: for (int j = 0; j < 6; j++) p.Cyl(0.085f, bay * 0.9f, x, y + 0.085f + j / 3 * 0.15f, rz - 0.2f + j % 3 * 0.19f, j % 2 == 0 ? steel : steel.Darkened(0.12f), new Vector3(0, 0, 90), seg: 10); break;
                    case 3: foreach (float e in Sides) { p.Cyl(0.22f, 0.44f, x + e * bay * 0.22f, y + 0.22f, rz, e < 0 ? white : clip, seg: 16); foreach (float r in new[] { 0.1f, 0.34f }) p.Cyl(0.23f, 0.035f, x + e * bay * 0.22f, y + r, rz, f, seg: 16); } break;
                    case 4: p.Trunk(bay * 0.44f, 0.5f, 0.7f, x - bay * 0.22f, y, rz, clip.Darkened(0.12f)); p.Trunk(bay * 0.36f, 0.36f, 0.6f, x + bay * 0.22f, y, rz, white.Darkened(0.06f)); break;
                    default:   // a drum of cable on its stand
                        p.Cyl(0.24f, 0.40f, x - 0.1f, y + 0.34f, rz, WorksCopper.Darkened(0.15f), new Vector3(90, 0, 0), seg: 18);
                        foreach (float e in Sides) { p.Cyl(0.33f, 0.04f, x - 0.1f, y + 0.34f, rz + e * 0.22f, white.Darkened(0.1f), new Vector3(90, 0, 0), seg: 20); p.Cyl(0.09f, 0.05f, x - 0.1f, y + 0.34f, rz + e * 0.225f, f, new Vector3(90, 0, 0), seg: 10); }
                        p.Trunk(0.32f, 0.3f, 0.5f, x + 0.42f, y, rz, f.Lightened(0.08f)); break;
                }
            }
        // the tarpaulin: five strips over bows, orange along its hem, roped down to the slab behind
        float t0 = x0 - 0.12f, t1 = x0 + 2 * bay + 0.12f, tm = (t0 + t1) / 2, reach = deep / 2 + 0.22f;
        Vector2 Arc(int i) { float a = Mathf.DegToRad(162 - i * 28.8f); return new Vector2(-Mathf.Cos(a) * reach / 0.951f, floor + tall - 0.12f + 0.62f * Mathf.Sin(a)); }
        for (int i = 0; i < 5; i++)
        {
            Vector2 a = Arc(i), b = Arc(i + 1), m = (a + b) / 2; float len = a.DistanceTo(b), deg = Mathf.RadToDeg(Mathf.Atan2(b.Y - a.Y, b.X - a.X));
            p.Box(t1 - t0, 0.035f, len + 0.02f, tm, m.Y, rz - m.X, (i is 0 or 4 ? clip : white) with { A = HullLook.Matte }, new Vector3(deg, 0, 0));
            for (int j = 0; j <= 4; j++) p.Box(0.05f, 0.05f, len + 0.03f, t0 + 0.04f + (t1 - t0 - 0.08f) * j / 4, m.Y + 0.015f, rz - m.X, f, new Vector3(deg, 0, 0));
        }
        for (int j = 0; j <= 2; j++) p.Beam(new Vector3(t0 + 0.1f + (t1 - t0 - 0.2f) * j / 2, Arc(0).Y, rz - reach + 0.02f), new Vector3(t0 + 0.1f + (t1 - t0 - 0.2f) * j / 2, floor, -d / 2 + 0.1f), 0.02f, steel);

        // plate and beams on trestles, along the aisle
        float bx = x0 + 1.35f, bz = 0.12f;
        foreach (float e in new[] { -0.95f, 0, 0.95f }) { p.Box(0.12f, 0.2f, 0.92f, bx + e, floor + 0.1f, bz, f); }
        for (int i = 0; i < 5; i++) p.Box(2.5f - 0.13f * i, 0.045f, 0.44f, bx + 0.05f * i, floor + 0.225f + i * 0.05f, bz - 0.2f, plate.Lightened(0.05f * (i % 3)));
        foreach (float e in Sides) p.Box(0.06f, 0.29f, 0.48f, bx + e * 0.7f, floor + 0.325f, bz - 0.2f, clip);
        for (int i = 0; i < 3; i++) { float z = bz + 0.12f + (i % 2) * 0.19f, y = floor + 0.2f + i / 2 * 0.19f; foreach (float u in new[] { 0.015f, 0.165f }) p.Box(2.4f, 0.03f, 0.15f, bx, y + u, z, steel); p.Box(2.4f, 0.14f, 0.03f, bx, y + 0.09f, z, steel.Darkened(0.15f)); }

        // trunks by the front, one across two
        float cz = d / 2 - 0.62f;
        p.Trunk(0.86f, 0.52f, 0.66f, x0 + 0.5f, floor, cz, f.Lightened(0.05f)); p.Trunk(0.86f, 0.52f, 0.66f, x0 + 1.45f, floor, cz + 0.04f, white.Darkened(0.06f), 4);
        p.Trunk(0.80f, 0.42f, 0.58f, x0 + 0.9f, floor + 0.53f, cz, clip.Darkened(0.1f), -8);
        // bricks on pallets, strapped, one stack begun
        for (int stack = 0; stack < 2; stack++)
        {
            float x = 0.25f + stack * 1.02f; int high = stack == 0 ? 5 : 3;
            foreach (float a in new[] { -0.36f, 0, 0.36f }) p.Box(0.09f, 0.08f, 0.86f, x + a, floor + 0.04f, cz, f);
            p.Box(0.90f, 0.03f, 0.86f, x, floor + 0.09f, cz, steel.Darkened(0.2f));
            for (int y = 0; y < high; y++)
                for (int i = 0; i < 6; i++)
                {
                    if (stack == 1 && y == high - 1 && i > 2) continue;
                    bool turned = y % 2 == 1; float a = (i % 3 - 1) * 0.275f, b = (i / 3 - 0.5f) * 0.41f;
                    p.Box(turned ? 0.40f : 0.262f, 0.12f, turned ? 0.262f : 0.40f, x + (turned ? b : a), floor + 0.17f + y * 0.13f, cz + (turned ? a : b), IndBrick.Darkened(0.06f * ((i + y * 2) % 4)));
                }
            if (stack == 0) foreach (float e in Sides) { p.Box(0.05f, 0.67f, 0.85f, x + e * 0.2f, floor + 0.44f, cz, clip); }
        }
        // the east side: flasks upright in a cage, drums in front of them
        float ex = w / 2 - 0.62f;
        for (int i = 0; i < 4; i++)
        {
            float x = ex - 0.2f + i % 2 * 0.42f, z = -0.28f + i / 2 * 0.42f; Color c = i is 1 or 2 ? white : white.Darkened(0.08f);
            p.Cyl(0.155f, 0.92f, x, floor + 0.46f, z, c, seg: 14); p.Ball(0.155f, x, floor + 0.92f, z, c, half: true); p.Cyl(0.05f, 0.12f, x, floor + 1.1f, z, steel, seg: 8); p.Cyl(0.16f, 0.1f, x, floor + 0.74f, z, i % 2 == 0 ? clip : p.Accent, seg: 14);
        }
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.06f, 1.0f, 0.06f, ex + a * 0.44f, floor + 0.5f, -0.07f + b * 0.44f, f);
        foreach (float y in new[] { 0.36f, 0.94f }) { foreach (float b in Sides) p.Box(0.94f, 0.05f, 0.04f, ex, floor + y, -0.07f + b * 0.45f, s.Crane); foreach (float a in Sides) p.Box(0.04f, 0.05f, 0.94f, ex + a * 0.45f, floor + y, -0.07f, s.Crane); }
        for (int i = 0; i < 4; i++)
        {
            float x = ex - 0.24f + i % 2 * 0.52f, z = 0.92f + i / 2 * 0.52f; Color c = i switch { 0 => clip, 3 => p.Accent.Darkened(0.1f), 1 => white, _ => white.Darkened(0.1f) };
            p.Cyl(0.23f, 0.62f, x, floor + 0.31f, z, c, seg: 18); foreach (float y in new[] { 0.03f, 0.22f, 0.42f, 0.60f }) p.Cyl(0.24f, 0.03f, x, floor + y, z, f, seg: 18); p.Cyl(0.045f, 0.03f, x + 0.1f, floor + 0.635f, z, steel, seg: 8);
        }
        // the hoist on the north-east corner: a post, a boom over the yard with its ram, the hook on its line
        Vector3 root = new(w / 2 - 0.55f, floor, -d / 2 + 0.62f), neck = root + new Vector3(0, 1.75f, 0), elbow = neck + new Vector3(-0.55f, 0.62f, 0.5f), tip = elbow + new Vector3(-0.95f, 0.02f, 0.86f);
        p.Cyl(0.30f, 0.10f, root.X, floor + 0.05f, root.Z, f, seg: 16); p.Cyl(0.17f, 1.3f, root.X, floor + 0.7f, root.Z, white, seg: 14); p.Cyl(0.20f, 0.14f, root.X, floor + 0.42f, root.Z, f, seg: 14);
        p.Cyl(0.22f, 0.36f, root.X, floor + 1.5f, root.Z, clip, seg: 14); p.Beam(neck, elbow, 0.19f, clip); p.Beam(elbow, tip, 0.14f, clip); p.Beam(root + new Vector3(-0.14f, 1.5f, 0.13f), neck + (elbow - neck) * 0.75f + new Vector3(0, -0.12f, 0), 0.07f, steel);
        p.Ball(0.14f, elbow.X, elbow.Y, elbow.Z, f); p.Ball(0.09f, tip.X, tip.Y, tip.Z, f);
        p.Beam(tip, tip - new Vector3(0, 0.95f, 0), 0.025f, WorksBlack); p.Box(0.13f, 0.16f, 0.1f, tip.X, tip.Y - 0.95f, tip.Z, clip); p.Beam(tip - new Vector3(0, 1.0f, 0), tip - new Vector3(-0.05f, 1.16f, 0), 0.04f, steel);
        p.LightMast(-w / 2 + 0.24f, d / 2 - 0.24f, 2.5f, 0, 0);
    }

    private sealed partial class KitParts
    {
        /// <summary>What the crew quarters carry on their back and sides: the roof array in real cells, orange straps with their ratchets, a lit equipment box, pipes in
        /// clips down one flank, a ladder and a handrail.</summary>
        public void H1Dress(float y, float r, float from, float to, float panelX, float top)
        {
            Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
            // the array: two rows of four framed panes, tilted as one
            var tilt = new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(15), 0, 0)), new Vector3(panelX, top + 0.33f, 0));
            void On(float sx, float sy, float sz, float x, float up, float z, Color c) => Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, tilt * new Transform3D(Basis.Identity, new Vector3(x, up, z)), c);
            On(4.08f, 0.05f, 2.58f, 0, -0.03f, 0, ViewStyle.Solar.Frame);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                {
                    float cx = (i - 1.5f) * 1.01f, cz = (j - 0.5f) * 1.27f;
                    On(0.95f, 0.03f, 1.21f, cx, 0.01f, cz, HullLook.Glazed(ViewStyle.Solar.Panel));
                    for (int n = 1; n < 3; n++) On(0.012f, 0.004f, 1.19f, cx - 0.475f + n * 0.95f / 3, 0.027f, cz, ViewStyle.Solar.Line); for (int n = 1; n < 4; n++) On(0.93f, 0.004f, 0.012f, cx, 0.027f, cz - 0.605f + n * 1.21f / 4, ViewStyle.Solar.Line);
                }
            foreach (float s in Sides) { On(4.0f, 0.07f, 0.07f, 0, -0.09f, s * 0.75f, f); On(0.10f, 0.05f, 0.10f, s * 1.9f, 0.02f, 1.27f, clip); }
            // the straps, clear of the portholes, a ratchet on each side at the waist
            foreach (float x in new[] { -1.62f, 3.02f })
            {
                Cyl(r + 0.05f, 0.14f, x, y, 0, clip, new Vector3(0, 0, 90), seg: 36);
                foreach (float s in Sides) { Box(0.22f, 0.30f, 0.10f, x, y - 0.35f, s * (r + 0.05f), f); Box(0.12f, 0.10f, 0.12f, x, y - 0.28f, s * (r + 0.07f), clip.Darkened(0.25f)); }
            }
            // stringers along the hull, so its sheets have something to be bolted to
            foreach (float deg in new[] { 40f, 66f, 114f, 140f })
            {
                float a = Mathf.DegToRad(deg);
                Box(to - from - 0.4f, 0.05f, 0.09f, (from + to) / 2, y + Mathf.Sin(a) * (r + 0.01f), Mathf.Cos(a) * (r + 0.01f), white.Darkened(0.14f), new Vector3(90 - deg, 0, 0));
            }
            // the south flank: an equipment box with its screen and a warm lamp, two pipes in clips from the tanks down to the skid
            float bx = -3.05f, bz = r - 0.02f;
            Box(0.62f, 0.66f, 0.26f, bx, y - 0.62f, bz, white.Darkened(0.08f)); Box(0.66f, 0.06f, 0.30f, bx, y - 0.27f, bz, f); Box(0.26f, 0.18f, 0.02f, bx - 0.12f, y - 0.50f, bz + 0.14f, new Color(0.14f, 0.32f, 0.36f, HullLook.Screen)); Box(0.10f, 0.16f, 0.03f, bx + 0.18f, y - 0.52f, bz + 0.14f, clip); Hazard(0.5f, 0.13f, new Vector3(bx, y - 0.84f, bz + 0.145f));
            foreach (var (x, c) in new[] { (-2.22f, ViewStyle.Kit.Water), (-2.06f, steel) })
            {
                for (int i = 0; i < 6; i++) { float a = Mathf.DegToRad(84f - i * 17f), b = Mathf.DegToRad(84f - (i + 1) * 17f), q = r + 0.07f; Beam(new Vector3(x, y + Mathf.Sin(a) * q, Mathf.Cos(a) * q), new Vector3(x, y + Mathf.Sin(b) * q, Mathf.Cos(b) * q), 0.055f, c); }
            }
            foreach (float deg in new[] { 60f, 30f, 4f }) { float a = Mathf.DegToRad(deg); Box(0.36f, 0.07f, 0.13f, -2.14f, y + Mathf.Sin(a) * (r + 0.06f), Mathf.Cos(a) * (r + 0.06f), f, new Vector3(90 - deg, 0, 0)); }
            // the way up: a ladder bent to the north flank, the rail along the top
            for (int i = 0; i < 12; i++) { float a = Mathf.DegToRad(100f + i * 8f), q = r + 0.10f; Box(0.40f, 0.03f, 0.04f, 1.75f, y + Mathf.Sin(a) * q, Mathf.Cos(a) * q, steel); }
            foreach (float s in Sides) for (int i = 0; i < 6; i++) { float a = Mathf.DegToRad(98f + i * 15.5f), b = Mathf.DegToRad(98f + (i + 1) * 15.5f), q = r + 0.10f; Beam(new Vector3(1.75f + s * 0.2f, y + Mathf.Sin(a) * q, Mathf.Cos(a) * q), new Vector3(1.75f + s * 0.2f, y + Mathf.Sin(b) * q, Mathf.Cos(b) * q), 0.04f, clip); }
            // round the end cap: a ring, a hatch plate, a lamp over it
            Cyl(r * 0.52f, 0.10f, to + 0.92f, y, 0, f, new Vector3(0, 0, 90), topR: r * 0.52f, seg: 28); Cyl(r * 0.46f, 0.12f, to + 0.93f, y, 0, white, new Vector3(0, 0, 90), seg: 28); Cyl(0.20f, 0.12f, to + 0.97f, y, 0, f, new Vector3(0, 0, 90), seg: 16); for (int i = 0; i < 3; i++) Box(0.05f, 0.05f, 0.62f, to + 1.03f, y, 0, steel, new Vector3(i * 60, 0, 0));
        }
    }
}
