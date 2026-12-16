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
