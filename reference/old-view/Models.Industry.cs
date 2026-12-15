namespace MarsColony.Game.View;

/// The industry chain (asset pass 11, Ivo 2026-12-07: one proper model per building, tier by tier).
public static partial class Models
{
    public enum IndustryForm { Smelter, MetalShop, BrickPress, Polymer, PolymerWorks, SupplyWorks }

    // ---- colours [proposal; tune freely] ----------------------------------------------------------------------------------------------------------

    private static readonly Color IndIron = new(0.30f, 0.30f, 0.32f), IndSlag = new(0.30f, 0.24f, 0.22f), IndCopper = new(0.80f, 0.46f, 0.22f),
        IndBrick = new(0.56f, 0.30f, 0.20f), IndRefractory = new(0.72f, 0.66f, 0.58f), IndMarsSteel = new(0.38f, 0.32f, 0.29f), IndRobot = new(0.92f, 0.55f, 0.14f),
        IndHydrogen = new(0.82f, 0.22f, 0.20f), IndFilm = new(0.90f, 0.93f, 0.95f), IndTile = new(0.52f, 0.46f, 0.36f), IndGreenBrick = new(0.50f, 0.40f, 0.32f),
        IndRegolith = new(0.58f, 0.38f, 0.26f), IndPellet = new(0.93f, 0.93f, 0.90f), IndHot = new(1.0f, 0.42f, 0.08f), IndArc = new(0.78f, 0.95f, 1.0f);

    public static IndustryForm? IndustryFormOf(string kind, float w = 0, float d = 0) =>
        KindLook.Makes(kind, "brick") ? IndustryForm.BrickPress
        : KindLook.Makes(kind, "steel") ? IndustryForm.MetalShop
        : KindLook.Makes(kind, "iron") ? IndustryForm.Smelter
        : KindLook.Makes(kind, "polymer") ? (w * d >= 20f ? IndustryForm.PolymerWorks : IndustryForm.Polymer)
        : KindLook.Makes(kind, "consumables") ? IndustryForm.SupplyWorks
        : null;

    public static bool IsIndustry(string kind) => IndustryFormOf(kind) != null;

    /// One industry look at one footprint and tier: its body and its lamp-and-glow in each state (0 standing by, 1 working, 2 stopped).
    public sealed class IndustrySet
    {
        private ArrayMesh? _body;
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[3];
        public IndustryForm Form { get; internal set; }
        internal float W, D;
        internal int Tier;
        internal Color Accent;

        public ArrayMesh Body => _body ??= BakeIndustry(this, -1);
        public ArrayMesh Lamp(int state) => _lamps[state = Math.Clamp(state, 0, 2)] ??= BakeIndustry(this, state);
    }

    private static readonly Dictionary<(IndustryForm, float, float, int), IndustrySet> IndustrySets = new();

    public static IndustrySet Industry(string kind, float w, float d, int tier)
    {
        var form = IndustryFormOf(kind, w, d) ?? IndustryForm.SupplyWorks;
        tier = Math.Clamp(tier, 1, 3);
        if (!IndustrySets.TryGetValue((form, w, d, tier), out var set))
            IndustrySets[(form, w, d, tier)] = set = new IndustrySet { Form = form, W = w, D = d, Tier = tier, Accent = ViewStyle.KindColour(kind) };
        return set;
    }

    private static Model IndustryModel(string kind, float w, float d, int tier)
    {
        var m = new Model();
        m.AddKitMesh(Industry(kind, w, d, tier).Body, ViewStyle.KindColour(kind), body: true);
        return m;
    }

    /// One look writes its body parts to <c>p</c> and its lamp and glow parts to <c>g</c>, so the two always line up; the body bake (state -1) keeps
    /// <c>p</c>, a lamp bake keeps <c>g</c>.
    private sealed record IndCtx(AirParts P, AirParts G, float W, float D, int Tier, Color Accent, int State)
    {
        public bool Working => State == 1;
        public Color LampColour => ViewStyle.AirLook.Lamp[Math.Max(State, 0)];

        public void Beacon(Vector3 at, float size = 0.1f)
        {
            var s = ViewStyle.AirLook;
            P.Box(new Vector3(size * 1.4f, size * 0.4f, size * 1.4f), at - new Vector3(0, size * 0.65f, 0), s.Dark);
            G.Box(new Vector3(size, size, size), at, LampColour);
        }
    }

    private static ArrayMesh BakeIndustry(IndustrySet set, int state)
    {
        var p = new AirParts();
        var g = new AirParts();
        var c = new IndCtx(p, g, set.W, set.D, set.Tier, set.Accent, state);
        switch (set.Form)
        {
            case IndustryForm.Smelter: SmelterLook(c); break;
            case IndustryForm.MetalShop: MetalShopLook(c); break;
            case IndustryForm.BrickPress: BrickPressLook(c); break;
            case IndustryForm.Polymer: PolymerLook(c); break;
            case IndustryForm.PolymerWorks: PolymerWorksLook(c); break;
            default: SupplyWorksLook(c); break;
        }
        return MeshMerge.Build((state < 0 ? p : g).Parts, groundShade: state < 0 && ViewStyle.WorldTextures);
    }

    // ---- shared pieces ----------------------------------------------------------------------------------------------------------------------------

    private static void IndHopper(AirParts p, Vector3 foot, float r, float mouthY, Color feed, Color frame)
    {
        var s = ViewStyle.AirLook;
        float coneH = r * 1.1f, legH = mouthY - coneH - foot.Y;
        foreach (float x in new[] { -r * 0.7f, r * 0.7f })
            foreach (float z in new[] { -r * 0.7f, r * 0.7f })
                p.Box(new Vector3(0.06f, mouthY - foot.Y, 0.06f), foot + new Vector3(x, (mouthY - foot.Y) / 2, z), frame);
        p.Cyl(r * 0.25f, coneH, foot + new Vector3(0, legH + coneH / 2, 0), s.Steel, 12, top: 4f);   // the cone, mouth up
        p.Cyl(r * 1.02f, 0.06f, foot + new Vector3(0, mouthY - foot.Y, 0), s.Dark, 14);              // the rim
        Ellipsoid(p, new Vector3(r * 0.8f, 0.1f, r * 0.8f), foot + new Vector3(0, mouthY - foot.Y - 0.04f, 0), feed);
    }

    private static float IndColumn(AirParts p, Vector3 foot, float r, float h, Color body, Color band, int bands = 2)
    {
        p.Cyl(r, h, foot + new Vector3(0, h / 2, 0), body, 16);
        p.Dome(r, foot + new Vector3(0, h, 0), body);
        for (int i = 1; i <= bands; i++) p.Cyl(r + 0.012f, 0.06f, foot + new Vector3(0, h * i / (bands + 1), 0), band, 16);
        return foot.Y + h + r;
    }

    private static void IndLadder(AirParts p, Vector3 foot, float h, Color c)
    {
        foreach (float x in new[] { -0.17f, 0.17f }) p.Box(new Vector3(0.03f, h, 0.03f), foot + new Vector3(x, h / 2, 0), c);
        for (float y = 0.25f; y < h; y += 0.3f) p.Box(new Vector3(0.34f, 0.025f, 0.025f), foot + new Vector3(0, y, 0), c);
    }

    private static void IndPlatform(AirParts p, Vector3 at, float half, float y, Color c)
    {
        p.Box(new Vector3(2 * half, 0.05f, 2 * half), new Vector3(at.X, y, at.Z), c);
        foreach (var (dx, dz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
        {
            p.Box(new Vector3(0.05f, y - at.Y, 0.05f), new Vector3(at.X + dx * (half - 0.03f), at.Y + (y - at.Y) / 2, at.Z + dz * (half - 0.03f)), c);
            p.Box(new Vector3(0.03f, 0.5f, 0.03f), new Vector3(at.X + dx * (half - 0.03f), y + 0.25f, at.Z + dz * (half - 0.03f)), c);
        }
        foreach (float sgn in new[] { -1f, 1f })
        {
            p.Box(new Vector3(2 * half, 0.03f, 0.03f), new Vector3(at.X, y + 0.5f, at.Z + sgn * (half - 0.03f)), c);
            p.Box(new Vector3(0.03f, 0.03f, 2 * half), new Vector3(at.X + sgn * (half - 0.03f), y + 0.5f, at.Z), c);
        }
    }

    private static void IndCabinet(AirParts p, Vector3 foot, Vector3 size, Color body, Color accent)
    {
        var s = ViewStyle.AirLook;
        p.Box(size, foot + new Vector3(0, size.Y / 2, 0), body);
        for (int i = 0; i < 3; i++) p.Box(new Vector3(size.X * 0.7f, 0.04f, 0.02f), foot + new Vector3(0, size.Y * (0.55f + i * 0.1f), size.Z / 2 + 0.01f), s.Dark);
        p.Box(new Vector3(size.X * 0.3f, 0.08f, 0.02f), foot + new Vector3(-size.X * 0.2f, size.Y * 0.3f, size.Z / 2 + 0.01f), accent);
    }

    // ---- the regolith smelter ---------------------------------------------------------------------------------------------------------------------

    private static void SmelterLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d, margin: 0.08f, plate: 0.14f);
        var frame = c.Tier >= 2 ? IndMarsSteel : s.Dark;
        // the feed hopper and the magnetic drum separator at the west end; the magnetic part goes up the conveyor, the rest down the chute to the skip
        var hop = new Vector3(-w / 2 + 0.7f, deck, -d / 2 + 0.75f);
        IndHopper(p, hop, 0.5f, deck + 1.9f, IndRegolith, frame);
        var drum = new Vector3(-w / 2 + 0.75f, deck + 0.65f, 0.35f);
        p.Cyl(0.34f, 0.95f, drum, s.Machine, 18, Vector3.Right);
        foreach (float x in new[] { -0.5f, 0.5f }) p.Cyl(0.38f, 0.05f, drum + new Vector3(x, 0, 0), c.Accent, 18, Vector3.Right);
        p.Box(new Vector3(1.0f, 0.12f, 0.5f), drum + new Vector3(0, 0.4f, -0.05f), s.Shell);   // the magnet hood
        foreach (float x in new[] { -0.4f, 0.4f })
            p.Box(new Vector3(0.08f, 0.65f, 0.5f), new Vector3(drum.X + x, deck + 0.32f, drum.Z), frame);
        p.Strut(hop + new Vector3(0, 0.75f, 0), drum + new Vector3(0, 0.35f, -0.2f), 0.08f, s.Steel);   // the hopper's feed chute
        // the slag skip south-west, the tailings in it
        var skip = new Vector3(-w / 2 + 0.85f, deck, d / 2 - 0.45f);
        p.Box(new Vector3(1.0f, 0.42f, 0.6f), skip + new Vector3(0, 0.21f, 0), s.Dark);
        Ellipsoid(p, new Vector3(0.45f, 0.2f, 0.26f), skip + new Vector3(0, 0.42f, 0), IndSlag);
        p.Strut(drum + new Vector3(0.1f, -0.2f, 0.25f), skip + new Vector3(0.1f, 0.5f, -0.1f), 0.07f, s.Steel);
        // the reactor(s): the fluid bed in its lining, the cyclone on top, the sight window low on the south face
        float rr = 0.62f, rh = 3.0f;
        var reactors = c.Tier >= 3 ? new[] { new Vector3(-0.55f, deck, -0.45f), new Vector3(0.85f, deck, -0.45f) } : new[] { new Vector3(0.1f, deck, -0.45f) };
        foreach (var r in reactors)
        {
            var lining = c.Tier >= 2 ? IndBrick : s.Gold;
            p.Cyl(rr + 0.08f, 0.3f, r + new Vector3(0, 0.15f, 0), s.Dark, 18);   // the plinth with the gas distributor
            p.Cyl(rr, rh, r + new Vector3(0, 0.3f + rh / 2, 0), lining, 20);
            if (c.Tier >= 2)
                for (int i = 1; i < 6; i++) p.Cyl(rr + 0.01f, 0.03f, r + new Vector3(0, 0.3f + rh * i / 6, 0), IndBrick.Darkened(0.25f), 20);
            else
                foreach (float f in new[] { 0.3f, 0.6f, 0.85f }) p.Cyl(rr + 0.01f, 0.04f, r + new Vector3(0, 0.3f + rh * f, 0), s.GoldDark, 20);
            float top = r.Y + 0.3f + rh;
            p.Cyl(rr * 0.75f, 0.35f, r + new Vector3(0, top - r.Y + 0.17f, 0), s.Steel, 16, top: 0.5f);   // the head
            // the cyclone beside the head: a drum on a cone, the dust leg back down
            var cyc = r + new Vector3(0.45f, top - r.Y + 0.25f, 0.2f);
            p.Cyl(0.2f, 0.45f, cyc + new Vector3(0, 0.25f, 0), s.Shell, 12);
            p.Cyl(0.05f, 0.35f, cyc - new Vector3(0, 0.15f, 0), s.Shell, 12, top: 4f);
            p.Strut(r + new Vector3(0, top - r.Y + 0.3f, 0), cyc + new Vector3(0, 0.35f, 0), 0.07f, s.Steel);
            // the sight window and its glow
            var win = r + new Vector3(0, 0.9f, rr + 0.005f);
            p.Box(new Vector3(0.42f, 0.5f, 0.05f), win, s.Dark);
            if (c.Working) g.Box(new Vector3(0.32f, 0.38f, 0.03f), win + new Vector3(0, 0, 0.03f), IndHot);
            // the discharge leg down to the iron bin
            p.Strut(r + new Vector3(0.2f, 0.3f, rr * 0.6f), new Vector3(r.X + 0.25f, deck + 0.75f, d / 2 - 0.75f), 0.07f, s.Steel);
        }
        var r0 = reactors[0];
        float rtop = deck + 0.3f + rh;
        // the inclined conveyor from the separator up to the reactor's head, on two trestles
        var c0 = drum + new Vector3(0.45f, 0.25f, -0.1f);
        var c1 = new Vector3(r0.X - rr - 0.05f, rtop + 0.1f, r0.Z + 0.1f);
        p.Box(new Vector3(c0.DistanceTo(c1), 0.12f, 0.32f), (c0 + c1) / 2, s.Machine,
            new Vector3(0, 0, Mathf.RadToDeg(Mathf.Atan2(c1.Y - c0.Y, c1.X - c0.X))));
        if (c.Tier >= 3)   // a covered conveyor: the gallery's roof
            p.Box(new Vector3(c0.DistanceTo(c1), 0.06f, 0.44f), (c0 + c1) / 2 + new Vector3(0, 0.2f, 0), s.Shell,
                new Vector3(0, 0, Mathf.RadToDeg(Mathf.Atan2(c1.Y - c0.Y, c1.X - c0.X))));
        foreach (float f in new[] { 0.35f, 0.7f })
        {
            var at = c0.Lerp(c1, f);
            p.Box(new Vector3(0.06f, at.Y - deck, 0.3f), new Vector3(at.X, deck + (at.Y - deck) / 2, at.Z), frame);
        }
        // T2+: the Mars-steel access platform round the (first) reactor's head, and its ladder
        if (c.Tier >= 2)
        {
            IndPlatform(p, new Vector3(r0.X, deck, r0.Z), rr + 0.25f, deck + 2.3f, IndMarsSteel);
            IndLadder(p, new Vector3(r0.X - rr - 0.3f, deck, r0.Z + 0.35f), 2.3f, IndMarsSteel);
        }
        // the sponge-iron bin south of the reactors, the grey pellets heaped in it
        var bin = new Vector3(reactors[^1].X * 0.5f + r0.X * 0.5f + 0.2f, deck, d / 2 - 0.65f);
        p.Box(new Vector3(c.Tier >= 3 ? 2.0f : 1.1f, 0.55f, 0.8f), bin + new Vector3(0, 0.27f, 0), s.Steel);
        p.Box(new Vector3(c.Tier >= 3 ? 2.02f : 1.12f, 0.06f, 0.82f), bin + new Vector3(0, 0.52f, 0), c.Accent);
        Ellipsoid(p, new Vector3(c.Tier >= 3 ? 0.9f : 0.48f, 0.16f, 0.34f), bin + new Vector3(0, 0.55f, 0), IndIron);
        // the hydrogen loop east: the condenser's fins (north), the electrolyser cabinet, the H2 bottles, the O2 store
        float ex = w / 2 - 0.75f;
        var cond = new Vector3(ex, deck, -d / 2 + 0.55f);
        p.Box(new Vector3(1.1f, 0.25f, 0.6f), cond + new Vector3(0, 0.12f, 0), s.Dark);
        for (int i = 0; i < 8; i++) p.Box(new Vector3(0.03f, 0.9f, 0.55f), cond + new Vector3(-0.5f + i * 1.0f / 7, 0.7f, 0), s.Fin);
        p.Strut(new Vector3(r0.X + rr * 0.4f, rtop + 0.3f, r0.Z - 0.2f), cond + new Vector3(-0.4f, 1.2f, 0), 0.07f, s.Steel);   // the off-gas line
        var cab = new Vector3(ex - 0.1f, deck, 0.25f);
        IndCabinet(p, cab, new Vector3(1.0f, 1.25f, 0.7f), s.Shell, c.Accent);
        for (int i = 0; i < 5; i++) p.Box(new Vector3(0.03f, 0.9f, 0.08f), cab + new Vector3(-0.4f + i * 0.2f, 0.62f, -0.38f), s.Fin);   // the stack's fins
        c.Beacon(cab + new Vector3(0.35f, 1.25f + 0.12f, 0.2f));
        foreach (float z in new[] { -0.2f, 0.12f }) p.Bottle(0.12f, 0.9f, new Vector3(w / 2 - 0.22f, deck, z), s.Shell, IndHydrogen);
        p.Bottle(0.24f, 0.95f, new Vector3(ex + 0.25f, deck, d / 2 - 0.4f), s.Shell, s.OxygenBand);   // the O2 store
        p.Strut(cab + new Vector3(0, 1.1f, 0.35f), new Vector3(ex + 0.25f, deck + 1.0f, d / 2 - 0.4f), 0.04f, s.Steel);
        p.Strut(cab + new Vector3(-0.5f, 0.9f, -0.2f), new Vector3(r0.X + rr, deck + 0.4f, r0.Z), 0.05f, IndHydrogen.Darkened(0.2f));   // the H2 back to the bed
    }

    // ---- the metal shop ---------------------------------------------------------------------------------------------------------------------------

    private static void MetalShopLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d, margin: 0.08f, plate: 0.14f);
        var frame = c.Tier >= 2 ? IndMarsSteel : s.Dark;
        float lineZ = -0.35f;
        // the induction furnace: a crucible in its copper coil, between the posts of its tilting frame; the power and cooling cabinet behind it
        var fur = new Vector3(-w / 2 + 0.75f, deck, lineZ);
        foreach (float x in new[] { -0.55f, 0.55f })
        {
            p.Box(new Vector3(0.1f, 1.0f, 0.18f), fur + new Vector3(x, 0.5f, 0), frame);
            p.Cyl(0.08f, 0.12f, fur + new Vector3(x, 0.85f, 0), s.Dark, 10, Vector3.Right);   // the trunnion
        }
        p.Cyl(0.42f, 0.85f, fur + new Vector3(0, 0.55f, 0), c.Tier >= 2 ? IndRefractory : s.Machine, 18);
        for (int i = 0; i < 5; i++) p.Cyl(0.44f, 0.05f, fur + new Vector3(0, 0.25f + i * 0.13f, 0), IndCopper, 18);
        p.Cyl(0.44f, 0.05f, fur + new Vector3(0, 0.99f, 0), s.Dark, 18);   // the rim
        p.Box(new Vector3(0.2f, 0.06f, 0.16f), fur + new Vector3(0.45f, 0.98f, 0), s.Dark);   // the pouring spout, toward the caster
        if (c.Working) g.Cyl(0.32f, 0.02f, fur + new Vector3(0, 1.0f, 0), IndHot, 16);
        var pc = new Vector3(fur.X, deck, -d / 2 + 0.3f);
        IndCabinet(p, pc + new Vector3(0, 0, 0.02f), new Vector3(0.9f, 1.1f, 0.4f), s.Shell, c.Accent);
        c.Beacon(pc + new Vector3(0.32f, 1.22f, 0.05f));
        foreach (float x in new[] { -0.2f, 0.2f }) p.Strut(pc + new Vector3(x, 0.4f, 0.2f), fur + new Vector3(x, 0.3f, -0.4f), 0.035f, IndCopper.Darkened(0.3f));   // the water-cooled leads
        // the caster: the tundish on its stand, the mould below, the strand out to the roll stand
        var cast = new Vector3(fur.X + 1.0f, deck, lineZ);
        foreach (float z in new[] { -0.25f, 0.25f }) p.Box(new Vector3(0.06f, 0.95f, 0.06f), cast + new Vector3(0, 0.47f, z), frame);
        p.Box(new Vector3(0.45f, 0.25f, 0.6f), cast + new Vector3(0, 1.0f, 0), IndRefractory);
        p.Box(new Vector3(0.3f, 0.35f, 0.3f), cast + new Vector3(0, 0.6f, 0), s.Machine);
        var strandA = cast + new Vector3(0.1f, 0.45f, 0);
        // the roll stand: two housings, the two rolls, the screw-down on top, the drive spindles off to the north
        var stand = new Vector3(cast.X + 1.0f, deck, lineZ);
        foreach (float z in new[] { -0.42f, 0.42f })
        {
            p.Box(new Vector3(0.5f, 1.35f, 0.12f), stand + new Vector3(0, 0.67f, z), s.Machine);
            p.Box(new Vector3(0.52f, 0.1f, 0.14f), stand + new Vector3(0, 1.3f, z), c.Accent);
        }
        p.Cyl(0.2f, 0.78f, stand + new Vector3(0, 0.62f, 0), s.Steel, 16, Vector3.Back);
        p.Cyl(0.2f, 0.78f, stand + new Vector3(0, 1.04f, 0), s.Steel, 16, Vector3.Back);
        p.Box(new Vector3(0.4f, 0.2f, 0.9f), stand + new Vector3(0, 1.45f, 0), s.Dark);
        p.Cyl(0.06f, 0.6f, stand + new Vector3(0, 0.62f, -0.75f), s.Dark, 8, Vector3.Back);
        p.Cyl(0.06f, 0.6f, stand + new Vector3(0, 1.04f, -0.75f), s.Dark, 8, Vector3.Back);
        p.Box(new Vector3(0.45f, 0.5f, 0.35f), stand + new Vector3(0, 0.83f, -1.1f + 0.1f), s.Machine);   // the drive motor
        // the strand into the stand and the run-out table out of it (the strip glows working)
        var strandB = stand + new Vector3(-0.25f, 0.82f, 0);
        p.Strut(strandA, strandB, 0.06f, IndIron);
        float rx0 = stand.X + 0.3f, rx1 = w / 2 - 1.25f;
        for (float x = rx0; x <= rx1 + 0.01f; x += 0.16f) p.Cyl(0.05f, 0.7f, new Vector3(x, deck + 0.55f, lineZ), s.Steel, 8, Vector3.Back);
        foreach (float x in new[] { rx0, rx1 }) p.Box(new Vector3(0.06f, 0.5f, 0.75f), new Vector3(x, deck + 0.27f, lineZ), frame);
        p.Box(new Vector3(rx1 - rx0, 0.025f, 0.45f), new Vector3((rx0 + rx1) / 2, deck + 0.61f, lineZ), IndIron);
        if (c.Working) g.Box(new Vector3((rx1 - rx0) * 0.6f, 0.02f, 0.42f), new Vector3(rx0 + (rx1 - rx0) * 0.3f, deck + 0.63f, lineZ), IndHot);
        // the wire-arc cell(s) at the east end: the build table, the part growing on it, the robot, the wire spool
        var cells = c.Tier >= 3 ? new[] { new Vector3(w / 2 - 0.6f, deck, -0.45f), new Vector3(w / 2 - 0.6f, deck, 0.7f) } : new[] { new Vector3(w / 2 - 0.6f, deck, 0.15f) };
        foreach (var cell in cells)
        {
            var table = cell + new Vector3(-0.1f, 0, 0);
            p.Box(new Vector3(0.6f, 0.5f, 0.5f), table + new Vector3(0, 0.25f, 0), s.Dark);
            for (int i = 0; i < 6; i++) p.Cyl(0.16f - i * 0.006f, 0.05f, table + new Vector3(0, 0.53f + i * 0.05f, 0), i % 2 == 0 ? s.Steel : IndIron, 14);   // the walls laid bead by bead
            var bas = cell + new Vector3(0.38f, 0, -0.3f);
            p.Cyl(0.13f, 0.35f, bas + new Vector3(0, 0.17f, 0), IndRobot, 12);
            var shoulder = bas + new Vector3(0, 0.5f, 0);
            var elbow = shoulder + new Vector3(-0.1f, 0.55f, 0.05f);
            var wrist = new Vector3(table.X + 0.08f, deck + 1.05f, table.Z);
            p.Ball(0.1f, shoulder, IndRobot);
            p.Strut(bas + new Vector3(0, 0.3f, 0), shoulder, 0.08f, IndRobot);
            p.Strut(shoulder, elbow, 0.065f, IndRobot);
            p.Strut(elbow, wrist, 0.05f, IndRobot);
            p.Strut(wrist, wrist + new Vector3(-0.02f, -0.18f, 0), 0.025f, s.Dark);   // the torch
            if (c.Working) g.Ball(0.05f, new Vector3(table.X, deck + 0.85f, table.Z), IndArc);
            p.Cyl(0.16f, 0.1f, bas + new Vector3(0.05f, 0.42f, 0.55f), IndCopper, 14, Vector3.Back);   // the wire spool
            p.Box(new Vector3(0.05f, 0.4f, 0.05f), bas + new Vector3(0.05f, 0.2f, 0.55f), s.Dark);
        }
        // plate and tube stacked south of the line
        var plate = new Vector3(-0.4f, deck, d / 2 - 0.45f);
        for (int i = 0; i < 5; i++) p.Box(new Vector3(1.1f, 0.04f, 0.55f), plate + new Vector3(0, 0.1f + i * 0.045f, 0), i % 2 == 0 ? IndIron : s.Steel);
        foreach (float x in new[] { -0.5f, 0.5f }) p.Box(new Vector3(0.08f, 0.08f, 0.6f), plate + new Vector3(x, 0.04f, 0), s.Dark);
        for (int i = 0; i < 4; i++) p.Cyl(0.06f, 1.0f, new Vector3(0.75f, deck + 0.08f + (i == 3 ? 0.1f : 0), d / 2 - 0.6f + (i == 3 ? 0.06f : i * 0.12f)), s.Steel, 8, Vector3.Right);
        // T2+: a jib crane over the furnace; T3: the shop's Mars-steel frame (columns and roof beams, open so the work shows)
        if (c.Tier >= 2)
        {
            var post = fur + new Vector3(-0.55f, 0, 0.6f);
            p.Box(new Vector3(0.12f, 2.4f, 0.12f), post + new Vector3(0, 1.2f, 0), IndMarsSteel);
            p.Box(new Vector3(1.7f, 0.12f, 0.1f), post + new Vector3(0.8f, 2.3f, 0), IndMarsSteel);
            p.Strut(post + new Vector3(0, 1.8f, 0), post + new Vector3(0.9f, 2.25f, 0), 0.03f, IndMarsSteel);
            p.Box(new Vector3(0.14f, 0.16f, 0.14f), post + new Vector3(0.6f, 2.15f, 0), s.Hazard);   // the hoist
            p.Cyl(0.01f, 0.8f, post + new Vector3(0.6f, 1.67f, 0), s.Dark, 4);
        }
        if (c.Tier >= 3)
        {
            float hy = 2.9f;
            foreach (float x in new[] { -w / 2 + 0.12f, 0, w / 2 - 0.12f })
                foreach (float z in new[] { -d / 2 + 0.12f, d / 2 - 0.12f })
                    p.Box(new Vector3(0.14f, hy - deck, 0.14f), new Vector3(x, deck + (hy - deck) / 2, z), IndMarsSteel);
            foreach (float z in new[] { -d / 2 + 0.12f, d / 2 - 0.12f }) p.Box(new Vector3(w - 0.1f, 0.16f, 0.14f), new Vector3(0, hy, z), IndMarsSteel);
            foreach (float x in new[] { -w / 2 + 0.12f, 0, w / 2 - 0.12f }) p.Box(new Vector3(0.12f, 0.14f, d - 0.1f), new Vector3(x, hy, 0), IndMarsSteel);
            p.Box(new Vector3(w - 0.3f, 0.1f, 0.14f), new Vector3(0, hy - 0.1f, lineZ), s.Hazard);   // the bridge crane's runway over the line
        }
    }

    // ---- the brick press --------------------------------------------------------------------------------------------------------------------------

    private static void BrickPressLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d, margin: 0.08f, plate: 0.14f);
        var frame = c.Tier >= 2 ? IndMarsSteel : s.Dark;
        float lineZ = -0.4f;
        // the sieve and the feed hopper at the west end; T3 a dust cover over it
        var hop = new Vector3(-w / 2 + 0.55f, deck, lineZ);
        IndHopper(p, hop, 0.42f, deck + 1.55f, IndRegolith, frame);
        p.Box(new Vector3(0.8f, 0.08f, 0.6f), hop + new Vector3(0, 1.72f, 0), s.Machine, new Vector3(0, 0, -10));   // the vibrating sieve
        if (c.Tier >= 3)
        {
            foreach (float x in new[] { -0.45f, 0.45f }) p.Box(new Vector3(0.05f, 2.2f, 0.05f), hop + new Vector3(x, 1.1f, -0.45f), IndMarsSteel);
            p.Box(new Vector3(1.05f, 0.05f, 1.0f), hop + new Vector3(0, 2.15f, -0.05f), s.Shell, new Vector3(-12, 0, 0));
        }
        // the hydraulic press: its bed, four guide columns, the crosshead, the cylinder on top, the platen; the power pack south of it
        var press = new Vector3(hop.X + 1.0f, deck, lineZ);
        p.Box(new Vector3(0.75f, 0.35f, 0.7f), press + new Vector3(0, 0.17f, 0), s.Machine);
        foreach (float x in new[] { -0.28f, 0.28f })
            foreach (float z in new[] { -0.25f, 0.25f })
                p.Cyl(0.04f, 1.25f, press + new Vector3(x, 0.35f + 0.62f, z), s.Steel, 8);
        p.Box(new Vector3(0.78f, 0.2f, 0.7f), press + new Vector3(0, 1.65f, 0), c.Tier >= 2 ? IndMarsSteel : s.Machine);
        p.Cyl(0.16f, 0.5f, press + new Vector3(0, 1.98f, 0), s.Shell, 14);
        p.Box(new Vector3(0.6f, 0.08f, 0.55f), press + new Vector3(0, 0.9f, 0), s.Dark);   // the platen
        p.Box(new Vector3(0.62f, 0.06f, 0.57f), press + new Vector3(0, 1.0f, 0), c.Accent);
        p.Strut(hop + new Vector3(0, 0.5f, 0), press + new Vector3(-0.38f, 0.55f, 0), 0.06f, s.Steel);   // the feed screw
        var pack = new Vector3(press.X, deck, d / 2 - 0.42f);
        IndCabinet(p, pack, new Vector3(0.7f, 0.75f, 0.5f), s.Shell, c.Accent);
        c.Beacon(pack + new Vector3(0.22f, 0.87f, 0.1f));
        p.Strut(pack + new Vector3(-0.1f, 0.6f, -0.25f), press + new Vector3(-0.1f, 1.6f, 0.36f), 0.03f, s.Dark);   // the hydraulic hose
        // the rollers from the press to the kiln, green bricks on them
        float kx0 = press.X + 0.65f, kx1 = w / 2 - 0.12f;
        for (float x = press.X + 0.42f; x < kx0 + 0.01f; x += 0.12f) p.Cyl(0.035f, 0.5f, new Vector3(x, deck + 0.42f, lineZ), s.Steel, 8, Vector3.Back);
        p.Box(new Vector3(0.22f, 0.1f, 0.12f), new Vector3(press.X + 0.5f, deck + 0.5f, lineZ), IndGreenBrick);
        // the kiln tunnel (T1 gold foil, T2+ a Mars brick jacket), its magnetron box(es) on top, the waveguide down; its mouth at the east end glows working
        var kiln = new Vector3((kx0 + kx1) / 2, deck, lineZ);
        float kl = kx1 - kx0, kh = 0.95f, kd = 0.95f;
        var jacket = c.Tier >= 2 ? IndBrick : s.Gold;
        p.Box(new Vector3(kl, kh, kd), kiln + new Vector3(0, kh / 2, 0), jacket);
        if (c.Tier >= 2)
            for (int i = 1; i < 5; i++) p.Box(new Vector3(kl + 0.01f, 0.025f, kd + 0.01f), kiln + new Vector3(0, kh * i / 5, 0), IndBrick.Darkened(0.25f));
        else
            for (int i = 1; i < 4; i++) p.Box(new Vector3(0.025f, kh - 0.06f, kd + 0.01f), kiln + new Vector3(-kl / 2 + kl * i / 4, kh / 2, 0), s.GoldDark);
        p.Box(new Vector3(kl + 0.04f, 0.06f, kd + 0.04f), kiln + new Vector3(0, kh + 0.03f, 0), s.Dark);
        foreach (float f in c.Tier >= 3 ? new[] { -0.22f, 0.22f } : new[] { 0f })
        {
            var mag = kiln + new Vector3(f * kl, kh + 0.06f, -0.12f);
            p.Box(new Vector3(0.34f, 0.3f, 0.34f), mag + new Vector3(0, 0.15f, 0), s.Shell);
            for (int i = 0; i < 4; i++) p.Box(new Vector3(0.025f, 0.22f, 0.3f), mag + new Vector3(-0.12f + i * 0.08f, 0.42f, 0), s.Fin);
            p.Box(new Vector3(0.1f, 0.12f, 0.24f), mag + new Vector3(0, 0.06f, 0.26f), s.Steel);   // the waveguide
        }
        p.Box(new Vector3(0.05f, kh * 0.55f, kd * 0.6f), new Vector3(kx1 + 0.01f, deck + kh * 0.35f, lineZ), s.Dark);   // the mouth
        if (c.Working)
        {
            g.Box(new Vector3(0.03f, kh * 0.45f, kd * 0.5f), new Vector3(kx1 + 0.045f, deck + kh * 0.33f, lineZ), IndHot);
            g.Box(new Vector3(kl * 0.25f, 0.08f, 0.02f), kiln + new Vector3(0, kh * 0.45f, kd / 2 + 0.015f), IndHot);   // the viewport slot on the south face
        }
        else p.Box(new Vector3(kl * 0.25f, 0.08f, 0.02f), kiln + new Vector3(0, kh * 0.45f, kd / 2 + 0.01f), s.Dark);
        // sintered bricks stacked on pallet(s) south-east
        foreach (float ox in c.Tier >= 3 ? new[] { -0.55f, 0.5f } : new[] { 0.5f })
        {
            var pal = new Vector3(ox + 0.3f, deck, d / 2 - 0.45f);
            p.Box(new Vector3(0.8f, 0.1f, 0.6f), pal + new Vector3(0, 0.05f, 0), IndMarsSteel);
            for (int layer = 0; layer < 4; layer++)
                for (int i = 0; i < 3; i++)
                    p.Box(layer % 2 == 0 ? new Vector3(0.24f, 0.11f, 0.52f) : new Vector3(0.72f, 0.11f, 0.16f),
                        pal + (layer % 2 == 0 ? new Vector3(-0.26f + i * 0.26f, 0.16f + layer * 0.115f, 0) : new Vector3(0, 0.16f + layer * 0.115f, -0.18f + i * 0.18f)),
                        (layer + i) % 2 == 0 ? IndBrick : IndBrick.Lightened(0.08f));
        }
    }

    // ---- the polymer plant and the polymer works --------------------------------------------------------------------------------------------------

    private static void LoopReactor(IndCtx c, Vector3 foot, float span, float h, float r)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        var a = foot + new Vector3(-span / 2, 0.25f, 0);
        var b = foot + new Vector3(span / 2, 0.25f, 0);
        p.Strut(a, a + new Vector3(0, h, 0), r, s.Shell);
        p.Strut(b, b + new Vector3(0, h, 0), r, s.Shell);
        p.Strut(a + new Vector3(0, h, 0), b + new Vector3(0, h, 0), r, s.Shell);
        p.Strut(a, b, r, s.Shell);
        foreach (var leg in new[] { a, b })
        {
            p.Ball(r, leg, s.Shell);
            p.Ball(r, leg + new Vector3(0, h, 0), s.Shell);
            for (int i = 1; i < 4; i++) p.Cyl(r * 1.25f, 0.05f, leg + new Vector3(0, h * i / 4, 0), c.Accent, 12);   // the cooling jackets
            var glass = leg + new Vector3(0, h * 0.62f, r * 1.05f);
            p.Box(new Vector3(r * 1.1f, r * 1.1f, 0.04f), glass, s.Dark);
            if (c.Working) g.Box(new Vector3(r * 0.8f, r * 0.8f, 0.02f), glass + new Vector3(0, 0, 0.03f), IndArc);
        }
        p.Cyl(r * 1.6f, r * 2.2f, foot + new Vector3(0, 0.25f, r * 2f), s.Machine, 12, Vector3.Back);   // the pump
        foreach (float x in new[] { -span / 2, span / 2 }) p.Box(new Vector3(0.08f, 0.25f, 0.08f), foot + new Vector3(x, 0.12f, 0), s.Dark);
    }

    private static float PelletSilo(AirParts p, Vector3 foot, float r, float h, Color band)
    {
        var s = ViewStyle.AirLook;
        float legs = r * 1.4f;
        foreach (var (x, z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            p.Box(new Vector3(0.05f, legs + r * 0.4f, 0.05f), foot + new Vector3(x * r * 0.7f, (legs + r * 0.4f) / 2, z * r * 0.7f), s.Dark);
        p.Cyl(r * 0.2f, r * 0.9f, foot + new Vector3(0, legs, 0), IndPellet, 14, top: 5f);   // the cone, point down
        p.Cyl(r, h, foot + new Vector3(0, legs + r * 0.45f + h / 2, 0), IndPellet, 16);
        p.Cyl(r * 1.0f, r * 0.3f, foot + new Vector3(0, legs + r * 0.45f + h + r * 0.15f, 0), IndPellet, 16, top: 0.3f);
        p.Cyl(r + 0.012f, 0.1f, foot + new Vector3(0, legs + r * 0.45f + h * 0.7f, 0), band, 16);
        p.Box(new Vector3(0.12f, 0.1f, 0.12f), foot + new Vector3(0, legs - r * 0.15f, 0), s.Machine);
        return foot.Y + legs + r * 0.45f + h + r * 0.3f;
    }

    private static void PolymerLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d);
        // the CO2 intake: the dust filter and the compressor, north-west
        var intake = new Vector3(-w / 2 + 0.45f, deck, -d / 2 + 0.4f);
        p.Box(new Vector3(0.6f, 0.75f, 0.45f), intake + new Vector3(0, 0.37f, 0), s.Filter);
        for (int i = 0; i < 5; i++) p.Box(new Vector3(0.02f, 0.65f, 0.47f), intake + new Vector3(-0.24f + i * 0.12f, 0.37f, 0), s.Seam);
        p.Cyl(0.16f, 0.4f, intake + new Vector3(0.55f, 0.2f, 0), s.Machine, 12, Vector3.Right);
        // the electrolyser cabinet south-west, its fins, the lamp
        var cab = new Vector3(-w / 2 + 0.55f, deck, d / 2 - 0.5f);
        IndCabinet(p, cab, new Vector3(0.85f, 1.0f, 0.65f), s.Shell, c.Accent);
        for (int i = 0; i < 5; i++) p.Box(new Vector3(0.025f, 0.7f, 0.08f), cab + new Vector3(-0.32f + i * 0.16f, 0.5f, -0.36f), s.Fin);
        c.Beacon(cab + new Vector3(0.3f, 1.12f, 0.2f));
        // the methanol column (slim, tall) and the MTO reactor (fat, its hot window), north-east
        var meoh = new Vector3(0.15f, deck, -d / 2 + 0.45f);
        float mtop = IndColumn(p, meoh, 0.2f, 2.1f, s.Steel, c.Accent, 3);
        var mto = new Vector3(w / 2 - 0.5f, deck, -d / 2 + 0.55f);
        IndColumn(p, mto, 0.32f, 1.2f, c.Tier >= 2 ? IndRefractory : s.Gold, s.Dark, 2);
        var mwin = mto + new Vector3(0, 0.6f, 0.325f);
        p.Box(new Vector3(0.22f, 0.25f, 0.04f), mwin, s.Dark);
        if (c.Working) g.Box(new Vector3(0.16f, 0.18f, 0.02f), mwin + new Vector3(0, 0, 0.03f), IndHot);
        p.Strut(new Vector3(meoh.X, mtop - 0.1f, meoh.Z), mto + new Vector3(-0.1f, 1.45f, 0), 0.04f, s.Steel);
        p.Strut(intake + new Vector3(0.75f, 0.2f, 0), meoh + new Vector3(-0.2f, 0.4f, 0), 0.05f, s.Steel);
        // the loop reactor, middle south; the pellet silo(s) south-east; the O2 bottle beside the methanol column
        LoopReactor(c, new Vector3(0.05f, deck, 0.3f), 0.55f, 1.35f, 0.07f);
        if (c.Tier >= 3)
        {
            PelletSilo(p, new Vector3(w / 2 - 0.35f, deck, 0.05f), 0.22f, 0.7f, c.Accent);
            PelletSilo(p, new Vector3(w / 2 - 0.35f, deck, d / 2 - 0.35f), 0.22f, 0.7f, c.Accent);
        }
        else PelletSilo(p, new Vector3(w / 2 - 0.4f, deck, d / 2 - 0.5f), 0.3f, 0.8f, c.Accent);
        p.Bottle(0.13f, 0.75f, new Vector3(-0.35f, deck, -d / 2 + 0.3f), s.Shell, s.OxygenBand);
        if (c.Tier >= 2)   // a Mars-steel access platform at the column's middle
        {
            IndPlatform(p, new Vector3(meoh.X, deck, meoh.Z + 0.05f), 0.38f, deck + 1.2f, IndMarsSteel);
            IndLadder(p, new Vector3(meoh.X + 0.05f, deck, meoh.Z + 0.45f), 1.2f, IndMarsSteel);
        }
    }

    private static void PolymerWorksLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.15f);
        // the electrolyser hall, north-west: quilted, seams, the band, a roll-up door on its south face
        var hall = new Vector3(-w / 2 + 0.25f + 1.3f, deck, -d / 2 + 0.25f + 1.0f);
        var hs = new Vector3(2.6f, 1.9f, 2.0f);
        p.Box(hs, hall + new Vector3(0, hs.Y / 2, 0), s.Shell);
        for (int i = 1; i < 5; i++) p.Box(new Vector3(0.03f, hs.Y - 0.1f, hs.Z + 0.02f), hall + new Vector3(-hs.X / 2 + hs.X * i / 5, hs.Y / 2, 0), s.Seam);
        p.Box(new Vector3(hs.X + 0.02f, 0.12f, hs.Z + 0.02f), hall + new Vector3(0, hs.Y * 0.72f, 0), c.Accent);
        p.Box(new Vector3(0.9f, 1.2f, 0.03f), hall + new Vector3(0.4f, 0.6f, hs.Z / 2 + 0.01f), s.Machine);
        for (int i = 0; i < 6; i++) p.Box(new Vector3(0.05f, 0.35f, hs.Z - 0.3f), hall + new Vector3(-hs.X / 2 + 0.3f + i * 0.4f, hs.Y + 0.17f, 0), s.Fin);   // the roof coolers
        c.Beacon(hall + new Vector3(-hs.X / 2 + 0.3f, hs.Y + 0.12f, hs.Z / 2 - 0.15f), 0.14f);
        // the CO2 intake filter bank along the west edge, south of the hall
        var fil = new Vector3(-w / 2 + 0.45f, deck, d / 2 - 1.2f);
        p.Box(new Vector3(0.6f, 1.0f, 1.4f), fil + new Vector3(0, 0.5f, 0), s.Filter);
        for (int i = 0; i < 6; i++) p.Box(new Vector3(0.62f, 0.9f, 0.02f), fil + new Vector3(0, 0.5f, -0.6f + i * 0.24f), s.Seam);
        // the two columns (methanol, olefin), tall, with platforms and ladders; the hot MTO reactor beside them
        var colA = new Vector3(0.6f, deck, -d / 2 + 0.7f);
        var colB = new Vector3(1.55f, deck, -d / 2 + 0.7f);
        float topA = IndColumn(p, colA, 0.36f, 4.2f, s.Steel, c.Accent, 4);
        IndColumn(p, colB, 0.3f, 3.6f, s.Steel, c.Accent, 3);
        IndPlatform(p, new Vector3(colA.X, deck, colA.Z), 0.55f, deck + 2.2f, c.Tier >= 2 ? IndMarsSteel : s.Dark);
        if (c.Tier >= 3) IndPlatform(p, new Vector3(colB.X, deck, colB.Z), 0.5f, deck + 3.2f, IndMarsSteel);
        IndLadder(p, new Vector3(colA.X, deck, colA.Z + 0.6f), 2.2f, IndMarsSteel);
        var mto = new Vector3(w / 2 - 0.65f, deck, -d / 2 + 0.75f);
        IndColumn(p, mto, 0.5f, 1.8f, IndRefractory, s.Dark, 2);
        var mwin = mto + new Vector3(0, 0.8f, 0.505f);
        p.Box(new Vector3(0.3f, 0.35f, 0.04f), mwin, s.Dark);
        if (c.Working) g.Box(new Vector3(0.22f, 0.26f, 0.02f), mwin + new Vector3(0, 0, 0.03f), IndHot);
        // the pipe rack from the hall to the columns and the reactor
        float py = deck + 2.6f;
        p.Box(new Vector3(w / 2 - 0.4f - (hall.X + hs.X / 2), 0.1f, 0.1f), new Vector3((hall.X + hs.X / 2 + w / 2 - 0.4f) / 2, py, -0.1f), s.Steel);
        foreach (float x in new[] { hall.X + hs.X / 2 + 0.2f, w / 2 - 0.5f }) p.Box(new Vector3(0.1f, py - deck, 0.1f), new Vector3(x, deck + (py - deck) / 2, -0.1f), s.Dark);
        p.Strut(new Vector3(colA.X, topA - 0.3f, colA.Z), new Vector3(colB.X, deck + 3.5f, colB.Z), 0.06f, s.Steel);
        // the big loop reactor, middle south; the silos along the south-east; the O2 store
        LoopReactor(c, new Vector3(-0.2f, deck, 0.9f), 1.0f, 2.4f, 0.13f);
        int silos = c.Tier >= 3 ? 3 : 2;
        for (int i = 0; i < silos; i++) PelletSilo(p, new Vector3(w / 2 - 0.6f - i * 0.95f, deck, d / 2 - 0.65f), 0.38f, 1.4f, c.Accent);
        p.Bottle(0.32f, 1.5f, new Vector3(w / 2 - 0.5f, deck, 0.5f), s.Shell, s.OxygenBand);
    }

    // ---- the supply works -------------------------------------------------------------------------------------------------------------------------

    private static void SupplyWorksLook(IndCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        float deck = p.Skid(w, d);
        // the washer(s): a white cabinet with a round door on its south face; the door's glass glows working
        foreach (float wx in c.Tier >= 3 ? new[] { -w / 2 + 0.38f, -w / 2 + 0.98f } : new[] { -w / 2 + 0.5f })
        {
            var wash = new Vector3(wx, deck, -0.25f);
            float ww = c.Tier >= 3 ? 0.56f : 0.75f;
            p.Box(new Vector3(ww, 0.85f, 0.7f), wash + new Vector3(0, 0.42f, 0), s.Shell);
            p.Box(new Vector3(ww * 0.8f, 0.08f, 0.02f), wash + new Vector3(0, 0.77f, 0.36f), s.Dark);
            p.Cyl(ww * 0.32f, 0.05f, wash + new Vector3(0, 0.42f, 0.36f), s.Steel, 18, Vector3.Back);
            p.Cyl(ww * 0.24f, 0.06f, wash + new Vector3(0, 0.42f, 0.365f), s.Dark, 18, Vector3.Back);
            if (c.Working) g.Cyl(ww * 0.22f, 0.02f, wash + new Vector3(0, 0.42f, 0.4f), IndArc, 16, Vector3.Back);
        }
        // the heat-melt compactor (TCPS): its press box with the ram cylinder on top, the tiles out on a tray to the south
        var tcps = new Vector3(c.Tier >= 3 ? 0.2f : -0.05f, deck, -0.3f);
        IndCabinet(p, tcps, new Vector3(0.7f, 0.85f, 0.7f), s.Machine, c.Accent);
        p.Cyl(0.13f, 0.45f, tcps + new Vector3(0, 1.07f, 0), s.Steel, 12);
        p.Box(new Vector3(0.5f, 0.1f, 0.5f), tcps + new Vector3(0, 0.9f, 0), s.Dark);
        var heat = tcps + new Vector3(0, 0.25f, 0.355f);
        p.Box(new Vector3(0.5f, 0.06f, 0.02f), heat, s.Dark);
        if (c.Working) g.Box(new Vector3(0.46f, 0.05f, 0.02f), heat + new Vector3(0, 0, 0.02f), IndHot);
        var tray = new Vector3(tcps.X, deck, d / 2 - 0.35f);
        p.Box(new Vector3(0.6f, 0.06f, 0.42f), tray + new Vector3(0, 0.03f, 0), s.Dark);
        for (int i = 0; i < 4; i++) p.Box(new Vector3(0.24f, 0.04f, 0.24f), tray + new Vector3(i < 2 ? -0.14f : 0.14f, 0.08f + (i % 2) * 0.045f, 0), IndTile);
        // the blown-film line at the east end: the extruder with its little hopper, the die (its heater band glows working), the upright film bubble
        // in its tower, the nip rolls on top, the film back down to the wind-up roll
        var die = new Vector3(w / 2 - 0.5f, deck, -0.2f);
        p.Cyl(0.07f, 0.7f, die + new Vector3(-0.4f, 0.35f, 0), s.Steel, 10, Vector3.Right);
        p.Cyl(0.08f, 0.2f, die + new Vector3(-0.6f, 0.53f, 0), s.Shell, 10, top: 1.8f);
        p.Box(new Vector3(0.2f, 0.25f, 0.2f), die + new Vector3(-0.78f, 0.25f, 0), s.Machine);   // the drive
        p.Cyl(0.15f, 0.2f, die + new Vector3(0, 0.3f, 0), s.Dark, 14);
        p.Cyl(0.16f, 0.05f, die + new Vector3(0, 0.36f, 0), s.Dark, 14);
        if (c.Working) g.Cyl(0.165f, 0.04f, die + new Vector3(0, 0.36f, 0), IndHot, 14);
        p.Cyl(0.15f, 0.2f, die + new Vector3(0, 0.5f, 0), IndFilm, 14, top: 1.4f);
        p.Cyl(0.21f, 1.0f, die + new Vector3(0, 1.1f, 0), IndFilm, 16);
        p.Cyl(0.21f, 0.3f, die + new Vector3(0, 1.75f, 0), IndFilm, 16, top: 0.25f);   // the bubble collapsing to the nip
        var tower = c.Tier >= 2 ? IndMarsSteel : s.Dark;
        float ty = 2.05f;
        foreach (float x in new[] { -0.28f, 0.28f })
            foreach (float z in new[] { -0.28f, 0.28f })
                p.Box(new Vector3(0.04f, ty, 0.04f), die + new Vector3(x, ty / 2, z), tower);
        p.Box(new Vector3(0.6f, 0.04f, 0.6f), die + new Vector3(0, ty, 0), tower);
        foreach (float z in new[] { -0.05f, 0.05f }) p.Cyl(0.05f, 0.5f, die + new Vector3(0, ty - 0.12f, z), s.Steel, 10, Vector3.Right);
        p.Box(new Vector3(0.42f, ty - 0.6f, 0.01f), die + new Vector3(0, (ty - 0.1f + 0.5f) / 2, 0.24f), IndFilm);   // the lay-flat film coming down
        p.Cyl(0.11f, 0.45f, die + new Vector3(0, 0.33f, 0.5f), IndFilm, 14, Vector3.Right);   // the wind-up roll
        foreach (float x in new[] { -0.26f, 0.26f }) p.Box(new Vector3(0.04f, 0.3f, 0.04f), die + new Vector3(x, 0.15f, 0.5f), s.Dark);
        // the beacon on the compactor; finished bales of supplies, south-west
        c.Beacon(tcps + new Vector3(-0.25f, 0.97f, 0.25f));
        var bale = new Vector3(-w / 2 + 0.45f, deck, d / 2 - 0.3f);
        p.Box(new Vector3(0.4f, 0.3f, 0.35f), bale + new Vector3(0, 0.15f, 0), c.Accent);
        p.Box(new Vector3(0.35f, 0.25f, 0.3f), bale + new Vector3(0.38f, 0.12f, 0), c.Accent.Lightened(0.15f));
        p.Box(new Vector3(0.3f, 0.22f, 0.3f), bale + new Vector3(0.02f, 0.41f, 0), c.Accent.Darkened(0.1f));
    }
}
