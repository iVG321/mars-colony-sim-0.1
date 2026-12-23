using Godot;

namespace MarsColony.View.Models;

/// <summary>The Mars industry chain's looks (m1-industry): digger, smelter, workshop, metal shop, polymer plant. Plain kit
/// parts on the shared skid, one accent stripe each, so the chain reads at a glance: dirt in at the digger, steel out at the shop.
/// The brick press keeps the kit's Press look.</summary>
public static partial class Models
{
    static readonly Color IndRegolith = new(0.58f, 0.38f, 0.26f), IndRefractory = new(0.72f, 0.66f, 0.58f),
        IndHot = new(1.0f, 0.45f, 0.10f), IndFilm = new(0.90f, 0.93f, 0.95f), IndBrick = new(0.56f, 0.30f, 0.20f);

    // a bench arm: how high its shoulder is, its two links, and where the jig stands on the bench. data/machines.json turns the joints
    const float ArmFootM = 0.16f, ArmUpM = 0.36f, ArmForeM = 0.32f, ArmJigX = -0.04f;

    static void Blank(KitParts p)
    {
        p.Box(0.15f, 0.07f, 0.10f, 0, 0, 0, ViewStyle.Shop.MarsSteel.Lightened(0.25f));
        p.Box(0.05f, 0.03f, 0.105f, 0.02f, 0.035f, 0, ViewStyle.Kit.Steel);
    }

    /// <summary>A robot arm on a bench: a turning foot, two links, a wrist with a torch or a gripper. At rest it stands straight up.</summary>
    static void Arm(KitParts p, string name, Vector3 at, float yawDeg, bool torch)
    {
        var c = ViewStyle.Shop.Crane; var f = ViewStyle.HullFrame; var k = ViewStyle.Kit;
        var z = new Vector3(90, 0, 0);
        p.Cyl(0.10f, 0.05f, at.X, at.Y + 0.025f, at.Z, f, seg: 16);
        var shoulder = at + new Vector3(0, ArmFootM, 0); var elbow = shoulder + new Vector3(0, ArmUpM, 0); var wrist = elbow + new Vector3(0, ArmForeM, 0);
        p.Moving(name + "_foot", at + new Vector3(0, 0.05f, 0), () => { p.Cyl(0.075f, 0.07f, 0, 0.035f, 0, c, seg: 14); foreach (float s in Sides) p.Box(0.10f, 0.12f, 0.025f, 0, 0.10f, s * 0.055f, c); }, yawDeg: yawDeg);
        p.Moving(name + "_up", shoulder, () => { p.Cyl(0.052f, 0.14f, 0, 0, 0, f, z, seg: 14); p.Box(0.075f, ArmUpM - 0.03f, 0.07f, 0, ArmUpM / 2, 0, c); p.Box(0.03f, ArmUpM * 0.7f, 0.015f, 0, ArmUpM / 2, 0.042f, k.Dark); }, on: name + "_foot", yawDeg: yawDeg);
        p.Moving(name + "_fore", elbow, () => { p.Cyl(0.045f, 0.12f, 0, 0, 0, f, z, seg: 14); p.Box(0.055f, ArmForeM - 0.03f, 0.05f, 0, ArmForeM / 2, 0, ViewStyle.HullWhite); }, on: name + "_up", yawDeg: yawDeg);
        p.Moving(name + "_wrist", wrist, () =>
        {
            p.Cyl(0.032f, 0.09f, 0, 0, 0, f, z, seg: 12);
            if (torch) { p.Cyl(0.018f, 0.10f, 0, 0.06f, 0, k.Steel, seg: 8); p.Cyl(0.012f, 0.05f, 0, 0.13f, 0, new Color(0.62f, 0.34f, 0.17f), topR: 0.004f, seg: 8); }
            else { p.Box(0.05f, 0.04f, 0.13f, 0, 0.05f, 0, f); foreach (float s in Sides) p.Box(0.03f, 0.08f, 0.015f, 0, 0.10f, s * 0.058f, k.Steel); }
        }, on: name + "_fore", yawDeg: yawDeg);
    }

    /// <summary>The workshop: a pressurised module with a lathe, a bench and a crucible inside.</summary>
    private static void WorkshopRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        float y = KitFloorM, north = -d / 2 + KitWallT;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        var f = ViewStyle.HullFrame;
        float mz = north + 0.42f, lx = -w / 2 + 1.0f;
        // the lathe: a cast bed on two feet, the headstock and its chuck, a tailstock, the tool post on its carriage, a tray for the chips
        foreach (float s in Sides) p.Box(0.24f, 0.55f, 0.46f, lx + s * 0.50f, y + 0.275f, mz, k.Cabinet.Darkened(0.25f));
        p.Box(0.74f, 0.05f, 0.44f, lx, y + 0.34f, mz, f);
        p.Box(1.40f, 0.16f, 0.34f, lx, y + 0.63f, mz, k.Steel.Darkened(0.2f));
        foreach (float s in Sides) p.Box(1.30f, 0.03f, 0.05f, lx, y + 0.725f, mz + s * 0.12f, k.Steel.Lightened(0.2f));
        p.Box(0.36f, 0.46f, 0.42f, lx - 0.50f, y + 0.94f, mz, ViewStyle.HullWhite);
        p.Box(0.365f, 0.07f, 0.425f, lx - 0.50f, y + 1.10f, mz, p.Accent);
        p.Box(0.20f, 0.13f, 0.012f, lx - 0.50f, y + 0.97f, mz + 0.215f, FitScreen);
        p.Box(0.16f, 0.24f, 0.22f, lx + 0.56f, y + 0.84f, mz, ViewStyle.HullWhite);
        p.Cyl(0.03f, 0.16f, lx + 0.42f, y + 0.93f, mz, k.Steel, new Vector3(0, 0, 90), topR: 0.012f, seg: 10);
        p.Moving("chuck", new Vector3(lx - 0.31f, y + 0.93f, mz), () =>
        {
            p.Cyl(0.13f, 0.07f, 0.035f, 0, 0, k.Steel, new Vector3(0, 0, 90), seg: 18);
            for (int i = 0; i < 3; i++) { float a = Mathf.Tau * i / 3; p.Box(0.06f, 0.09f, 0.05f, 0.09f, Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f, k.Dark, new Vector3(Mathf.RadToDeg(a), 0, 0)); }
            p.Cyl(0.045f, 0.34f, 0.24f, 0, 0, ViewStyle.Shop.MarsSteel.Lightened(0.25f), new Vector3(0, 0, 90), seg: 8);
            p.Cyl(0.030f, 0.24f, 0.52f, 0, 0, ViewStyle.Shop.MarsSteel.Lightened(0.35f), new Vector3(0, 0, 90), seg: 8);
        });
        p.Moving("carriage", new Vector3(lx + 0.18f, y + 0.74f, mz + 0.05f), () =>
        {
            p.Box(0.22f, 0.05f, 0.40f, 0, 0.02f, 0, f);
            p.Box(0.12f, 0.10f, 0.12f, 0, 0.09f, 0.10f, ViewStyle.Shop.Crane);
            p.Box(0.03f, 0.03f, 0.14f, 0, 0.16f, 0.06f, k.Steel);
            p.Cyl(0.05f, 0.03f, 0, 0.02f, 0.22f, k.Steel, new Vector3(90, 0, 0), seg: 12);
        });
        // the scrap crucible in its coil, the melt showing over the rim
        p.Cyl(0.23f, 0.10f, 0.02f, y + 0.05f, mz, f, seg: 18);
        p.Cyl(0.19f, 0.46f, 0.02f, y + 0.30f, mz, IndRefractory, seg: 18);
        for (int i = 0; i < 4; i++) p.Cyl(0.205f, 0.03f, 0.02f, y + 0.16f + i * 0.09f, mz, new Color(0.62f, 0.34f, 0.17f), seg: 18);
        p.Cyl(0.22f, 0.05f, 0.02f, y + 0.55f, mz, f, seg: 18);
        p.Moving("melt", new Vector3(0.02f, y + 0.578f, mz), () => p.Cyl(0.16f, 0.012f, 0, 0, 0, IndHot, seg: 18), hot: true);
        // the parts bench: drawers under a steel top, a jig in the middle, a tray of blanks, and the two arms that build on it
        float bx = w / 2 - 1.02f, top = y + 0.86f;
        p.Box(1.50f, 0.05f, 0.66f, bx, top - 0.025f, mz, k.Steel);
        foreach (float s in Sides)
        {
            p.Box(0.42f, 0.72f, 0.56f, bx + s * 0.50f, y + 0.42f, mz, k.Cabinet.Darkened(0.15f));
            for (int i = 0; i < 3; i++) { p.Box(0.38f, 0.19f, 0.015f, bx + s * 0.50f, y + 0.20f + i * 0.22f, mz + 0.285f, ViewStyle.HullWhite); p.Box(0.14f, 0.02f, 0.02f, bx + s * 0.50f, y + 0.25f + i * 0.22f, mz + 0.30f, k.Dark); }
        }
        p.Box(1.50f, 0.42f, 0.02f, bx, top + 0.30f, mz - 0.32f, f);                                                    // the tool board
        for (int i = 0; i < 6; i++) p.Box(0.04f, 0.16f + 0.05f * (i % 3), 0.02f, bx - 0.6f + i * 0.24f, top + 0.32f, mz - 0.30f, i % 2 == 0 ? k.Steel : ViewStyle.Shop.Crane);
        p.Box(0.26f, 0.05f, 0.22f, bx + ArmJigX, top + 0.025f, mz + 0.02f, k.Dark);
        p.Box(0.26f, 0.03f, 0.20f, bx + 0.44f, top + 0.015f, mz + 0.20f, ViewStyle.Shop.Crane);
        Arm(p, "weld", new Vector3(bx - 0.58f, top, mz - 0.10f), 0, torch: true);
        Arm(p, "hand", new Vector3(bx + 0.56f, top, mz - 0.14f), 180, torch: false);
        p.Moving("job", new Vector3(bx + ArmJigX, top + 0.09f, mz + 0.02f), () => Blank(p));
        p.Moving("held", new Vector3(bx + 0.56f, top + ArmFootM + ArmUpM + ArmForeM + 0.13f, mz - 0.14f), () => Blank(p), on: "hand_wrist");
        p.Floor = (new Vector3(0, 0, d / 2 - KitWallT - 0.75f), 0.5f);
        p.Layer = KitParts.Layers.Body;
        p.ModuleHull(w, d, h);
    }

    /// <summary>The metal shop: an open shed of trusses under a lean roof along the back, a gantry crane over the floor, the induction furnace
    /// with its ladle, a mill, and the plates and bars it works on.</summary>
    private static void MetalShop(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.Shop;
        var f = ViewStyle.HullFrame;
        const float floor = 0.15f, top = 3.0f;
        p.Box(w - 0.2f, floor, d - 0.2f, 0, floor / 2, 0, IndBrick);   // the brick floor
        foreach (float z in Sides) p.Box(w - 0.5f, 0.012f, 0.07f, 0, floor + 0.004f, z * (d / 2 - 0.45f), s.Crane);   // the walkway's lines
        float px = w / 2 - 0.2f, pz = d / 2 - 0.2f;
        int bays = Math.Max(2, (int)Mathf.Round(w / 2.2f));
        foreach (float z in Sides)
        {
            for (int i = 0; i <= bays; i++)
            {
                float x = -px + 2 * px * i / bays;
                if (i > 0 && i < bays && z > 0) continue;                              // the front stays open to the crane
                p.Box(0.14f, top, 0.14f, x, top / 2, z * pz, f);
                p.Box(0.30f, 0.05f, 0.30f, x, floor + 0.02f, z * pz, k.Steel);
            }
            // a truss along each side: two chords and the lacing between
            foreach (float y in new[] { top, top - 0.36f }) p.Box(2 * px, 0.09f, 0.12f, 0, y, z * pz, f);
            int lace = Math.Max(4, (int)(w / 0.55f));
            float run = 2 * px / lace, deg = Mathf.RadToDeg(Mathf.Atan2(0.36f, run)), len = Mathf.Sqrt(run * run + 0.36f * 0.36f);
            for (int i = 0; i < lace; i++) p.Box(len, 0.045f, 0.05f, -px + run * (i + 0.5f), top - 0.18f, z * pz, f, new Vector3(0, 0, i % 2 == 0 ? deg : -deg));
            p.Box(2 * px, 0.07f, 0.10f, 0, top - 0.44f, z * (pz - 0.10f), s.Crane.Darkened(0.35f));       // the crane's rail
        }
        foreach (float x in Sides) p.Box(0.12f, 0.12f, 2 * pz, x * px, top, 0, f);
        // the lean roof over the back third, ribbed
        float rz = d * 0.36f;
        p.Box(w - 0.1f, 0.05f, rz, 0, top + 0.17f, -pz + rz / 2 - 0.1f, ViewStyle.HullWhite, new Vector3(7, 0, 0));
        int ribs = Math.Max(4, (int)(w / 0.7f));
        for (int i = 0; i <= ribs; i++) p.Box(0.05f, 0.05f, rz, (w - 0.2f) * (i / (float)ribs - 0.5f), top + 0.21f, -pz + rz / 2 - 0.1f, k.Steel, new Vector3(7, 0, 0));
        // the gantry: a box girder in crane yellow with dark ends, its trolley, the cables, the hook block and its load
        float gx = -0.3f, gy = top - 0.30f;
        p.Box(0.24f, 0.26f, 2 * pz - 0.1f, gx, gy, 0, s.Crane);
        foreach (float z in Sides) p.Box(0.46f, 0.20f, 0.20f, gx, gy - 0.02f, z * (pz - 0.10f), f);
        p.Box(0.42f, 0.24f, 0.40f, gx, gy - 0.20f, 0.25f, f);
        p.Box(0.20f, 0.14f, 0.30f, gx + 0.26f, gy - 0.18f, 0.25f, s.Crane);
        foreach (float z in new[] { 0.17f, 0.33f }) p.Cyl(0.012f, 0.62f, gx, gy - 0.60f, z, k.Dark, seg: 5);
        p.Box(0.14f, 0.18f, 0.24f, gx, gy - 0.95f, 0.25f, s.Crane);
        p.Cyl(0.03f, 0.16f, gx, gy - 1.11f, 0.25f, k.Steel, seg: 8);
        // the induction furnace on its stand, the melt showing, a rim, cables to its white cabinet
        float fx = -w / 2 + 0.95f, fz = -0.15f;
        p.Cyl(0.66f, 0.12f, fx, floor + 0.06f, fz, f, seg: 20);
        p.Cyl(0.52f, 0.86f, fx, floor + 0.55f, fz, k.Steel.Darkened(0.15f), seg: 20);
        foreach (float y in new[] { 0.24f, 0.44f, 0.64f }) p.Cyl(0.545f, 0.06f, fx, floor + y, fz, new Color(0.62f, 0.34f, 0.17f), seg: 20);   // its copper coil
        p.Cyl(0.58f, 0.10f, fx, floor + 0.99f, fz, f, seg: 20);
        p.Cyl(0.555f, 0.05f, fx, floor + 0.86f, fz, p.Accent, seg: 20);
        p.Lamps.Add((new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.02f, RadialSegments = 20 }, new Transform3D(Basis.Identity, new Vector3(fx, floor + 1.045f, fz)), IndHot));
        p.Box(0.62f, 1.25f, 0.46f, fx, floor + 0.62f, -pz + 0.36f, ViewStyle.HullWhite);
        for (int i = 0; i < 4; i++) p.Box(0.42f, 0.03f, 0.02f, fx, floor + 0.86f + i * 0.07f, -pz + 0.60f, k.Dark);
        p.Box(0.10f, 0.08f, 0.02f, fx + 0.18f, floor + 0.62f, -pz + 0.60f, s.Crane);
        p.Cyl(0.04f, 0.5f, fx + 0.12f, floor + 0.18f, -pz + 0.80f, k.Dark, new Vector3(90, 0, 0), seg: 8);
        // the mill: a cast bed, its table with a block on it, the column, the head and spindle
        float mx = w / 2 - 1.05f, mz = -0.1f;
        p.Box(1.15f, 0.55f, 0.72f, mx, floor + 0.275f, mz, k.Cabinet.Darkened(0.25f));
        p.Box(1.25f, 0.08f, 0.50f, mx, floor + 0.60f, mz + 0.08f, k.Steel);
        p.Box(0.26f, 0.16f, 0.20f, mx - 0.1f, floor + 0.72f, mz + 0.08f, k.Steel.Lightened(0.2f));
        p.Box(0.40f, 1.45f, 0.34f, mx, floor + 0.95f, mz - 0.38f, ViewStyle.HullWhite);
        p.Box(0.36f, 0.42f, 0.52f, mx, floor + 1.42f, mz + 0.02f, ViewStyle.HullWhite);
        p.Cyl(0.07f, 0.24f, mx, floor + 1.10f, mz + 0.08f, k.Steel, seg: 10);
        p.Cyl(0.025f, 0.16f, mx, floor + 0.92f, mz + 0.08f, k.Dark, seg: 8);
        p.Box(0.05f, 0.30f, 0.26f, mx + 0.40f, floor + 1.15f, mz + 0.24f, f, new Vector3(0, -20, 0));
        // plates leaning in a rack at the back, bars on trestles in front
        float bx = Mathf.Min(0.6f, w / 2 - 2.2f);
        for (int i = 0; i < 4; i++) p.Box(1.0f, 0.78f, 0.03f, bx, floor + 0.44f, -pz + 0.36f + i * 0.09f, s.MarsSteel.Lightened(0.05f * i), new Vector3(-10, 0, 0));
        p.Box(1.1f, 0.07f, 0.55f, bx, floor + 0.035f, -pz + 0.50f, f);
        foreach (float x in Sides) p.Box(0.07f, 0.34f, 0.34f, x * 0.62f, floor + 0.17f, pz - 0.30f, f);
        for (int i = 0; i < 6; i++) p.Cyl(0.035f, 1.7f, 0, floor + 0.375f + (i / 4) * 0.065f, pz - 0.41f + (i % 4) * 0.075f + (i / 4) * 0.035f, k.Steel, new Vector3(0, 0, 90), seg: 8);
    }

    /// <summary>HAL's humble hamster wheel: a wheel of rungs between two trestles, a belt to a small electrolyser, a water bottle on a hook.</summary>
    private static void HamsterWheel(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        const float r = 0.95f, cy = 1.15f, cx = -0.35f;
        p.Box(w - 0.2f, 0.08f, d - 0.3f, 0, 0.04f, 0, k.Dark);
        const int n = 20;
        p.Moving("wheel", new Vector3(cx, cy, 0), () =>
        {
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Tau * i / n, x = r * Mathf.Cos(a), y = r * Mathf.Sin(a), deg = Mathf.RadToDeg(a);
                foreach (float z in new[] { -0.36f, 0.36f }) p.Box(0.07f, Mathf.Tau * r / n * 1.04f, 0.06f, x, y, z, p.Accent, new Vector3(0, 0, deg));   // the two rims
                p.Box(0.04f, 0.09f, 0.72f, x, y, 0, k.Pale, new Vector3(0, 0, deg));   // the rungs
                if (i % 5 == 0) p.Box(r, 0.05f, 0.05f, r / 2 * Mathf.Cos(a), r / 2 * Mathf.Sin(a), 0.36f, k.Steel, new Vector3(0, 0, deg));   // four spokes
            }
        });
        p.Cyl(0.06f, 1.1f, cx, cy, 0, k.Steel, new Vector3(90, 0, 0), seg: 10);
        foreach (float z in new[] { -0.5f, 0.5f }) foreach (float s in new[] { -1f, 1f }) p.Box(0.08f, 1.24f, 0.08f, cx + s * 0.28f, 0.6f, z, k.Steel, new Vector3(0, 0, s * 26));   // the trestles
        p.Box(0.65f, 0.8f, 0.8f, w / 2 - 0.5f, 0.48f, 0, k.Cabinet);
        p.Box(0.5f, 0.08f, 0.6f, w / 2 - 0.5f, 0.92f, 0, p.Accent);
        p.Cyl(0.13f, 0.5f, w / 2 - 0.35f, 1.2f, -0.2f, k.Pale, seg: 12);   // the water bottle
        p.Cyl(0.09f, 0.6f, w / 2 - 0.62f, 1.25f, 0.2f, k.Steel, seg: 12);   // the O2 bottle
    }

    /// <summary>The supply works: a long shed of Mars steel under a saw-tooth roof, open on its south side; two furnaces and a row of mills on a
    /// brick floor under the gantry, and the racks of finished spares at the east end.</summary>
    private static void SupplyWorks(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.Shop;
        p.Box(w - 0.2f, 0.15f, d - 0.2f, 0, 0.075f, 0, IndBrick);
        float top = 3.8f, x0 = -w / 2 + 0.25f, z0 = d / 2 - 0.25f;
        const int bays = 4;
        float bay = (w - 0.5f) / bays;
        for (int i = 0; i <= bays; i++)
            foreach (float z in new[] { -z0, z0 }) p.Box(0.18f, top, 0.18f, x0 + i * bay, top / 2, z, s.MarsSteel);
        foreach (float z in new[] { -z0, z0 }) p.Box(w - 0.3f, 0.22f, 0.2f, 0, top, z, s.MarsSteel);
        p.Box(w - 0.5f, top - 0.9f, 0.08f, 0, 0.15f + (top - 0.9f) / 2, -z0, IndBrick.Darkened(0.08f));   // the north wall
        for (int i = 0; i < bays; i++)   // the saw teeth: a sloped sheet and a strip of glazing each
        {
            float x = x0 + (i + 0.5f) * bay;
            p.Box(bay * 1.05f, 0.08f, d * 0.5f, x, top + 0.55f, -d * 0.24f, s.MarsSteel.Lightened(0.12f), new Vector3(0, 0, 22));
            p.Box(0.05f, 0.7f, d * 0.48f, x + bay * 0.46f, top + 0.5f, -d * 0.24f, k.Dark);
        }
        p.Box(0.24f, 0.26f, d - 0.4f, -0.6f, top - 0.25f, 0, s.Crane);   // the gantry and its hoist
        p.Box(0.5f, 0.35f, 0.5f, -0.6f, top - 0.55f, 0.6f, s.Crane.Darkened(0.2f));
        for (int i = 0; i < 2; i++)   // the furnaces
        {
            float x = -w / 2 + 1.3f + i * 1.7f;
            p.Cyl(0.65f, 1.2f, x, 0.75f, -0.9f, k.Steel, seg: 16);
            p.Cyl(0.67f, 0.1f, x, 1.15f, -0.9f, p.Accent, seg: 16);
            p.LampBox(0.36f, 0.05f, 0.36f, x, 1.38f, -0.9f, IndHot);
            p.Cyl(0.16f, 2.9f, x, 2.9f, -z0 + 0.35f, k.Dark, seg: 10);   // its stack, up past the roof
            p.Vent(x, 4.4f, -z0 + 0.35f, 0.16f);
        }
        for (int i = 0; i < 3; i++)   // the mills
        {
            float x = 0.4f + i * 1.45f;
            p.Box(1.1f, 0.95f, 0.8f, x, 0.62f, -1.0f, k.Pale);
            p.Box(0.32f, 0.6f, 0.32f, x, 1.4f, -1.0f, k.Dark);
        }
        for (int i = 0; i < 3; i++)   // the racks of finished spares
            for (int y = 0; y < 2; y++)
                p.Box(0.8f, 0.55f, 0.6f, w / 2 - 0.8f - i * 0.95f, 0.45f + y * 0.6f, z0 - 0.6f, (i + y) % 2 == 0 ? k.Cabinet : k.Pale);
    }
}
