using Godot;

namespace MarsColony.View.Models;

/// <summary>The Mars industry chain's looks (m1-industry): digger, smelter, workshop, metal shop, polymer plant, slag heap. Plain kit
/// parts on the shared skid, one accent stripe each, so the chain reads at a glance: dirt in at the digger, steel out at the shop.
/// The brick press keeps the kit's Press look.</summary>
public static partial class Models
{
    static readonly Color IndRegolith = new(0.58f, 0.38f, 0.26f), IndSlag = new(0.27f, 0.23f, 0.22f), IndRefractory = new(0.72f, 0.66f, 0.58f),
        IndHot = new(1.0f, 0.45f, 0.10f), IndFilm = new(0.90f, 0.93f, 0.95f), IndBrick = new(0.56f, 0.30f, 0.20f);

    /// <summary>The regolith digger: a mast with a boom, the drag bucket out on its cable, and the heap it fills.</summary>
    private static void Digger(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        float mx = -w / 2 + 0.8f, mz = -d / 2 + 0.8f;
        p.Box(1.2f, 0.5f, 1.2f, mx, 0.25f, mz, k.Steel);   // the winch house
        p.Box(1.22f, 0.1f, 1.22f, mx, 0.45f, mz, p.Accent);
        p.Cyl(0.09f, 3.2f, mx, 0.5f + 1.6f, mz, k.Dark, seg: 8);   // the mast
        // the boom: out over the heap, and the cable down to the bucket
        float bx = w / 2 - 1.0f, bz = d / 2 - 1.0f;
        var mid = new Vector3((mx + bx) / 2, 3.2f, (mz + bz) / 2);
        float len = new Vector2(bx - mx, bz - mz).Length();
        float yaw = Mathf.RadToDeg(Mathf.Atan2(bx - mx, bz - mz));
        p.Box(0.12f, 0.12f, len, mid.X, mid.Y, mid.Z, ViewStyle.Shop.Crane, new Vector3(-12, yaw, 0));
        p.Cyl(0.015f, 2.0f, bx, 1.9f, bz, k.Dark, seg: 4);
        p.Box(0.7f, 0.35f, 0.5f, bx, 0.55f, bz, ViewStyle.Shop.Crane.Darkened(0.2f));   // the bucket
        // the heap: a low cone of dug regolith in the far corner
        p.Cyl(0.05f, 0.9f, w / 2 - 1.3f, 0.45f, -d / 2 + 1.3f, IndRegolith, topR: 1.1f, seg: 14, rotDeg: new Vector3(180, 0, 0));
    }

    /// <summary>The smelter: the furnace drum on its lined base, the hydrogen loop's tanks, a stack, and slag tipped by it.</summary>
    private static void Smelter(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        float fx = -w / 2 + 1.6f;
        p.Box(2.4f, 0.6f, 2.4f, fx, 0.18f + 0.3f, -0.3f, IndRefractory);   // the sintered regolith lining
        p.Cyl(0.95f, 2.0f, fx, 0.78f + 1.0f, -0.3f, k.Steel, seg: 20);   // the furnace
        p.Cyl(0.97f, 0.14f, fx, 0.78f + 1.4f, -0.3f, p.Accent, seg: 20);
        p.Cyl(0.55f, 0.3f, fx, 2.93f, -0.3f, k.Dark, seg: 16);
        p.Cyl(0.16f, 1.4f, fx + 0.5f, 3.4f, -0.6f, k.Dark, seg: 10);   // the stack
        p.Vent(fx + 0.5f, 4.15f, -0.6f, 0.16f);
        p.LampBox(0.5f, 0.25f, 0.06f, fx, 1.1f, -0.3f + 0.97f, IndHot);   // the tap hole's glow
        // the hydrogen loop: two tanks along the north edge
        foreach (float x in new[] { 0.4f, 1.5f })
            p.Cyl(0.35f, 1.4f, x, 0.18f + 0.35f, -d / 2 + 0.55f, k.Pale, new Vector3(0, 0, 90), seg: 14);
        // the steel out: a rack of bars, and the slag tipped by the south-east corner
        p.Box(1.3f, 0.35f, 0.7f, w / 2 - 1.0f, 0.18f + 0.18f, -0.4f, ViewStyle.Shop.MarsSteel);
        p.Cyl(0.05f, 0.8f, w / 2 - 1.0f, 0.4f, d / 2 - 0.8f, IndSlag, topR: 0.9f, seg: 12, rotDeg: new Vector3(180, 0, 0));
    }

    /// <summary>The workshop: a pressurised module with a lathe, a bench and a crucible inside.</summary>
    private static void WorkshopRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        float y = KitFloorM, north = -d / 2 + KitWallT;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        float lx = -w / 2 + 1.1f;
        p.Box(1.4f, 0.8f, 0.6f, lx, y + 0.4f, north + 0.45f, k.Steel);   // the lathe bed
        p.Cyl(0.18f, 0.3f, lx - 0.45f, y + 0.95f, north + 0.45f, p.Accent, new Vector3(0, 0, 90), seg: 12);   // its chuck
        p.Box(1.6f, 0.9f, 0.7f, w / 2 - 1.1f, y + 0.45f, north + 0.45f, c.Desk);   // the parts bench
        p.Cyl(0.3f, 0.6f, 0, y + 0.3f, north + 0.45f, IndRefractory, seg: 12);   // the scrap crucible
        p.Floor = (new Vector3(0, 0, d / 2 - KitWallT - 0.75f), 0.5f);
        p.Layer = KitParts.Layers.Body;
        p.ModuleHull(w, d, h);
    }

    /// <summary>The metal shop: an open shed frame with a gantry crane, the induction furnace and a mill under it.</summary>
    private static void MetalShop(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.Shop;
        p.Box(w - 0.2f, 0.15f, d - 0.2f, 0, 0.075f, 0, IndBrick);   // the brick floor
        float top = 3.0f;
        foreach (float x in new[] { -w / 2 + 0.2f, w / 2 - 0.2f })
            foreach (float z in new[] { -d / 2 + 0.2f, d / 2 - 0.2f })
                p.Box(0.16f, top, 0.16f, x, top / 2, z, s.MarsSteel);   // the posts
        foreach (float z in new[] { -d / 2 + 0.2f, d / 2 - 0.2f })
            p.Box(w - 0.2f, 0.2f, 0.18f, 0, top, z, s.MarsSteel);   // the beams
        p.Box(0.2f, 0.22f, d - 0.3f, -0.4f, top - 0.2f, 0, s.Crane);   // the gantry
        p.Box(0.4f, 0.3f, 0.4f, -0.4f, top - 0.45f, 0, s.Crane.Darkened(0.2f));
        p.Cyl(0.55f, 1.0f, -w / 2 + 1.0f, 0.15f + 0.5f, -0.2f, k.Steel, seg: 16);   // the induction furnace
        p.Cyl(0.57f, 0.1f, -w / 2 + 1.0f, 0.15f + 0.8f, -0.2f, p.Accent, seg: 16);
        p.LampBox(0.3f, 0.05f, 0.3f, -w / 2 + 1.0f, 1.18f, -0.2f, IndHot);
        p.Box(1.2f, 0.9f, 0.7f, w / 2 - 1.1f, 0.15f + 0.45f, 0, k.Pale);   // the mill
        p.Box(0.3f, 0.5f, 0.3f, w / 2 - 1.1f, 1.3f, 0, k.Dark);
    }

    /// <summary>The water pipeline's pump house: a low insulated hut, its motor on the roof, and the pipe going into the ground.</summary>
    private static void PumpHouse(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Box(w - 0.1f, 0.1f, d - 0.1f, 0, 0.05f, 0, k.Dark);
        p.Box(1.7f, 1.3f, 1.5f, -0.3f, 0.75f, -0.3f, k.Pale);
        p.Box(1.8f, 0.12f, 1.6f, -0.3f, 1.44f, -0.3f, p.Accent);
        p.Cyl(0.28f, 0.5f, -0.6f, 1.72f, -0.3f, k.Steel, seg: 14);
        p.Box(0.5f, 0.9f, 0.05f, -0.3f, 0.6f, 0.47f, k.Cabinet);
        p.Cyl(0.13f, 1.0f, 1.0f, 0.6f, -0.3f, k.Pale, new Vector3(0, 0, 90), seg: 12);
        p.Cyl(0.13f, 0.62f, 1.2f, 0.32f, -0.3f, k.Pale, seg: 12);
        p.Cyl(0.2f, 0.08f, 1.2f, 0.62f, -0.3f, p.Accent, seg: 14);
    }

    /// <summary>HAL's humble hamster wheel: a wheel of rungs between two trestles, a belt to a small electrolyser, a water bottle on a hook.</summary>
    private static void HamsterWheel(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        const float r = 0.95f, cy = 1.15f, cx = -0.35f;
        p.Box(w - 0.2f, 0.08f, d - 0.3f, 0, 0.04f, 0, k.Dark);
        int wheel = p.Parts.Count;
        const int n = 20;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Tau * i / n, x = cx + r * Mathf.Cos(a), y = cy + r * Mathf.Sin(a), deg = Mathf.RadToDeg(a);
            foreach (float z in new[] { -0.36f, 0.36f }) p.Box(0.07f, Mathf.Tau * r / n * 1.04f, 0.06f, x, y, z, p.Accent, new Vector3(0, 0, deg));   // the two rims
            p.Box(0.04f, 0.09f, 0.72f, x, y, 0, k.Pale, new Vector3(0, 0, deg));   // the rungs
            if (i % 5 == 0) p.Box(r, 0.05f, 0.05f, cx + r / 2 * Mathf.Cos(a), cy + r / 2 * Mathf.Sin(a), 0.36f, k.Steel, new Vector3(0, 0, deg));   // four spokes
        }
        p.MakeRotor(wheel, new Vector3(cx, cy, 0), 0.18f);   // a walking pace: turns while the machine runs
        p.Cyl(0.06f, 1.1f, cx, cy, 0, k.Steel, new Vector3(90, 0, 0), seg: 10);
        foreach (float z in new[] { -0.5f, 0.5f }) foreach (float s in new[] { -1f, 1f }) p.Box(0.08f, 1.24f, 0.08f, cx + s * 0.28f, 0.6f, z, k.Steel, new Vector3(0, 0, s * 26));   // the trestles
        p.Box(0.65f, 0.8f, 0.8f, w / 2 - 0.5f, 0.48f, 0, k.Cabinet);
        p.Box(0.5f, 0.08f, 0.6f, w / 2 - 0.5f, 0.92f, 0, p.Accent);
        p.Cyl(0.13f, 0.5f, w / 2 - 0.35f, 1.2f, -0.2f, k.Pale, seg: 12);   // the water bottle
        p.Cyl(0.09f, 0.6f, w / 2 - 0.62f, 1.25f, 0.2f, k.Steel, seg: 12);   // the O2 bottle
    }

    /// <summary>The storage yard: two low steel racks with crates and plate, a brick stack, and drums under a tarpaulin, on levelled ground.</summary>
    private static void StorageYard(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.Shop;
        p.Box(w - 0.1f, 0.06f, d - 0.1f, 0, 0.03f, 0, k.Dark);
        foreach (float z in new[] { -d / 2 + 0.6f, 0.1f })   // the racks
        {
            foreach (float x in new[] { -w / 2 + 0.3f, -0.4f, w / 2 - 1.9f }) foreach (float dz in new[] { -0.4f, 0.4f }) p.Box(0.08f, 1.6f, 0.08f, x, 0.8f, z + dz, s.MarsSteel);
            foreach (float y in new[] { 0.35f, 1.05f }) p.Box(w - 2.1f, 0.06f, 0.9f, -0.8f, y, z, s.MarsSteel);
            for (int i = 0; i < 4; i++)
            {
                p.Box(0.7f, 0.45f, 0.7f, -w / 2 + 0.75f + i * 0.9f, 0.62f, z, i % 2 == 0 ? k.Pale : k.Cabinet);
                if (i != 2) p.Box(0.65f, 0.35f, 0.7f, -w / 2 + 0.75f + i * 0.9f, 1.26f, z, i % 2 == 0 ? k.Steel : p.Accent);
            }
        }
        for (int y = 0; y < 3; y++) p.Box(1.2f - y * 0.1f, 0.28f, 1.3f - y * 0.1f, w / 2 - 0.85f, 0.2f + y * 0.28f, -d / 2 + 0.9f, IndBrick);   // the bricks
        for (int i = 0; i < 3; i++) p.Cyl(0.28f, 0.8f, w / 2 - 1.2f + (i % 2) * 0.62f, 0.46f, 0.35f + i * 0.5f, i == 1 ? k.Steel : k.Pale, seg: 14);   // the drums
        for (int i = 0; i < 3; i++) p.Box(w - 2.3f, 0.07f, 0.22f, -0.8f, 0.12f + i * 0.08f, d / 2 - 0.45f, s.MarsSteel.Lightened(0.08f * i));   // plate, laid flat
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

    /// <summary>The polymer plant: the electrolyser cabinet, two reactor columns and the pellet hopper on a skid.</summary>
    private static void PolymerPlant(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        p.Box(1.0f, 1.3f, d * 0.55f, -w / 2 + 0.7f, 0.18f + 0.65f, 0, k.Cabinet);   // the electrolyser stack
        p.Box(1.02f, 0.1f, d * 0.55f + 0.02f, -w / 2 + 0.7f, 0.18f + 1.1f, 0, p.Accent);
        foreach (float z in new[] { -0.55f, 0.45f })
            p.Cyl(0.24f, 2.2f, 0.35f, 0.18f + 1.1f, z, k.Pale, seg: 14);   // the reactor columns
        p.Cyl(0.25f, 0.2f, 0.35f, 2.5f, -0.55f, k.Dark, seg: 14);
        p.Cyl(0.32f, 0.9f, w / 2 - 0.6f, 0.18f + 0.95f, 0.3f, IndFilm, topR: 0.12f, seg: 14, rotDeg: new Vector3(180, 0, 0));   // the pellet hopper
        p.Cyl(0.04f, 0.5f, w / 2 - 0.6f, 0.43f, 0.3f, k.Dark, seg: 6);
        p.Cyl(0.18f, 0.8f, w / 2 - 0.5f, 0.18f + 0.18f, -0.8f, k.Pale, new Vector3(0, 0, 90), seg: 12);   // the O2 tank
    }

    /// <summary>The slag heap: a low brick wall round three sides, a dark cone of slag inside.</summary>
    private static void SlagHeap(KitParts p, float w, float d, float h)
    {
        const float wallH = 0.6f, t = 0.3f;
        p.Box(w, wallH, t, 0, wallH / 2, -d / 2 + t / 2, IndBrick);
        foreach (float x in new[] { -w / 2 + t / 2, w / 2 - t / 2 })
            p.Box(t, wallH, d - t, x, wallH / 2, t / 2, IndBrick);
        p.Box(w + 0.02f, 0.06f, t + 0.02f, 0, wallH, -d / 2 + t / 2, p.Accent);
        p.Cyl(0.15f, 1.4f, 0, 0.7f, -0.2f, IndSlag, topR: Mathf.Min(w, d) / 2 - 0.4f, seg: 16, rotDeg: new Vector3(180, 0, 0));
    }
}
