using Godot;

namespace MarsColony.View.Models;

/// <summary>The water chain's looks (m1-ice, 12-19): ice drill, ice melter, water recycler box, water tank farm. Clean placeholders on the kit
/// parts, after the old game's water pass (reference/old-view/Models.Water.cs: the drill's reel, mast and ice bin, the melter's hopper and melt
/// tank, the recovery box, the bermed tank row), rebuilt small in the 0.1 style so they bake once per kind like the industry chain.</summary>
public static partial class Models
{
    static readonly Color WaterIce = new(0.84f, 0.91f, 0.97f), WaterBlue = new(0.26f, 0.52f, 0.86f), WaterReel = new(0.88f, 0.52f, 0.14f),
        WaterTubing = new(0.26f, 0.27f, 0.29f), WaterSpoil = new(0.46f, 0.36f, 0.30f), WaterQuilt = new(0.84f, 0.85f, 0.84f), WaterBerm = new(0.55f, 0.37f, 0.26f),
        WaterHeat = new(1.0f, 0.42f, 0.10f), WaterGauge = new(0.35f, 0.70f, 1.0f);

    /// <summary>The ice drill (3 x 3 m): a mast over the wellhead with its auger, the tubing reel, the heated screen, the ice bin in the south-east
    /// corner (pale ice heaped in it) and a fan of dry tailings on the ground.</summary>
    private static void IceDrill(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        float deck = 0.18f, wx = w * 0.17f, wz = -d * 0.12f, top = 3.8f;
        p.Box(0.26f, top - deck, 0.26f, wx + 0.32f, deck + (top - deck) / 2, wz, k.Steel);   // the mast
        p.Box(0.28f, 0.12f, 0.28f, wx + 0.32f, deck + 1.0f, wz, p.Accent);
        p.Box(0.42f, 0.5f, 0.38f, wx, top - 0.75f, wz, k.Dark);   // the drive head
        p.Box(0.44f, 0.08f, 0.40f, wx, top - 0.55f, wz, p.Accent);
        p.Cyl(0.09f, top - 0.9f, wx, deck + (top - 0.9f) / 2, wz, k.Steel, seg: 8);   // the auger stem
        p.Cyl(0.26f, 0.35f, wx, deck + 0.17f, wz, k.Dark, seg: 14);   // the wellhead collar
        p.Box(0.6f, 0.08f, 0.6f, wx + 0.32f, deck + 0.04f, wz, k.Dark);   // the mast's foot plate
        // the tubing reel west of centre, flanges facing the camera
        float rx = -w * 0.25f, ry = deck + 0.82f, rz = d * 0.12f;
        foreach (float z in new[] { -0.36f, 0.36f }) p.Cyl(0.72f, 0.05f, rx, ry, rz + z, WaterReel, new Vector3(90, 0, 0), seg: 24);
        p.Cyl(0.55f, 0.67f, rx, ry, rz, WaterTubing, new Vector3(90, 0, 0), seg: 24);
        p.Box(0.9f, 0.1f, 0.9f, rx, deck + 0.05f, rz, k.Dark);
        // the heated screen: a sloped box from the well to the bin, its heater glowing
        float bx = w / 2 - 0.5f, bz = d / 2 - 0.45f;
        p.Box(0.32f, 0.22f, 1.3f, (wx + bx) / 2, deck + 0.55f, (wz + bz) / 2, k.Pale, new Vector3(-18, 0, 0));
        p.LampBox(0.2f, 0.05f, 0.5f, (wx + bx) / 2, deck + 0.68f, (wz + bz) / 2, WaterHeat, new Vector3(-18, 0, 0));
        // the ice bin: an open box heaped with ice
        p.Box(0.85f, 0.55f, 0.75f, bx, deck + 0.28f, bz, k.Steel);
        p.Box(0.87f, 0.08f, 0.77f, bx, deck + 0.58f, bz, p.Accent);
        p.Cyl(0.05f, 0.25f, bx, deck + 0.68f, bz, WaterIce, topR: 0.38f, seg: 10, rotDeg: new Vector3(180, 0, 0));
        // tailings: a low fan of dry soil off the north-west corner of the skid
        p.Cyl(0.05f, 0.4f, -w / 2 + 0.2f, 0.2f, -d / 2 + 0.2f, WaterSpoil, topR: 0.75f, seg: 12, rotDeg: new Vector3(180, 0, 0));
        p.Lamp(0.07f, wx + 0.32f, top + 0.05f, wz, WaterHeat);   // the mast's beacon
    }

    /// <summary>The ice well (14 x 12 m): a derrick over the hot hole with its hose reel, the insulated tank on its cradle with the filling arm a
    /// rover pulls up to, and fourteen roll-out solar mats in two rows on the ground round them.</summary>
    private static void IceWell(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        // the derrick at the back corner: four legs to a crown over the collar, the hot string and its lamp
        float dx = w / 2 - 1.6f, dz = -d / 2 + 1.6f, top = 5.0f;
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                p.Box(0.12f, top, 0.12f, dx + sx * 0.62f, top / 2, dz + sz * 0.62f, k.Steel, new Vector3(-sz * 6f, 0, sx * 6f));
        foreach (float y in new[] { 1.5f, 3.0f }) { p.Box(1.5f, 0.07f, 0.07f, dx, y, dz - 0.55f, k.Steel); p.Box(1.5f, 0.07f, 0.07f, dx, y, dz + 0.55f, k.Steel); }
        p.Box(0.8f, 0.3f, 0.8f, dx, top, dz, p.Accent);
        p.Cyl(0.08f, top - 0.4f, dx, (top - 0.4f) / 2, dz, k.Dark, seg: 8);
        p.Cyl(0.5f, 0.35f, dx, 0.18f, dz, k.Dark, seg: 18);
        p.Cyl(0.42f, 0.04f, dx, 0.37f, dz, WaterHeat, seg: 18);
        p.Lamp(0.08f, dx, top + 0.2f, dz, WaterHeat);
        p.Vent(dx, 0.5f, dz, 0.12f);   // the warm hole breathes
        // the hose reel and the pump skid beside it, the power cabinet the cables come in at
        foreach (float z in new[] { -0.4f, 0.4f }) p.Cyl(0.8f, 0.05f, dx - 2.1f, 0.95f, dz + z, WaterReel, new Vector3(90, 0, 0), seg: 24);
        p.Cyl(0.6f, 0.75f, dx - 2.1f, 0.95f, dz, WaterTubing, new Vector3(90, 0, 0), seg: 24);
        p.Box(1.2f, 0.7f, 0.9f, dx - 4.0f, 0.4f, dz, k.Steel);
        p.Cyl(0.06f, 1.8f, dx - 4.0f, 0.5f, dz + 1.2f, WaterBlue, new Vector3(90, 0, 0), seg: 8);
        p.Box(0.8f, 1.3f, 0.6f, -w / 2 + 0.6f, 0.65f, dz, k.Pale);
        p.Box(0.82f, 0.12f, 0.62f, -w / 2 + 0.6f, 1.1f, dz, p.Accent);
        // the 5 t tank along the front, quilted, its blue bands and the filling arm
        float tz = d / 2 - 1.4f;
        p.Cyl(1.05f, 5.2f, -0.6f, 1.3f, tz, WaterQuilt, new Vector3(0, 0, 90), seg: 28);
        foreach (float x in new[] { -2.2f, 1.0f }) p.Cyl(1.07f, 0.22f, x, 1.3f, tz, WaterBlue, new Vector3(0, 0, 90), seg: 28);
        foreach (float s in new[] { -1f, 1f }) p.Box(0.3f, 0.5f, 1.8f, -0.6f + s * 1.8f, 0.25f, tz, k.Dark);
        p.Box(0.09f, 2.6f, 0.09f, w / 2 - 1.1f, 1.3f, tz, k.Steel);
        p.Box(0.09f, 0.09f, 1.5f, w / 2 - 1.1f, 2.55f, tz + 0.5f, p.Accent);
        p.Cyl(0.05f, 0.9f, w / 2 - 1.1f, 2.1f, tz + 1.2f, WaterTubing, seg: 8);
    }

    /// <summary>The ice melter (3 x 2 m): a hopper over a round insulated melt tank with its steam vent, the filter columns and the clean outlet.</summary>
    private static void IceMelter(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        float deck = 0.18f, tx = -w / 2 + 0.95f;
        p.Cyl(0.7f, 1.1f, tx, deck + 0.55f, 0, WaterQuilt, seg: 20);   // the insulated melt tank
        p.Cyl(0.72f, 0.12f, tx, deck + 0.75f, 0, p.Accent, seg: 20);
        p.Cyl(0.5f, 0.45f, tx, deck + 1.33f, 0, k.Steel, topR: 0.2f, seg: 16, rotDeg: new Vector3(180, 0, 0));   // the hopper, mouth up
        p.Cyl(0.46f, 0.04f, tx, deck + 1.56f, 0, WaterIce, seg: 16);   // ice in its mouth
        p.Cyl(0.06f, 0.7f, tx + 0.45f, deck + 1.55f, -0.35f, k.Dark, seg: 8);   // the steam vent
        p.Vent(tx + 0.45f, deck + 1.95f, -0.35f, 0.08f);
        p.LampBox(0.3f, 0.05f, 0.04f, tx, deck + 0.4f, 0.71f, WaterHeat);   // the heater's window
        // the filter train: two columns and the clean outlet pipe
        foreach (float x in new[] { 0.35f, 0.8f })
        {
            p.Cyl(0.16f, 1.0f, x, deck + 0.5f, -0.25f, k.Pale, seg: 12);
            p.Cyl(0.17f, 0.08f, x, deck + 1.0f, -0.25f, WaterBlue, seg: 12);
        }
        p.Box(0.9f, 0.08f, 0.08f, 0.55f, deck + 0.25f, 0.35f, WaterBlue);
        p.Box(0.4f, 0.5f, 0.35f, w / 2 - 0.3f, deck + 0.25f, 0.45f, k.Dark);   // the pump and controls
        p.LampBox(0.12f, 0.08f, 0.02f, w / 2 - 0.3f, deck + 0.35f, 0.63f, WaterGauge);
    }

    /// <summary>The water recycler (2 x 2 m): an insulated box on its skid, the distiller drum showing on top, a brine bag and a lit gauge.</summary>
    private static void WaterRecyclerBox(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        float deck = 0.18f, bh = 1.5f;
        p.Box(w - 0.3f, bh, d - 0.3f, 0, deck + bh / 2, 0, WaterQuilt);   // the quilted box
        p.Box(w - 0.26f, 0.14f, d - 0.26f, 0, deck + bh - 0.1f, 0, p.Accent);
        p.Cyl(0.35f, 0.3f, -0.2f, deck + bh + 0.15f, -0.1f, k.Steel, new Vector3(0, 0, 90), seg: 16);   // the distiller drum
        p.Cyl(0.12f, 0.4f, 0.45f, deck + bh + 0.2f, 0.3f, WaterBlue, seg: 10);   // the clean water stub
        p.Box(0.4f, 0.25f, 0.3f, w / 2 - 0.1f, deck + 0.13f, d / 2 - 0.15f, new Color(0.93f, 0.92f, 0.86f));   // the brine bag
        p.LampBox(0.22f, 0.12f, 0.02f, -0.3f, deck + 0.9f, d / 2 - 0.14f, WaterGauge);
    }

    /// <summary>The water tank farm (3 x 2 m): two upright tanks, clean and dirty, half sunk in a regolith berm, with the pump box and a level gauge.</summary>
    private static void WaterTankFarm(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Box(w, 0.7f, d, 0, 0.35f, 0, WaterBerm);   // the berm
        p.Box(w - 0.3f, 0.1f, d - 0.3f, 0, 0.72f, 0, WaterBerm.Darkened(0.12f));
        p.Cyl(0.62f, 1.1f, -0.65f, 0.95f, 0, k.White, seg: 20);   // the clean tank (1 m3)
        p.Cyl(0.64f, 0.12f, -0.65f, 1.3f, 0, WaterBlue, seg: 20);
        p.Cyl(0.42f, 0.8f, 0.75f, 0.8f, -0.1f, k.Pale, seg: 18);   // the dirty tank (0.25 m3)
        p.Cyl(0.44f, 0.1f, 0.75f, 1.05f, -0.1f, ViewStyle.Kit.DirtyWater, seg: 18);
        p.Box(0.45f, 0.4f, 0.35f, w / 2 - 0.35f, 0.9f, d / 2 - 0.3f, k.Dark);   // the pump box
        p.Box(0.47f, 0.06f, 0.37f, w / 2 - 0.35f, 1.12f, d / 2 - 0.3f, p.Accent);
        p.LampBox(0.05f, 0.5f, 0.02f, -0.65f, 1.0f, 0.63f, WaterGauge);   // the clean tank's level gauge
    }

    /// <summary>The dig site (6 x 6 m, out in the field): a small two-drum digging robot (RASSOR 2.0) at the edge of its shallow pit, its roll-out
    /// solar mat and battery box, a radio mast, and the two spoil bins heaped with dug soil, where the hauler loads.</summary>
    private static void DigSite(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        // the pit it skims: a dark scraped patch in the north-east quarter
        p.Box(w * 0.42f, 0.03f, d * 0.4f, w * 0.22f, 0.015f, -d * 0.22f, WaterSpoil);
        // the robot: a low body between two bucket drums on arms
        float rx = w * 0.12f, rz = -d * 0.08f;
        p.Box(0.9f, 0.32f, 0.55f, rx, 0.42f, rz, k.Pale);
        p.Box(0.92f, 0.06f, 0.57f, rx, 0.6f, rz, p.Accent);
        foreach (float sx in new[] { -0.75f, 0.75f })
        {
            p.Cyl(0.26f, 0.7f, rx + sx, 0.3f, rz, k.Dark, new Vector3(90, 0, 0), seg: 14);   // a bucket drum
            p.Box(0.5f, 0.08f, 0.08f, rx + sx * 0.55f, 0.42f, rz - 0.3f, k.Steel);           // its arm
        }
        p.Box(0.12f, 0.2f, 0.12f, rx, 0.68f, rz, k.Dark);   // the camera head
        // the solar mat on low legs, south side, and the battery box beside it
        p.Box(w * 0.62f, 0.04f, d * 0.28f, -w * 0.12f, 0.35f, d * 0.3f, new Color(0.10f, 0.16f, 0.32f), new Vector3(-12, 0, 0));
        p.Box(w * 0.64f, 0.06f, 0.06f, -w * 0.12f, 0.3f, d * 0.3f + d * 0.14f, k.Steel);
        p.Box(0.7f, 0.5f, 0.5f, w * 0.38f, 0.25f, d * 0.32f, k.Steel);
        p.Box(0.72f, 0.06f, 0.52f, w * 0.38f, 0.5f, d * 0.32f, p.Accent);
        // the radio mast and its beacon
        p.Cyl(0.04f, 2.4f, -w * 0.42f, 1.2f, d * 0.08f, k.Steel, seg: 8);
        p.Cyl(0.22f, 0.05f, -w * 0.42f, 2.3f, d * 0.08f, k.Pale, new Vector3(60, 0, 0), seg: 14);
        p.Lamp(0.07f, -w * 0.42f, 2.45f, d * 0.08f, WaterHeat);
        // two spoil bins on the west, heaped with dug soil (pale with frost where the ice shows)
        foreach (float bz in new[] { -d * 0.3f, -d * 0.05f })
        {
            float bx = -w * 0.3f;
            p.Box(1.5f, 0.6f, 1.1f, bx, 0.3f, bz, k.Steel);
            p.Box(1.52f, 0.06f, 1.12f, bx, 0.62f, bz, p.Accent);
            p.Cyl(0.08f, 0.45f, bx, 0.84f, bz, WaterSpoil, topR: 0.62f, seg: 12, rotDeg: new Vector3(180, 0, 0));
            p.Cyl(0.04f, 0.12f, bx + 0.25f, 0.95f, bz + 0.1f, WaterIce, topR: 0.22f, seg: 8, rotDeg: new Vector3(180, 0, 0));
        }
    }

    /// <summary>The soil oven (4 x 3 m): a hopper the hauler tips into, a heated kiln drum, the ice screen into a small ice bin, and the conveyor
    /// that drops the dry rock on the tailings heap at the east end.</summary>
    private static void SoilOven(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        float deck = 0.18f;
        // the hopper, mouth up, at the west end, dirt in its mouth
        float hx = -w / 2 + 0.75f;
        p.Cyl(0.65f, 0.9f, hx, deck + 1.1f, 0, k.Steel, topR: 0.2f, seg: 16, rotDeg: new Vector3(180, 0, 0));
        p.Cyl(0.6f, 0.05f, hx, deck + 1.53f, 0, WaterSpoil, seg: 16);
        foreach (float sz in new[] { -0.45f, 0.45f }) p.Box(0.1f, 0.7f, 0.1f, hx, deck + 0.35f, sz, k.Dark);
        // the kiln drum along the skid, its heater band glowing
        p.Cyl(0.45f, 1.9f, 0.1f, deck + 0.75f, 0, WaterQuilt, new Vector3(0, 0, 90), seg: 18);
        p.Cyl(0.47f, 0.18f, 0.1f, deck + 0.75f, 0, p.Accent, new Vector3(0, 0, 90), seg: 18);
        p.LampBox(0.5f, 0.05f, 0.12f, 0.1f, deck + 1.22f, 0, WaterHeat);
        p.Vent(0.5f, deck + 1.25f, 0, 0.09f);
        foreach (float sx in new[] { -0.6f, 0.8f }) p.Box(0.12f, 0.5f, 0.7f, sx, deck + 0.25f, 0, k.Dark);
        // the ice bin on the north side, pale ice heaped
        p.Box(0.8f, 0.5f, 0.6f, 0.4f, deck + 0.25f, -d / 2 + 0.4f, k.Steel);
        p.Cyl(0.05f, 0.22f, 0.4f, deck + 0.6f, -d / 2 + 0.4f, WaterIce, topR: 0.34f, seg: 10, rotDeg: new Vector3(180, 0, 0));
        // the tailings conveyor off the drum's end, and the heap in the skid's south-east corner
        p.Box(0.8f, 0.08f, 0.3f, w / 2 - 0.75f, deck + 0.75f, d * 0.2f, k.Dark, new Vector3(0, 0, -20));
        p.Cyl(0.1f, 0.7f, w / 2 - 0.65f, 0.35f, d / 2 - 0.65f, WaterSpoil, topR: 0.62f, seg: 14, rotDeg: new Vector3(180, 0, 0));
    }

    // ---- the water works (moving day, 12-22): the old game's own model, copied across with the air pass's parts list ---------------------------

    static readonly Color WaterBag = new(0.93f, 0.92f, 0.86f);

    private static void WaterDome(AirParts p, Vector3 size, Vector3 at, Color c) => p.Parts.Add((AirBall, new Transform3D(Basis.FromScale(size), at), c));

    // the works' plan (8 x 5 m): the hall north-west, two distillers on its roof, a row of multifiltration beds along the south, the dryer house east, the
    // clean tank south-east, the radiator north-east
    private static (Vector3 At, Vector3 Size) WaterHall(float w, float d) => (new Vector3(-w / 2 + 0.3f + w * 0.24f, 0.25f, -d / 2 + 0.3f + d * 0.27f), new Vector3(w * 0.48f, 2.2f, d * 0.54f));
    private static Vector3 WaterWorksTank(float w, float d) => new(w / 2 - 1.0f, 0.25f, d / 2 - 1.0f);
    private static Vector3 WaterWorksDryer(float w, float d) => new(w / 2 - 2.6f, 0.25f, -d / 2 + 1.0f);

    private static void WaterWorksLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.15f);
        var (hall, hs) = WaterHall(w, d);
        p.Box(hs, hall + new Vector3(0, hs.Y / 2, 0), WaterQuilt);
        for (int i = 1; i < 6; i++) p.Box(new Vector3(0.03f, hs.Y - 0.1f, hs.Z + 0.02f), hall + new Vector3(-hs.X / 2 + hs.X * i / 6, hs.Y / 2, 0), s.Seam);
        p.Box(new Vector3(hs.X + 0.04f, 0.14f, hs.Z + 0.04f), hall + new Vector3(0, hs.Y - 0.07f, 0), accent);
        p.Box(new Vector3(hs.X + 0.1f, 0.1f, hs.Z + 0.1f), hall + new Vector3(0, hs.Y + 0.05f, 0), s.Shell);
        p.Box(new Vector3(1.1f, 1.6f, 0.06f), hall + new Vector3(-hs.X / 4, 0.8f, hs.Z / 2 + 0.02f), s.Machine);   // the roll-up door
        foreach (float f in new[] { -0.22f, 0.22f })   // the distillers on the roof
        {
            var drum = hall + new Vector3(f * hs.X, hs.Y + 0.55f, -0.1f);
            p.Cyl(0.42f, 1.3f, drum, s.Shell, 20, Vector3.Right);
            foreach (float x in new[] { -0.45f, 0.45f }) p.Box(new Vector3(0.1f, 0.35f, 0.6f), drum + new Vector3(x, -0.35f, 0), s.Dark);
            p.Box(new Vector3(0.35f, 0.35f, 0.35f), drum + new Vector3(0.85f, -0.1f, 0), s.Machine);
        }
        // the multifiltration beds: four columns along the south edge
        float bz = d / 2 - 0.65f;
        for (int i = 0; i < 4; i++)
        {
            var c = new Vector3(-w / 2 + 0.8f + i * 0.85f, deck, bz);
            p.Cyl(0.26f, 1.6f, c + new Vector3(0, 0.8f, 0), s.Shell, 16);
            p.Dome(0.26f, c + new Vector3(0, 1.6f, 0), s.Shell);
            p.Cyl(0.27f, 0.12f, c + new Vector3(0, 1.1f, 0), accent, 16);
        }
        p.Cyl(0.05f, 3 * 0.85f + 0.3f, new Vector3(-w / 2 + 0.8f + 1.5f * 0.85f, deck + 1.75f, bz - 0.3f), s.Steel, 8, Vector3.Right);
        // the dryer house and its bag domes
        var dry = WaterWorksDryer(w, d);
        p.Box(new Vector3(1.6f, 1.5f, 1.4f), dry + new Vector3(0, 0.75f, 0), s.Shell);
        p.Box(new Vector3(1.62f, 0.1f, 1.42f), dry + new Vector3(0, 1.3f, 0), accent);
        foreach (float x in new[] { -0.4f, 0.4f }) WaterDome(p, new Vector3(0.3f, 0.2f, 0.4f), dry + new Vector3(x, 1.5f, 0), WaterBag);
        // the clean tank
        var tank = WaterWorksTank(w, d);
        p.Cyl(0.85f, 2.4f, tank + new Vector3(0, 1.2f, 0), s.Shell, 24);
        p.Dome(0.85f, tank + new Vector3(0, 2.4f, 0), s.Shell);
        p.Cyl(0.86f, 0.2f, tank + new Vector3(0, 1.7f, 0), WaterBlue, 24);
        p.Box(new Vector3(0.3f, 2.4f, 0.04f), tank + new Vector3(0, 1.2f, -0.88f), s.Dark);   // the ladder up its north side
        // the radiator panels north-east, tilted to the sky
        for (int i = 0; i < 2; i++)
        {
            var at = new Vector3(w / 2 - 0.8f, deck, -d / 2 + 0.75f + i * 1.25f);
            p.Box(new Vector3(1.3f, 0.05f, 1.0f), at + new Vector3(0, 1.3f, 0), s.Radiator, new Vector3(30, 0, 0));
            p.Cyl(0.04f, 1.1f, at + new Vector3(0, 0.55f, 0.2f), s.Dark, 6);
        }
        // the pipe run from the hall to the dryer and the tank
        float px0 = hall.X + hs.X / 2, py = deck + 1.9f;
        p.Cyl(0.07f, tank.X - px0, new Vector3((px0 + tank.X) / 2, py, 0.1f), s.Steel, 8, Vector3.Right);
        foreach (float x in new[] { px0 + 0.5f, (px0 + tank.X) / 2, tank.X - 1.0f }) p.Box(new Vector3(0.08f, py - deck, 0.08f), new Vector3(x, deck + (py - deck) / 2, 0.1f), s.Dark);
        p.Box(new Vector3(0.6f, 0.8f, 0.45f), new Vector3(-w / 2 + 0.5f, deck + 0.4f, -d / 2 + 0.4f), s.Machine);   // the control box
    }
}
