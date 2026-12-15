namespace MarsColony.Game.View;

/// The water chain (asset pass 10, Ivo 2026-12-07: one proper model per building, tier by tier).
public static partial class Models
{
    public enum WaterForm { Drill, Melter, Recovery, Works, TankFarm, Cistern }

    // ---- colours [proposal; tune freely] ----------------------------------------------------------------------------------------------------------

    private static readonly Color WaterTubing = new(0.26f, 0.27f, 0.29f), WaterReel = new(0.88f, 0.52f, 0.14f), WaterMarsSteel = new(0.36f, 0.31f, 0.28f),
        WaterRegolith = new(0.55f, 0.37f, 0.26f), WaterBrick = new(0.52f, 0.33f, 0.23f), WaterSpoil = new(0.46f, 0.36f, 0.30f), WaterIce = new(0.82f, 0.90f, 0.96f),
        WaterBlue = new(0.26f, 0.52f, 0.86f), WaterDirty = new(0.42f, 0.34f, 0.24f), WaterQuilt = new(0.84f, 0.85f, 0.84f), WaterRack = new(0.80f, 0.81f, 0.80f),
        WaterBag = new(0.93f, 0.92f, 0.86f), WaterHeat = new(1.0f, 0.42f, 0.10f), WaterHeatOff = new(0.30f, 0.20f, 0.16f), WaterGauge = new(0.35f, 0.70f, 1.0f),
        WaterGaugeOff = new(0.12f, 0.15f, 0.20f), WaterCyan = new(0.45f, 0.95f, 1.0f), WaterSalt = new(0.98f, 0.95f, 0.84f), WaterHot = new(0.86f, 0.24f, 0.14f),
        WaterCold = new(0.22f, 0.42f, 0.80f);

    public static WaterForm? WaterFormOf(string kind, float w = 0, float d = 0) => KindLook.Model(kind) switch
    {
        "drill_mast" => WaterForm.Drill,
        "melter" => WaterForm.Melter,
        "recovery_column" => w * d >= 20f ? WaterForm.Works : WaterForm.Recovery,
        "tank_row" => WaterForm.TankFarm,
        "cistern" => WaterForm.Cistern,
        _ => null,
    };

    public static bool IsWater(string kind) => WaterFormOf(kind) != null;

    public static bool WaterHasLamp(string kind) => WaterFormOf(kind) is { } f && f != WaterForm.Cistern;

    private static bool WaterTiered(string kind) => KindLook.Model(kind) is "drill_mast" or "melter";

    /// One water look at one footprint and tier: its body and its lamp-and-glow in each state (baked when first shown).
    public sealed class WaterSet
    {
        private ArrayMesh? _body;
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[120];
        public WaterForm Form { get; internal set; }
        internal float W, D;
        internal int Tier;
        internal Color Accent;

        public ArrayMesh Body => _body ??= BakeWater(this);

        public ArrayMesh Lamp(int state) => _lamps[state = Math.Clamp(state, 0, 119)] ??= BakeWaterLamp(this, state % 3, state / 3 % 2 == 1, state / 6 % 5, state / 30 % 2 == 1, state >= 60);
    }

    private static readonly Dictionary<(WaterForm, float, float, int), WaterSet> WaterSets = new();

    public static WaterSet Water(string kind, float w, float d, int tier)
    {
        var form = WaterFormOf(kind, w, d) ?? WaterForm.Recovery;
        tier = WaterTiered(kind) ? Math.Clamp(tier, 1, 3) : 1;
        if (!WaterSets.TryGetValue((form, w, d, tier), out var set))
            WaterSets[(form, w, d, tier)] = set = new WaterSet { Form = form, W = w, D = d, Tier = tier, Accent = ViewStyle.KindColour(kind) };
        return set;
    }

    private static Model WaterModel(string kind, float w, float d, int tier)
    {
        var m = new Model();
        m.AddKitMesh(Water(kind, w, d, tier).Body, ViewStyle.KindColour(kind), body: true);
        return m;
    }

    private static void Ellipsoid(AirParts p, Vector3 size, Vector3 at, Color c) =>
        p.Parts.Add((AirBall, new Transform3D(Basis.FromScale(size), at), c));

    private static ArrayMesh BakeWater(WaterSet set)
    {
        var p = new AirParts();
        switch (set.Form)
        {
            case WaterForm.Drill: DrillLook(p, set.W, set.D, set.Tier, set.Accent); break;
            case WaterForm.Melter: MelterLook(p, set.W, set.D, set.Tier, set.Accent); break;
            case WaterForm.Recovery: RecoveryLook(p, set.W, set.D, set.Accent); break;
            case WaterForm.Works: WorksLook(p, set.W, set.D, set.Accent); break;
            case WaterForm.TankFarm: TankFarmLook(p, set.W, set.D, set.Accent); break;
            default: CisternLook(p, set.W, set.D, set.Accent); break;
        }
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    // ---- the ice drill ------------------------------------------------------------------------------------------------------------------------------

    // the drill's plan (3 x 3 m): the reel west of centre (its flanges face the camera), the mast and wellhead north-east, the cuttings cyclone in the
    // north-east corner, the heated auger down to the ice bin in the south-east, the control box in the north-west
    private const float DrillDeck = 0.2f;
    private static Vector3 DrillWell(float w, float d) => new(w * 0.17f, DrillDeck, -d * 0.1f);
    private static Vector3 DrillReel(float w, float d) => new(-w * 0.25f, DrillDeck + 0.82f, d * 0.12f);
    private static float DrillTop(int tier) => tier >= 2 ? 4.3f : 3.8f;
    private static Vector3 DrillBin(float w, float d) => new(w / 2 - 0.5f, DrillDeck, d / 2 - 0.45f);
    private static Vector3 DrillCyclone(float w, float d) => new(w / 2 - 0.42f, DrillDeck, -d / 2 + 0.45f);
    private static Vector3 DrillBox(float w, float d) => new(-w / 2 + 0.5f, DrillDeck, -d / 2 + 0.45f);

    private static void DrillLook(AirParts p, float w, float d, int tier, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        var well = DrillWell(w, d);
        float top = DrillTop(tier);
        // the reel: two flanges facing south, the tubing wound on the core, an A-frame stand each side
        var reel = DrillReel(w, d);
        foreach (float z in new[] { -0.36f, 0.36f })
        {
            p.Cyl(0.72f, 0.05f, reel + new Vector3(0, 0, z), WaterReel, 24, Vector3.Back);
            p.Strut(reel + new Vector3(0, 0, z * 1.15f), new Vector3(reel.X - 0.55f, deck, reel.Z + z * 1.15f), 0.05f, s.Dark);
            p.Strut(reel + new Vector3(0, 0, z * 1.15f), new Vector3(reel.X + 0.55f, deck, reel.Z + z * 1.15f), 0.05f, s.Dark);
        }
        p.Cyl(0.55f, 0.67f, reel, WaterTubing, 24, Vector3.Back);   // the wound tubing
        p.Cyl(0.08f, 0.9f, reel, s.Steel, 8, Vector3.Back);          // the axle
        p.Box(new Vector3(0.3f, 0.32f, 0.3f), reel + new Vector3(0.05f, -0.6f, 0.52f), s.Machine);   // the reel's drive
        // the mast (T1 a box column, T2/T3 a Mars-steel lattice derrick) with the injector head near its top
        if (tier == 1)
        {
            p.Box(new Vector3(0.26f, top - deck, 0.26f), new Vector3(well.X + 0.32f, deck + (top - deck) / 2, well.Z), s.Shell);
            p.Box(new Vector3(0.27f, 0.12f, 0.27f), new Vector3(well.X + 0.32f, deck + 1.0f, well.Z), accent);
            foreach (float z in new[] { -0.7f, 0.7f })
                p.Strut(new Vector3(well.X + 0.32f, deck + (top - deck) * 0.62f, well.Z), new Vector3(well.X + 0.6f, deck, well.Z + z), 0.035f, s.Dark);
        }
        else
        {
            float half = 0.32f, topHalf = 0.14f;
            var legs = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            foreach (var l in legs)
                p.Strut(new Vector3(well.X + l.X * half, deck, well.Z + l.Y * half), new Vector3(well.X + l.X * topHalf, top, well.Z + l.Y * topHalf), 0.04f, WaterMarsSteel);
            for (int i = 1; i <= 5; i++)
            {
                float f = i / 6f, y = deck + (top - deck) * f, hw = half + (topHalf - half) * f;
                p.Box(new Vector3(2 * hw, 0.04f, 0.04f), new Vector3(well.X, y, well.Z - hw), WaterMarsSteel);
                p.Box(new Vector3(2 * hw, 0.04f, 0.04f), new Vector3(well.X, y, well.Z + hw), WaterMarsSteel);
                p.Box(new Vector3(0.04f, 0.04f, 2 * hw), new Vector3(well.X - hw, y, well.Z), WaterMarsSteel);
                p.Box(new Vector3(0.04f, 0.04f, 2 * hw), new Vector3(well.X + hw, y, well.Z), WaterMarsSteel);
            }
            p.Box(new Vector3(0.36f, 0.06f, 0.36f), new Vector3(well.X, top, well.Z), accent);   // the crown block's plate
        }
        float inj = top - 0.75f;
        p.Box(new Vector3(0.42f, 0.5f, 0.38f), new Vector3(well.X, inj, well.Z), s.Machine);   // the injector head
        p.Box(new Vector3(0.44f, 0.08f, 0.4f), new Vector3(well.X, inj + 0.2f, well.Z), accent);
        // the gooseneck: an arc over the injector, opening west toward the reel
        var arc = new Vector3(well.X - 0.32f, inj + 0.25f, well.Z);
        Vector3 prev = arc + new Vector3(0.32f, 0, 0);
        for (int i = 1; i <= 6; i++)
        {
            float a = Mathf.Pi * i / 6;
            var next = arc + new Vector3(Mathf.Cos(a) * 0.32f, Mathf.Sin(a) * 0.4f, 0);
            p.Strut(prev, next, 0.03f, s.Steel);
            prev = next;
        }
        p.Strut(prev, reel + new Vector3(0.1f, 0.55f, 0), 0.03f, WaterTubing);   // the tubing off the reel's top up to the gooseneck
        p.Cyl(0.03f, inj - 0.25f - deck - 0.55f, new Vector3(well.X, (inj - 0.25f + deck + 0.55f) / 2, well.Z), WaterTubing, 6);   // the tubing down into the well
        // the wellhead stack (the pressure seal) on the deck
        p.Cyl(0.2f, 0.25f, well + new Vector3(0, 0.12f, 0), s.Dark, 14);
        p.Cyl(0.16f, 0.3f, well + new Vector3(0, 0.4f, 0), WaterReel, 14);
        p.Cyl(0.12f, 0.12f, well + new Vector3(0, 0.6f, 0), s.Steel, 12);
        // the cuttings: a line from the wellhead to the cyclone, the heated auger down to the ice bin
        var cyc = DrillCyclone(w, d);
        p.Cyl(0.26f, 0.55f, cyc + new Vector3(0, 1.15f, 0), s.Shell, 14);
        p.Cyl(0.08f, 0.45f, cyc + new Vector3(0, 0.65f, 0), s.Shell, 14, top: 3.25f);   // the cone, point down (a frustum widening up)
        foreach (float x in new[] { -0.2f, 0.2f }) p.Box(new Vector3(0.05f, 0.5f, 0.05f), cyc + new Vector3(x, 0.25f, 0.18f), s.Dark);
        p.Strut(well + new Vector3(0.12f, 0.5f, 0), cyc + new Vector3(-0.2f, 1.3f, 0), 0.05f, s.Steel);
        var bin = DrillBin(w, d);
        p.Strut(cyc + new Vector3(0, 0.45f, 0.1f), bin + new Vector3(0, 0.95f, -0.3f), 0.11f, s.Gold);   // the heated auger in its foil
        p.Box(new Vector3(0.24f, 0.2f, 0.24f), cyc + new Vector3(0, 0.45f, 0.2f), s.Machine);   // its motor
        IceBin(p, bin, accent);
        if (tier >= 3) IceBin(p, bin + new Vector3(-0.75f, 0, 0), accent);
        // the control box with its cable to the outpost grid
        var box = DrillBox(w, d);
        p.Box(new Vector3(0.6f, 0.75f, 0.45f), box + new Vector3(0, 0.375f, 0), s.Machine);
        p.Box(new Vector3(0.62f, 0.08f, 0.47f), box + new Vector3(0, 0.7f, 0), accent);
        // dry spoil beside the bin
        Ellipsoid(p, new Vector3(0.45f, 0.16f, 0.3f), new Vector3(-w / 2 + 0.6f, deck, d / 2 - 0.4f), WaterSpoil);
        if (tier == 2)   // the windbreak round the wellhead: three foil panels on posts
            foreach (var (x, z, rot) in new[] { (well.X, well.Z - 0.62f, 0f), (well.X - 0.62f, well.Z, 90f), (well.X + 0.62f, well.Z, 90f) })
                p.Box(new Vector3(1.0f, 0.8f, 0.04f), new Vector3(x, deck + 0.45f, z), s.Foil, new Vector3(0, rot, 0));
        if (tier >= 3)   // the drill house: an insulated hut over the wellhead and the mast's foot, its door to the south
        {
            var hc = new Vector3(well.X, deck, well.Z);
            p.Box(new Vector3(1.1f, 1.5f, 1.0f), hc + new Vector3(0, 0.75f, 0), WaterQuilt);
            for (int i = 1; i < 4; i++) p.Box(new Vector3(0.025f, 1.4f, 1.02f), hc + new Vector3(-0.55f + 1.1f * i / 4, 0.75f, 0), s.Seam);
            p.Box(new Vector3(1.16f, 0.08f, 1.06f), hc + new Vector3(0, 1.54f, 0), s.Shell);
            p.Box(new Vector3(1.12f, 0.12f, 1.02f), hc + new Vector3(0, 0.3f, 0), accent);
            p.Box(new Vector3(0.45f, 1.0f, 0.04f), hc + new Vector3(0.2f, 0.6f, 0.51f), s.Machine);
        }
    }

    private static void IceBin(AirParts p, Vector3 foot, Color accent)
    {
        var s = ViewStyle.AirLook;
        p.Box(new Vector3(0.62f, 0.7f, 0.6f), foot + new Vector3(0, 0.35f, 0), s.Shell);
        p.Box(new Vector3(0.64f, 0.1f, 0.62f), foot + new Vector3(0, 0.5f, 0), accent);
        p.Box(new Vector3(0.66f, 0.05f, 0.64f), foot + new Vector3(0, 0.73f, 0), s.Dark);
        Ellipsoid(p, new Vector3(0.2f, 0.08f, 0.18f), foot + new Vector3(0.05f, 0.76f, 0.05f), WaterIce);
    }

    // ---- the ice melter -----------------------------------------------------------------------------------------------------------------------------

    private static Vector3 MeltTank(float w, float d) => new(w / 2 - 1.15f, 0.2f, -d * 0.1f);
    private const float MeltR = 0.5f, MeltH = 1.15f;

    private static void MelterLook(AirParts p, float w, float d, int tier, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        // the hopper: a square funnel on four legs, wide end up, a grate over it
        var hop = new Vector3(-w / 2 + 0.6f, deck, 0);
        foreach (float x in new[] { -0.3f, 0.3f })
            foreach (float z in new[] { -0.3f, 0.3f })
                p.Box(new Vector3(0.06f, 0.6f, 0.06f), hop + new Vector3(x, 0.3f, z), s.Dark);
        p.Cyl(0.28f, 0.55f, hop + new Vector3(0, 0.88f, 0), accent, 4, null, 2.4f);   // the funnel, wide end up
        var funnel = p.Parts[^1];
        p.Parts[^1] = (funnel.Item1, new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 4) * funnel.Item2.Basis, funnel.Item2.Origin), funnel.Item3);   // turned square to the grate
        for (int i = -2; i <= 2; i++) p.Box(new Vector3(0.03f, 0.03f, 0.9f), hop + new Vector3(i * 0.17f, 1.17f, 0), s.Dark);   // the grate
        Ellipsoid(p, new Vector3(0.28f, 0.06f, 0.28f), hop + new Vector3(0, 1.12f, 0), WaterIce);
        if (tier >= 3)   // the dust cover: a sloped roof on posts over the hopper, open to the south where the digger comes
        {
            foreach (float x in new[] { -0.5f, 0.5f }) p.Box(new Vector3(0.05f, 1.6f, 0.05f), hop + new Vector3(x, 0.8f, -0.55f), s.Dark);
            p.Box(new Vector3(1.15f, 0.05f, 1.1f), hop + new Vector3(0, 1.62f, -0.05f), s.Shell, new Vector3(-14, 0, 0));
        }
        // the melt tank
        var tank = MeltTank(w, d);
        var jacket = tier >= 2 ? WaterBrick : s.Gold;
        p.Cyl(MeltR, MeltH, tank + new Vector3(0, MeltH / 2, 0), jacket, 20);
        if (tier >= 2)
            for (int i = 1; i < 5; i++) p.Cyl(MeltR + 0.01f, 0.025f, tank + new Vector3(0, MeltH * i / 5, 0), WaterBrick.Darkened(0.2f), 20);   // the brick courses
        else
            foreach (float f in new[] { 0.33f, 0.66f }) p.Cyl(MeltR + 0.01f, 0.03f, tank + new Vector3(0, MeltH * f, 0), s.GoldDark, 20);   // the foil seams
        p.Dome(MeltR, tank + new Vector3(0, MeltH, 0), s.Shell);
        p.Cyl(MeltR + 0.02f, 0.1f, tank + new Vector3(0, MeltH - 0.05f, 0), accent, 20);
        // the feed auger from the hopper's foot up to the tank's lid, its motor at the top
        p.Strut(hop + new Vector3(0.2f, 0.35f, 0), tank + new Vector3(-0.2f, MeltH + 0.35f, 0), 0.09f, s.Steel);
        p.Box(new Vector3(0.22f, 0.2f, 0.22f), tank + new Vector3(-0.25f, MeltH + 0.48f, 0), s.Machine);
        // the settling tank lying along the south edge, the dirty-water band on it
        var settle = new Vector3(w / 2 - 0.75f, deck + 0.3f, d / 2 - 0.38f);
        p.Cyl(0.24f, 1.0f, settle, s.Shell, 16, Vector3.Right);
        p.Cyl(0.25f, 0.12f, settle + new Vector3(0.2f, 0, 0), WaterDirty, 16, Vector3.Right);
        foreach (float x in new[] { -0.35f, 0.35f }) p.Box(new Vector3(0.08f, 0.15f, 0.36f), settle + new Vector3(x, -0.22f, 0), s.Dark);
        p.Strut(tank + new Vector3(0.3f, 0.2f, MeltR * 0.8f), settle + new Vector3(-0.2f, 0.18f, 0), 0.04f, s.Steel);
        // the vent stack and the control box
        p.Stack(0.05f, tank + new Vector3(MeltR * 0.6f, MeltH + 0.2f, -MeltR * 0.5f), deck + MeltH + 0.9f, accent);
        p.Box(new Vector3(0.4f, 0.55f, 0.3f), new Vector3(w / 2 - 0.25f, deck + 0.28f, -d / 2 + 0.25f), s.Machine);
        if (tier >= 3)   // the heat-recovery loop: the hot (red) and cold (blue) lines in from the north edge to the tank
            foreach (var (x, c) in new[] { (-0.12f, WaterHot), (0.12f, WaterCold) })
            {
                float z0 = -d / 2 + 0.1f, z1 = tank.Z - MeltR + 0.02f;
                p.Cyl(0.04f, z1 - z0, new Vector3(tank.X + x, deck + 0.25f, (z0 + z1) / 2), c, 8, Vector3.Back);
            }
    }

    // ---- the water recovery unit and the water works -----------------------------------------------------------------------------------------------

    private static (Vector3 At, Vector3 Size) RecoveryBox(float w, float d) => (new Vector3(-0.15f, 0.2f, -0.05f), new Vector3(w - 0.65f, 1.05f, d - 0.55f));

    private static void RecoveryLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        p.Skid(w, d);
        var (at, size) = RecoveryBox(w, d);
        p.Box(size, at + new Vector3(0, size.Y / 2, 0), WaterQuilt);
        for (int i = 1; i < 4; i++) p.Box(new Vector3(0.02f, size.Y - 0.08f, size.Z + 0.02f), at + new Vector3(-size.X / 2 + size.X * i / 4, size.Y / 2, 0), s.Seam);
        // the two rack bays' doors on the south face, the category band low on the box
        foreach (float f in new[] { -0.25f, 0.25f })
        {
            p.Box(new Vector3(size.X * 0.44f, size.Y * 0.82f, 0.03f), at + new Vector3(f * size.X, size.Y * 0.5f, size.Z / 2 + 0.01f), WaterRack);
            p.Box(new Vector3(0.04f, 0.18f, 0.03f), at + new Vector3(f * size.X + size.X * 0.17f, size.Y * 0.5f, size.Z / 2 + 0.03f), s.Dark);   // the latch
        }
        p.Box(new Vector3(size.X + 0.02f, 0.08f, size.Z + 0.02f), at + new Vector3(0, size.Y - 0.04f, 0), accent);
        // the distiller drum on the roof (its sight ring is a lamp part)
        var drum = at + new Vector3(-0.05f, size.Y + 0.24f, -0.05f);
        p.Cyl(0.22f, 0.7f, drum, s.Shell, 18, Vector3.Right);
        foreach (float x in new[] { -0.25f, 0.25f }) p.Box(new Vector3(0.06f, 0.14f, 0.3f), drum + new Vector3(x, -0.18f, 0), s.Dark);
        p.Box(new Vector3(0.2f, 0.2f, 0.2f), drum + new Vector3(0.45f, 0, 0), s.Machine);
        // the brine dryer at the east side: the heated box and the bag's dome on it
        var dry = new Vector3(w / 2 - 0.3f, 0.2f, -0.2f);
        p.Box(new Vector3(0.4f, 0.6f, 0.6f), dry + new Vector3(0, 0.3f, 0), s.Shell);
        Ellipsoid(p, new Vector3(0.16f, 0.12f, 0.22f), dry + new Vector3(0, 0.62f, 0), WaterBag);
        // the clean bottle and its pipe
        p.Bottle(0.13f, 0.55f, new Vector3(w / 2 - 0.3f, 0.2f, d / 2 - 0.3f), s.Shell, WaterBlue);
        p.Cyl(0.035f, 0.5f, new Vector3(w / 2 - 0.55f, 0.45f, d / 2 - 0.3f), s.Steel, 6, Vector3.Right);
    }

    // the works' plan (8 x 5 m): the hall north-west, two distillers on its roof, a row of multifiltration beds along the south, the dryer house east, the
    // clean tank south-east, the radiator north-east
    private static (Vector3 At, Vector3 Size) WaterHall(float w, float d) => (new Vector3(-w / 2 + 0.3f + w * 0.24f, 0.25f, -d / 2 + 0.3f + d * 0.27f), new Vector3(w * 0.48f, 2.2f, d * 0.54f));
    private static Vector3 WaterWorksTank(float w, float d) => new(w / 2 - 1.0f, 0.25f, d / 2 - 1.0f);
    private static Vector3 WaterWorksDryer(float w, float d) => new(w / 2 - 2.6f, 0.25f, -d / 2 + 1.0f);

    private static void WorksLook(AirParts p, float w, float d, Color accent)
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
        foreach (float x in new[] { -0.4f, 0.4f }) Ellipsoid(p, new Vector3(0.3f, 0.2f, 0.4f), dry + new Vector3(x, 1.5f, 0), WaterBag);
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

    // ---- the tank farm and the cistern -------------------------------------------------------------------------------------------------------------

    private static Vector3 FarmHouse(float w, float d) => new(w / 2 - 0.42f, 0.0f, 0.15f);

    private static void TankFarmLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float mw = w - 0.75f, mx = -w / 2 + 0.05f + mw / 2;
        Ellipsoid(p, new Vector3(mw / 2, 0.75f, d / 2 - 0.05f), new Vector3(mx, 0, 0), WaterRegolith);
        Ellipsoid(p, new Vector3(mw / 2 - 0.25f, 0.82f, d / 2 - 0.35f), new Vector3(mx, 0, 0), WaterRegolith.Lightened(0.06f));
        foreach (var (x, cap) in new[] { (mx - mw / 4, WaterBlue), (mx + mw / 4, s.Dark) })
        {
            p.Cyl(0.24f, 0.25f, new Vector3(x, 0.72f, 0), s.Shell, 16);
            p.Cyl(0.26f, 0.06f, new Vector3(x, 0.86f, 0), cap, 16);
            p.Cyl(0.27f, 0.04f, new Vector3(x, 0.78f, 0), accent, 16);
            p.Stack(0.03f, new Vector3(x + 0.3f, 0.4f, -0.2f), 1.2f, cap);
        }
        // the pump house and its pipes into the mound
        var house = FarmHouse(w, d);
        p.Box(new Vector3(0.6f, 0.9f, 0.8f), house + new Vector3(0, 0.45f, 0), s.Shell);
        p.Box(new Vector3(0.62f, 0.08f, 0.82f), house + new Vector3(0, 0.86f, 0), accent);
        p.Box(new Vector3(0.66f, 0.05f, 0.86f), house + new Vector3(0, 0.93f, 0), s.Dark);
        foreach (float z in new[] { -0.2f, 0.1f }) p.Cyl(0.05f, 0.5f, house + new Vector3(-0.5f, 0.3f, z), s.Steel, 8, Vector3.Right);
    }

    private static void CisternLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float r = Mathf.Min(w, d) / 2 - 0.25f, h = 1.35f, pad = 0.15f;
        p.Box(new Vector3(w - 0.2f, pad, d - 0.2f), new Vector3(0, pad / 2, 0), WaterBrick);
        p.Cyl(r, h, new Vector3(0, pad + h / 2, 0), WaterQuilt, 24);
        for (int i = 1; i < 4; i++) p.Cyl(r + 0.01f, 0.02f, new Vector3(0, pad + h * i / 4, 0), s.Seam, 24);
        p.Cyl(r + 0.02f, 0.12f, new Vector3(0, pad + h * 0.85f, 0), accent, 24);
        Ellipsoid(p, new Vector3(r, 0.22f, r), new Vector3(0, pad + h, 0), s.Shell);   // the shallow head
        p.Cyl(r * 0.35f, 0.1f, new Vector3(0, pad + h + 0.2f, 0), accent, 14);   // the manway lid
        // the sight tube up the south face, the water's blue in it, and the ladder on the east
        p.Box(new Vector3(0.08f, h * 0.8f, 0.06f), new Vector3(-0.25f, pad + h * 0.45f, r + 0.03f), s.Dark);
        p.Box(new Vector3(0.04f, h * 0.55f, 0.07f), new Vector3(-0.25f, pad + h * 0.33f, r + 0.04f), WaterBlue);
        p.Box(new Vector3(0.04f, h + 0.3f, 0.3f), new Vector3(r + 0.04f, pad + (h + 0.3f) / 2, 0), s.Dark);
    }

    // ---- the lamps and glows -----------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeWaterLamp(WaterSet set, int lamp, bool heater, int gauge, bool dryer, bool batch)
    {
        var s = ViewStyle.AirLook;
        var p = new AirParts();
        var colour = s.Lamp[lamp];
        bool working = lamp == 1;
        float w = set.W, d = set.D;
        void Beacon(Vector3 at, float size = 0.1f)
        {
            p.Box(new Vector3(size * 1.3f, size * 0.4f, size * 1.3f), at - new Vector3(0, size * 0.6f, 0), s.Dark);
            p.Box(new Vector3(size, size, size), at, colour);
        }
        // a level gauge: four segments up a face, lit blue to the step; facing south (+z) at a point
        void Gauge(Vector3 foot, float segH, float segW)
        {
            p.Box(new Vector3(segW + 0.04f, segH * 4 + 0.06f, 0.02f), foot + new Vector3(0, segH * 2, -0.01f), s.Dark);
            for (int i = 0; i < 4; i++) p.Box(new Vector3(segW, segH * 0.8f, 0.03f), foot + new Vector3(0, segH * (i + 0.5f), 0.01f), i < gauge ? WaterGauge : WaterGaugeOff);
        }
        switch (set.Form)
        {
            case WaterForm.Drill:
            {
                var box = DrillBox(w, d);
                Beacon(box + new Vector3(0.15f, 0.86f, 0.1f));
                // working: the heated auger's slit glows and the injector head's work light is on
                var cyc = DrillCyclone(w, d);
                var bin = DrillBin(w, d);
                var a = cyc + new Vector3(0, 0.45f, 0.1f);
                var b = bin + new Vector3(0, 0.95f, -0.3f);
                p.Cyl(0.04f, a.DistanceTo(b) * 0.8f, (a + b) / 2 + new Vector3(0.1f, 0, 0), working ? WaterHeat : WaterHeatOff, 6, b - a);
                var well = DrillWell(w, d);
                if (working) p.Box(new Vector3(0.18f, 0.1f, 0.08f), new Vector3(well.X, DrillTop(set.Tier) - 0.9f, well.Z + 0.22f), s.Lamp[1].Lightened(0.6f));
                break;
            }
            case WaterForm.Melter:
            {
                var tank = MeltTank(w, d);
                Beacon(new Vector3(w / 2 - 0.25f, 0.2f + 0.68f, -d / 2 + 0.25f));
                // the heater window on the tank's south face: the melt glowing orange while it works
                p.Box(new Vector3(0.32f, 0.45f, 0.04f), tank + new Vector3(0, MeltH * 0.4f, MeltR + 0.005f), working ? WaterHeat : WaterHeatOff);
                break;
            }
            case WaterForm.Recovery:
            {
                var (at, size) = RecoveryBox(w, d);
                Beacon(at + new Vector3(-size.X / 2 + 0.12f, size.Y + 0.1f, size.Z / 2 - 0.12f), 0.09f);
                // the frost heater's strip low on the south face, the gauge on the east rack door, the dryer's window, the distiller's ring
                p.Box(new Vector3(size.X * 0.9f, 0.05f, 0.03f), at + new Vector3(0, 0.08f, size.Z / 2 + 0.03f), heater ? WaterHeat : WaterHeatOff);
                Gauge(at + new Vector3(size.X * 0.25f, size.Y * 0.2f, size.Z / 2 + 0.04f), 0.12f, 0.08f);
                var dry = new Vector3(w / 2 - 0.3f, 0.2f, -0.2f);
                p.Box(new Vector3(0.25f, 0.18f, 0.03f), dry + new Vector3(0, 0.3f, 0.31f), dryer ? WaterHeat : WaterHeatOff);
                p.Cyl(0.225f, 0.06f, at + new Vector3(-0.05f, size.Y + 0.24f, -0.05f), batch ? WaterCyan : WaterGaugeOff, 18, Vector3.Right);
                break;
            }
            case WaterForm.Works:
            {
                var (hall, hs) = WaterHall(w, d);
                Beacon(hall + new Vector3(hs.X / 2 - 0.3f, hs.Y + 0.25f, hs.Z / 2 - 0.3f), 0.16f);
                p.Box(new Vector3(hs.X * 0.9f, 0.08f, 0.03f), hall + new Vector3(0, 0.12f, hs.Z / 2 + 0.03f), heater ? WaterHeat : WaterHeatOff);
                var tank = WaterWorksTank(w, d);
                Gauge(tank + new Vector3(0, 0.3f, 0.86f), 0.35f, 0.16f);
                var dry = WaterWorksDryer(w, d);
                p.Box(new Vector3(1.0f, 0.4f, 0.03f), dry + new Vector3(0, 0.7f, 0.72f), dryer ? WaterHeat : WaterHeatOff);
                foreach (float f in new[] { -0.22f, 0.22f })
                    p.Cyl(0.43f, 0.1f, hall + new Vector3(f * hs.X, hs.Y + 0.55f, -0.1f), batch ? WaterCyan : WaterGaugeOff, 20, Vector3.Right);
                break;
            }
            case WaterForm.TankFarm:
            {
                var house = FarmHouse(w, d);
                Beacon(house + new Vector3(0.18f, 1.03f, 0.25f), 0.08f);
                p.Box(new Vector3(0.5f, 0.05f, 0.03f), house + new Vector3(0, 0.1f, 0.42f), heater ? WaterHeat : WaterHeatOff);
                Gauge(house + new Vector3(0.12f, 0.2f, 0.42f), 0.12f, 0.1f);
                break;
            }
        }
        return MeshMerge.Build(p.Parts);
    }

    // ---- the base's own recycler (inside the colony base's cutaway) --------------------------------------------------------------------------------

    private static (Vector3 North, Vector3 South) RecyclerRacks(float w, float d)
    {
        float x = -w / 2 + KitWallT + 0.32f;
        return (new Vector3(x, KitFloorM, -(KitDoorM / 2 + 0.68f)), new Vector3(x, KitFloorM, KitDoorM / 2 + 0.68f));
    }

    private const float RackW = 1.0f, RackH = 1.9f, RackD = 0.6f;

    private static void RecyclerRacksLook(KitParts p, float w, float d)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        var (north, south) = RecyclerRacks(w, d);
        foreach (var r in new[] { north, south })
        {
            p.Box(RackD, RackH, RackW, r.X, r.Y + RackH / 2, r.Z, WaterRack);
            for (int i = 1; i < 4; i++) p.Box(RackD + 0.01f, 0.025f, RackW - 0.08f, r.X, r.Y + RackH * i / 4, r.Z, k.Dark.Lightened(0.2f));   // the drawers' seams
            p.Box(RackD + 0.02f, 0.08f, RackW + 0.02f, r.X, r.Y + RackH - 0.04f, r.Z, p.Accent);
        }
        // WRS 1: the multifiltration beds behind a window; WRS 2: the distiller drum lying in its upper bay
        p.Box(0.02f, 0.5f, 0.6f, north.X + RackD / 2 + 0.005f, north.Y + 1.15f, north.Z, k.Glass.Darkened(0.4f));
        foreach (float z in new[] { -0.18f, 0f, 0.18f }) p.Cyl(0.06f, 0.42f, north.X + RackD / 2 - 0.05f, north.Y + 1.15f, north.Z + z, s.Shell, seg: 10);
        p.Cyl(0.2f, 0.55f, south.X + RackD / 2 - 0.12f, south.Y + 1.25f, south.Z, s.Shell, new Vector3(90, 0, 0), seg: 16);
        // the brine tray: a shallow drawer pulled out of WRS 2's foot, on its runners
        p.Box(0.55f, 0.12f, 0.75f, south.X + RackD / 2 + 0.2f, south.Y + 0.22f, south.Z, k.Steel);
        p.Box(0.5f, 0.02f, 0.7f, south.X + RackD / 2 + 0.2f, south.Y + 0.17f, south.Z, k.Dark);
    }

    private static readonly Dictionary<(float, float), ArrayMesh?[]> RecyclerLamps = new();

    public static ArrayMesh RecyclerLamp(float w, float d, int state)
    {
        state = Math.Clamp(state, 0, 11);
        if (!RecyclerLamps.TryGetValue((w, d), out var set)) RecyclerLamps[(w, d)] = set = new ArrayMesh?[12];
        return set[state] ??= BakeRecyclerLamp(w, d, state % 3, state / 3);
    }

    private static ArrayMesh BakeRecyclerLamp(float w, float d, int lamp, int tray)
    {
        var s = ViewStyle.AirLook;
        var p = new AirParts();
        var (north, south) = RecyclerRacks(w, d);
        foreach (var r in new[] { north, south })
            p.Box(new Vector3(0.02f, 0.06f, 0.12f), r + new Vector3(RackD / 2 + 0.012f, RackH - 0.2f, RackW / 2 - 0.15f), s.Lamp[lamp]);
        // the distiller's sight ring while it works a batch
        p.Box(new Vector3(0.02f, 0.06f, 0.4f), south + new Vector3(RackD / 2 + 0.012f, 1.25f, 0), lamp == 1 ? WaterCyan : WaterGaugeOff);
        if (tray > 0)   // the brine in the tray, rising with its step
            p.Box(new Vector3(0.46f, 0.02f * tray, 0.66f), south + new Vector3(RackD / 2 + 0.2f, 0.18f + 0.01f * tray, 0), WaterSalt.Darkened(0.05f * (3 - tray)));
        return MeshMerge.Build(p.Parts);
    }
}
