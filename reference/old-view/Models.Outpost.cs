namespace MarsColony.Game.View;

/// The last grey boxes (asset pass 12, Ivo 2026-12-07: one proper model per building, tier by tier).
public static partial class Models
{
    public enum OutpostForm { Turbine, Shelter, Mast }

    private static readonly Color OutBlade = new(0.93f, 0.93f, 0.91f), OutCage = new(0.36f, 0.34f, 0.32f), OutRegolith = new(0.62f, 0.36f, 0.22f),
        OutRegolithDark = new(0.50f, 0.29f, 0.18f), OutSandbag = new(0.78f, 0.70f, 0.56f), OutVestibule = new(0.88f, 0.87f, 0.83f), OutOrange = new(0.93f, 0.48f, 0.14f),
        OutWarm = new(1.0f, 0.80f, 0.45f), OutBeacon = new(1.0f, 0.15f, 0.10f);

    public static OutpostForm? OutpostFormOf(string kind) => KindLook.Model(kind) switch
    {
        "turbine" => OutpostForm.Turbine,
        "bunker" => OutpostForm.Shelter,
        "dish_mast" => OutpostForm.Mast,
        _ => null,
    };

    public static bool IsOutpost(string kind) => OutpostFormOf(kind) != null;

    /// One outpost look at one footprint and tier: its body, its lamp in each state, and the turbine's rotor (spun by the view).
    public sealed class OutpostSet
    {
        private ArrayMesh? _body, _rotor;
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[4];
        public OutpostForm Form { get; internal set; }
        internal float W, D, RotorR, HubM;
        internal int Tier;

        public ArrayMesh Body => _body ??= BakeOutpost(this, -1);
        public ArrayMesh Lamp(int state) => _lamps[state = Math.Clamp(state, 0, 3)] ??= BakeOutpost(this, state);
        public ArrayMesh Rotor => _rotor ??= TurbineRotor(this);

        public Vector3 Hub => new(0, TurbineHubY(RotorR, HubM), 0.62f * Mathf.Max(1f, RotorR / 5f));
    }

    private static readonly Dictionary<(OutpostForm, float, float, int, float, float), OutpostSet> OutpostSets = new();

    public static OutpostSet Outpost(string kind, float w, float d, int tier)
    {
        var form = OutpostFormOf(kind) ?? OutpostForm.Mast;
        tier = Math.Clamp(Math.Max(tier, KindLook.LookTier(kind)), 1, 3);
        float rotor = form == OutpostForm.Turbine ? KindLook.RotorRadiusM(kind) ?? Mathf.Min(w / 2, 3f) : 0f;
        float hub = form == OutpostForm.Turbine ? KindLook.HubHeightM(kind) ?? 0f : 0f;   // wind tiers: the sim's hub height; none: just over the blade tips
        if (!OutpostSets.TryGetValue((form, w, d, tier, rotor, hub), out var set))
            OutpostSets[(form, w, d, tier, rotor, hub)] = set = new OutpostSet { Form = form, W = w, D = d, Tier = tier, RotorR = rotor, HubM = hub };
        return set;
    }

    private static Model OutpostModel(string kind, float w, float d, int tier)
    {
        var set = Outpost(kind, w, d, tier);
        var m = new Model();
        m.AddKitMesh(set.Body, ViewStyle.KindColour(kind), body: true);
        if (set.Form == OutpostForm.Turbine)
        {
            m.AddKitMesh(set.Rotor, ViewStyle.KindColour(kind), body: true);   // the rotor: its own node, turned by the view (SiteView spins it)
            m.KitNode(1).Position = set.Hub;
        }
        return m;
    }

    public static int OutpostLampState(OutpostForm form, bool failed, bool enabled, bool running, bool shed, int bunkerLook)
    {
        if (form == OutpostForm.Shelter) return failed ? 2 : bunkerLook switch { 1 => 1, 3 => 3, _ => 0 };
        return AirLampState(failed, enabled, running, shed);
    }

    private sealed record OutCtx(AirParts P, AirParts G, float W, float D, int Tier, float RotorR, float HubM, int State)
    {
        public bool Working => State == 1;

        public Color LampColour(OutpostForm form) => form == OutpostForm.Shelter
            ? State switch { 2 => ViewStyle.AirLook.Lamp[2], 3 => ViewStyle.AirLook.Lamp[0], _ => ViewStyle.AirLook.Lamp[1] }
            : ViewStyle.AirLook.Lamp[Math.Clamp(State, 0, 2)];

        public void Beacon(Vector3 at, Color colour, float size = 0.1f)
        {
            P.Box(new Vector3(size * 1.4f, size * 0.4f, size * 1.4f), at - new Vector3(0, size * 0.65f, 0), ViewStyle.AirLook.Dark);
            G.Box(new Vector3(size, size, size), at, colour);
        }
    }

    private static ArrayMesh BakeOutpost(OutpostSet set, int state)
    {
        var p = new AirParts();
        var g = new AirParts();
        var c = new OutCtx(p, g, set.W, set.D, set.Tier, set.RotorR, set.HubM, state);
        switch (set.Form)
        {
            case OutpostForm.Turbine: TurbineLook(c); break;
            case OutpostForm.Shelter: ShelterLook(c); break;
            default: MastLook(c); break;
        }
        // every look puts its status lamp in g, so a lamp bake is never empty
        return MeshMerge.Build((state < 0 ? p : g).Parts, groundShade: state < 0 && ViewStyle.WorldTextures);
    }

    // ---- the wind turbine -------------------------------------------------------------------------------------------------------------------------

    private static float TurbineHubY(float r, float hubM = 0) => Mathf.Max(r + 0.45f, hubM);

    private static void TurbineLook(OutCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D, r = c.RotorR, hubY = TurbineHubY(r, c.HubM);
        var lamp = c.LampColour(OutpostForm.Turbine);
        float girth = Mathf.Max(1f, hubY / 12f);   // wind tiers: a 20 to 50 m tower is thicker than the old 3 m unit's
        bool lattice = c.Tier >= 2;
        // the tower: T1 a tapered tube on its hinge plate (tilt-up), guyed; T2+ a three-legged Mars-steel lattice on a brick footing
        if (!lattice)
        {
            p.Box(new Vector3(0.9f, 0.12f, 0.9f), new Vector3(0, 0.06f, 0), s.Skid);   // the hinge plate
            p.Box(new Vector3(0.1f, 0.3f, 0.36f), new Vector3(0, 0.27f, 0), s.Dark);    // the hinge
            p.Cyl(0.17f * girth, hubY - 0.3f, new Vector3(0, 0.12f + (hubY - 0.3f) / 2, 0), s.Shell, 12, top: 0.6f);
            // the gin pole, left standing out from the hinge along the ground, and its line to the tower's top
            var gin = new Vector3(-2.0f, 0.25f, 0);
            p.Strut(new Vector3(0, 0.3f, 0), gin, 0.05f, s.Steel);
            p.Strut(gin, new Vector3(0, hubY - 0.5f, 0), 0.012f, s.Dark);
            // four guy wires from two-thirds up to anchors at the footprint's corners
            foreach (var (ax, az) in new[] { (-w / 2 + 0.3f, -d / 2 + 0.2f), (w / 2 - 0.3f, -d / 2 + 0.2f), (-w / 2 + 0.3f, d / 2 - 0.2f), (w / 2 - 0.3f, d / 2 - 0.2f) })
            {
                p.Strut(new Vector3(0, hubY * 0.66f, 0), new Vector3(ax, 0.1f, az), 0.012f, s.Dark);
                p.Box(new Vector3(0.22f, 0.12f, 0.22f), new Vector3(ax, 0.06f, az), s.Dark);
            }
        }
        else
        {
            p.Box(new Vector3(1.5f * girth, 0.22f, 1.5f * girth), new Vector3(0, 0.11f, 0), IndBrick);   // the brick footing
            float baseR = 0.62f * girth, topR = 0.2f * Mathf.Sqrt(girth), top = hubY - 0.35f;
            var feet = new Vector3[3];
            var heads = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.DegToRad(90 + i * 120);
                feet[i] = new Vector3(Mathf.Cos(a) * baseR, 0.22f, -Mathf.Sin(a) * baseR);
                heads[i] = new Vector3(Mathf.Cos(a) * topR, top, -Mathf.Sin(a) * topR);
                p.Strut(feet[i], heads[i], 0.045f * Mathf.Sqrt(girth), IndMarsSteel);
            }
            // the zigzag bracing between the legs, in four bays
            for (int b = 0; b < 4; b++)
                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3;
                    var a0 = feet[i].Lerp(heads[i], b / 4f);
                    var a1 = feet[j].Lerp(heads[j], (b + 1) / 4f);
                    p.Strut(a0, a1, 0.018f, IndMarsSteel);
                    p.Strut(a0, feet[j].Lerp(heads[j], b / 4f), 0.018f, IndMarsSteel);
                }
            p.Cyl(0.24f, 0.12f, new Vector3(0, top, 0), IndMarsSteel, 12);   // the head plate the yaw bearing sits on
        }
        // the nacelle: the yaw bearing, a short body back to the north, the direct-drive ring generator just behind the hub
        float n = Mathf.Max(1f, r / 5f);   // wind tiers: a 20 to 44 m rotor turns a bigger generator
        p.Cyl(0.16f * n, 0.35f * n, new Vector3(0, hubY - 0.22f * n, 0.05f * n), s.Dark, 12);
        p.Box(new Vector3(0.36f, 0.34f, 0.9f) * n, new Vector3(0, hubY, -0.05f * n), s.Shell);
        p.Cyl(0.46f * n, 0.32f * n, new Vector3(0, hubY, 0.36f * n), s.Shell, 24, Vector3.Back);   // the ring generator: a big flat drum
        p.Cyl(0.47f * n, 0.05f * n, new Vector3(0, hubY, 0.36f * n), OutOrange, 24, Vector3.Back);   // its band
        foreach (float x in new[] { -0.19f, 0.19f })
            p.Box(new Vector3(0.02f, 0.2f, 0.5f) * n, new Vector3(x * n, hubY + 0.06f * n, -0.2f * n), s.Fin);   // the cooling fins down its sides
        // the cable down the tower to the converter: T1 a white Earth cabinet; T3 a little brick hut
        float cx = w / 2 - 0.75f;
        p.Strut(new Vector3(0.12f, 0.25f, 0.1f), new Vector3(cx - 0.3f, 0.2f, 0.25f), 0.03f, s.Dark);
        if (c.Tier >= 3)
        {
            p.Box(new Vector3(1.1f, 1.15f, 1.1f), new Vector3(cx, 0.575f, 0.1f), IndBrick);
            p.Box(new Vector3(1.25f, 0.1f, 1.25f), new Vector3(cx, 1.2f, 0.1f), IndMarsSteel);
            p.Box(new Vector3(0.5f, 0.8f, 0.04f), new Vector3(cx, 0.45f, 0.66f), s.Dark);   // its door
            c.Beacon(new Vector3(cx + 0.35f, 1.0f, 0.68f), lamp, 0.09f);
        }
        else
        {
            var body = lattice ? IndMarsSteel : s.Shell;
            p.Box(new Vector3(0.7f, 0.9f, 0.5f), new Vector3(cx, 0.45f + 0.06f, 0.2f), body);
            p.Box(new Vector3(0.72f, 0.06f, 0.52f), new Vector3(cx, 0.99f, 0.2f), OutOrange);
            for (int i = 0; i < 4; i++) p.Box(new Vector3(0.5f, 0.03f, 0.02f), new Vector3(cx, 0.35f + i * 0.1f, 0.46f), s.Dark);
            c.Beacon(new Vector3(cx + 0.22f, 0.82f, 0.47f), lamp, 0.08f);
        }
        if (c.Tier >= 3)
        {
            // the met mast at the west end, its cup anemometer and vane; ballast bags round the footing; the aviation lamp on the nacelle
            float mx = -w / 2 + 0.35f;
            p.Cyl(0.04f, 3.0f, new Vector3(mx, 1.5f, 0.4f), s.Steel, 8);
            p.Cyl(0.01f, 0.5f, new Vector3(mx, 3.0f, 0.4f), s.Dark, 6, Vector3.Right);
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                var arm = new Vector3(Mathf.Cos(Mathf.DegToRad(a)), 0, Mathf.Sin(Mathf.DegToRad(a))) * 0.16f;
                p.Strut(new Vector3(mx, 3.08f, 0.4f), new Vector3(mx, 3.08f, 0.4f) + arm, 0.008f, s.Dark);
                p.Ball(0.04f, new Vector3(mx, 3.08f, 0.4f) + arm, s.Shell);
            }
            p.Box(new Vector3(0.22f, 0.12f, 0.02f), new Vector3(mx - 0.2f, 2.95f, 0.4f), OutOrange);   // the vane
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.DegToRad(i * 60 + 30);
                p.Box(new Vector3(0.55f, 0.22f, 0.32f), new Vector3(Mathf.Cos(a) * 0.95f, 0.11f, Mathf.Sin(a) * 0.95f), OutSandbag, new Vector3(0, -i * 60 - 30 + 90, 0));
            }
        }
        // the aviation lamp on the nacelle's tail: a red lamp in every state from T2 (a tall rotor near the landing field)
        if (c.Tier >= 2) c.Beacon(new Vector3(0, hubY + 0.25f, -0.4f), OutBeacon, 0.08f);
    }

    private static ArrayMesh TurbineRotor(OutpostSet set)
    {
        var p = new AirParts();
        var s = ViewStyle.AirLook;
        float r = set.RotorR, n = Mathf.Max(1f, r / 5f), root = 0.32f * n;
        p.Cyl(0.22f * n, 0.22f * n, new Vector3(0, 0, 0.02f * n), s.Shell, 16, Vector3.Back);
        p.Cyl(0.22f * n, 0.32f * n, new Vector3(0, 0, 0.28f * n), s.Shell, 16, Vector3.Back, top: 0.15f);   // the spinner
        for (int i = 0; i < 3; i++)
        {
            float a = Mathf.DegToRad(i * 120f);
            var spin = new Basis(Vector3.Back, a);
            // three sections from root to tip, each narrower: a tapered, slightly twisted blade
            float[] f = { 0f, 0.28f, 0.62f, 1f };
            float[] chord = { 0.42f, 0.34f, 0.22f };
            float[] pitch = { 16f, 10f, 5f };
            float len = r - root;
            for (int k = 0; k < 3; k++)
            {
                float y0 = root + len * f[k], y1 = root + len * f[k + 1];
                var basis = spin * new Basis(Vector3.Up, Mathf.DegToRad(pitch[k])) * Basis.FromScale(new Vector3(chord[k] * n, y1 - y0 + 0.02f, 0.05f * n));
                p.Parts.Add((UnitBox, new Transform3D(basis, spin * new Vector3(0, (y0 + y1) / 2, 0.1f * n)), set.Tier >= 2 && k == 2 ? OutOrange : OutBlade));
            }
            p.Cyl(0.07f * n, root, spin * new Vector3(0, root / 2, 0.1f * n), s.Steel, 8, spin * Vector3.Up);   // the blade root
        }
        return MeshMerge.Build(p.Parts, groundShade: false);
    }

    // ---- the radiation shelter --------------------------------------------------------------------------------------------------------------------

    private static void ShelterLook(OutCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        var lamp = c.LampColour(OutpostForm.Shelter);
        var cage = c.Tier >= 2 ? IndMarsSteel : OutCage;
        bool inUse = c.State is 1 or 3;
        // the apron of spilled regolith, the mound over the pod, and its cap
        Ellipsoid(p, new Vector3(w * 0.52f, 0.2f, d * 0.52f), new Vector3(0, 0, -0.1f), OutRegolith);
        float wall = c.Tier >= 3 ? 1.5f : 1.0f;   // the cage ring's height: two courses, three at T3
        Ellipsoid(p, new Vector3(3.0f, 1.55f + wall * 0.5f, 2.75f), new Vector3(0, 0.1f, -0.4f), OutRegolithDark);
        Ellipsoid(p, new Vector3(2.2f, 0.55f, 2.0f), new Vector3(0, 1.25f + wall * 0.5f, -0.45f), OutRegolith);   // the fresh top dressing
        for (int i = 0; i < 9; i++)   // a scatter of stones on it
        {
            float a = i * 2.4f, rr = 0.6f + (i % 3) * 0.55f;
            Ellipsoid(p, new Vector3(0.16f, 0.1f, 0.13f), new Vector3(Mathf.Sin(a) * rr, 0, Mathf.Cos(a) * rr - 0.45f)
                + new Vector3(0, 0.1f + (1.55f + wall * 0.5f) * Mathf.Sqrt(Mathf.Max(0, 1 - rr * rr / 7.5f)), 0), OutRegolithDark.Darkened(0.25f));
        }
        // the cage ring round the mound: 1 x 1 x 0.5 m gabions of regolith, set in courses on an octagon, the south face left open for the vestibule
        int courses = c.Tier >= 3 ? 3 : 2;
        float ringR = 3.3f;
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.DegToRad(i * 22.5f + 11.25f);
            var at = new Vector3(Mathf.Sin(a) * ringR, 0, Mathf.Cos(a) * ringR * 0.95f - 0.4f);
            if (at.Z > 1.6f && Mathf.Abs(at.X) < 1.3f) continue;   // the vestibule's gap
            float yaw = Mathf.RadToDeg(a);
            for (int k = 0; k < courses; k++)
            {
                float y = 0.25f + k * 0.5f;
                bool brick = c.Tier >= 3 && k == 0;   // T3: a brick-faced lower course
                p.Box(new Vector3(1.24f, 0.48f, 0.96f), at + new Vector3(0, y, 0), brick ? IndBrick : OutRegolith, new Vector3(0, yaw, 0));
                if (brick) continue;
                // the cage's wire: its corner posts and its top rim, so the cells read
                var turn = new Basis(Vector3.Up, a);
                foreach (float sx in new[] { -0.62f, 0f, 0.62f })
                    p.Box(new Vector3(0.05f, 0.5f, 0.05f), at + turn * new Vector3(sx, 0, 0.49f) + new Vector3(0, y, 0), cage, new Vector3(0, yaw, 0));
                p.Box(new Vector3(1.28f, 0.04f, 1.0f), at + new Vector3(0, y + 0.25f, 0), cage, new Vector3(0, yaw, 0));
                p.Box(new Vector3(1.24f, 0.03f, 0.03f), at + turn * new Vector3(0, 0, 0.49f) + new Vector3(0, y, 0), cage, new Vector3(0, yaw, 0));
            }
        }
        // the cage roof's straps over the mound: arcs from the ring up to a crown hoop, in segments that follow the dome
        float domeH = 1.55f + wall * 0.5f, top = 0.1f + domeH;
        var mid = new Vector3(0, 0, -0.4f);
        Vector3 OnDome(float a, float f) => mid + new Vector3(Mathf.Sin(a) * 3.0f * f, 0.1f + domeH * Mathf.Sqrt(Mathf.Max(0, 1 - f * f)) + 0.04f, Mathf.Cos(a) * 2.75f * f);
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.DegToRad(i * 45f + 22.5f);
            if (Mathf.Cos(a) > 0.8f) continue;   // over the vestibule
            for (int k = 0; k < 3; k++) p.Strut(OnDome(a, 0.95f - k * 0.25f), OnDome(a, 0.7f - k * 0.25f), 0.035f, cage);
        }
        for (int i = 0; i < 12; i++)
            p.Strut(OnDome(Mathf.DegToRad(i * 30), 0.45f), OnDome(Mathf.DegToRad(i * 30 + 30), 0.45f), 0.035f, cage);   // the crown hoop
        // the white entry vestibule on the south face: a rounded box out of the mound, its hatch, porthole, stencil band and step
        float vz = 1.4f, vLen = 2.3f, vW = 1.7f, vH = 2.0f;
        var v = new Vector3(0, 0, vz + vLen / 2);
        p.Box(new Vector3(vW, vH - 0.3f, vLen), v + new Vector3(0, (vH - 0.3f) / 2 + 0.05f, 0), OutVestibule);
        p.Cyl(vW / 2, vLen, v + new Vector3(0, vH - 0.3f, 0), OutVestibule, 16, Vector3.Back);   // its rounded top
        foreach (float z in new[] { -0.6f, 0.5f })
            p.Box(new Vector3(vW + 0.05f, 0.08f, 0.1f), v + new Vector3(0, vH - 0.55f, z), s.Seam);   // the panel seams
        p.Box(new Vector3(vW + 0.04f, 0.18f, vLen * 0.5f), v + new Vector3(0, vH * 0.55f, -0.1f), OutOrange);   // the band
        float face = vz + vLen + 0.01f;
        p.Box(new Vector3(0.9f, 1.55f, 0.06f), new Vector3(0, 0.88f, face), s.Machine);     // the hatch
        p.Box(new Vector3(1.0f, 1.65f, 0.03f), new Vector3(0, 0.88f, face - 0.02f), s.Dark);  // its frame
        p.Box(new Vector3(0.06f, 0.36f, 0.06f), new Vector3(0.36f, 0.85f, face + 0.05f), s.Hazard);   // the handle
        p.Cyl(0.15f, 0.04f, new Vector3(0, 1.25f, face + 0.03f), s.Dark, 14, Vector3.Back);   // the porthole's ring
        if (inUse) g.Cyl(0.11f, 0.02f, new Vector3(0, 1.25f, face + 0.06f), OutWarm, 14, Vector3.Back);   // crew inside: the cabin light through it
        else p.Cyl(0.11f, 0.02f, new Vector3(0, 1.25f, face + 0.05f), s.Dark.Lightened(0.2f), 14, Vector3.Back);
        p.Box(new Vector3(1.2f, 0.14f, 0.5f), new Vector3(0, 0.07f, face + 0.28f), s.Skid);   // the step
        c.Beacon(new Vector3(0.62f, 1.82f, face + 0.06f), lamp, 0.1f);
        if (inUse) g.Box(new Vector3(0.5f, 0.06f, 0.12f), new Vector3(0, 1.8f, face + 0.1f), OutWarm);   // the porch lamp over the hatch, on while anyone is in
        // the sandbags at the door (T1), or the sintered brick blast wall south of the hatch with its dogleg (T2+)
        if (c.Tier < 2)
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                    p.Box(new Vector3(0.6f, 0.2f, 0.34f), new Vector3(sx * (1.15f + (k % 2) * 0.1f), 0.1f + k * 0.19f, face - 0.4f + (k == 2 ? 0.1f : 0)), OutSandbag, new Vector3(0, sx * 10 + k * 7, 0));
        else
        {
            float bz = Mathf.Min(face + 1.0f, d / 2 - 0.2f);
            // offset to the west so the hatch and its lamp still show from the camera: the crew step out and turn west round it
            p.Box(new Vector3(1.9f, 1.35f, 0.35f), new Vector3(-1.05f, 0.675f, bz), IndBrick);
            p.Box(new Vector3(0.35f, 1.35f, 0.8f), new Vector3(-1.83f, 0.675f, bz - 0.55f), IndBrick);
            for (int k = 1; k < 5; k++) p.Box(new Vector3(1.92f, 0.02f, 0.37f), new Vector3(-1.05f, k * 0.27f, bz), IndBrick.Darkened(0.25f));
        }
        // the life-support box on the east flank (the pod's O2 and absorber), its radiator and pipe into the mound
        var box = new Vector3(2.75f, 0, 1.25f);
        p.Box(new Vector3(0.9f, 1.0f, 0.7f), box + new Vector3(0, 0.5f, 0), OutVestibule);
        p.Box(new Vector3(0.6f, 0.3f, 0.02f), box + new Vector3(0, 0.7f, 0.36f), s.Dark);
        p.Box(new Vector3(0.06f, 0.8f, 0.9f), box + new Vector3(0.48f, 0.6f, 0), s.Radiator);
        p.Strut(box + new Vector3(-0.45f, 0.4f, -0.1f), new Vector3(1.8f, 0.6f, 0.6f), 0.06f, s.Steel);
        // the mast and little dish on the mound (the shelter's own radio) and its aviation lamp
        var mast = new Vector3(-0.9f, top - 0.3f, -1.2f);
        p.Cyl(0.035f, 1.4f, mast + new Vector3(0, 0.7f, 0), s.Steel, 8);
        p.Cyl(0.06f, 0.08f, mast + new Vector3(0.18f, 0.9f, 0.1f), s.Shell, 14, new Vector3(0.3f, 0.5f, 1f), top: 4f);
        p.Box(new Vector3(0.2f, 0.25f, 0.15f), mast + new Vector3(0, 0.35f, 0.1f), OutVestibule);
        c.Beacon(mast + new Vector3(0, 1.48f, 0), OutBeacon, 0.07f);
    }

    // ---- the comms mast ---------------------------------------------------------------------------------------------------------------------------

    private static void MastLook(OutCtx c)
    {
        var (p, g) = (c.P, c.G);
        var s = ViewStyle.AirLook;
        float w = c.W, d = c.D;
        var lamp = c.LampColour(OutpostForm.Mast);
        float h = 4.0f;
        var mastAt = c.Tier >= 3 ? new Vector3(-w / 2 + 0.35f, 0, -d / 2 + 0.35f) : new Vector3(-0.2f, 0, -0.25f);
        // the mast: T1 a guyed tube on a tripod foot; T2+ a three-legged Mars-steel lattice
        if (c.Tier < 2)
        {
            foreach (float a in new[] { 30f, 150f, 270f })
            {
                var dir = new Vector3(Mathf.Cos(Mathf.DegToRad(a)), 0, Mathf.Sin(Mathf.DegToRad(a)));
                p.Strut(mastAt + new Vector3(0, 0.6f, 0), mastAt + dir * 0.55f, 0.025f, s.Steel);
                p.Strut(mastAt + new Vector3(0, h * 0.7f, 0), mastAt + dir * 0.95f, 0.008f, s.Dark);   // a guy
            }
            p.Cyl(0.05f, h, mastAt + new Vector3(0, h / 2, 0), s.Steel, 10);
        }
        else
        {
            var legs = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                float a = Mathf.DegToRad(90 + i * 120);
                legs[i] = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * 0.22f;
                p.Strut(mastAt + legs[i], mastAt + legs[i] * 0.55f + new Vector3(0, h, 0), 0.025f, IndMarsSteel);
            }
            for (int b = 0; b < 6; b++)
                for (int i = 0; i < 3; i++)
                {
                    int j = (i + 1) % 3;
                    float t0 = b / 6f, t1 = (b + 1) / 6f;
                    Vector3 L(int k, float t) => mastAt + legs[k].Lerp(legs[k] * 0.55f, t) + new Vector3(0, h * t, 0);
                    p.Strut(L(i, t0), L(j, t1), 0.01f, IndMarsSteel);
                }
            p.Box(new Vector3(0.7f, 0.1f, 0.7f), mastAt + new Vector3(0, 0.05f, 0), IndBrick);
        }
        // the UHF quadrifilar helix on top (the orbiter relay): a white cylinder wound with a dark helix
        foreach (float hx in c.Tier >= 3 ? new[] { -0.16f, 0.16f } : new[] { 0f })
        {
            var helix = mastAt + new Vector3(hx, h + 0.3f, 0);
            p.Box(new Vector3(c.Tier >= 3 ? 0.5f : 0.14f, 0.04f, 0.14f), mastAt + new Vector3(0, h + 0.02f, 0), s.Dark);
            p.Cyl(0.07f, 0.5f, helix, s.Shell, 12);
            for (int k = 0; k < 5; k++) p.Cyl(0.075f, 0.025f, helix + new Vector3(0, -0.2f + k * 0.1f, 0), s.Dark, 12);
            p.Dome(0.07f, helix + new Vector3(0, 0.25f, 0), s.Shell);
        }
        c.Beacon(mastAt + new Vector3(0, h + 0.68f, 0), OutBeacon, 0.07f);   // the aviation lamp
        // the X-band link to Earth: T1 the hexagonal high-gain paddle on its two-axis gimbal; T2 a 1.2 m dish; T3 a 1.8 m dish on its own pedestal
        if (c.Tier == 1)
        {
            var gim = mastAt + new Vector3(0, h * 0.72f, 0.1f);
            p.Box(new Vector3(0.12f, 0.18f, 0.12f), gim, s.Dark);
            var face = new Vector3(0, 0.75f, 0.66f).Normalized();   // up to the south sky
            p.Cyl(0.27f, 0.06f, gim + face * 0.16f + new Vector3(0, 0, 0.08f), s.Shell, 6, face);
            p.Cyl(0.28f, 0.02f, gim + face * 0.195f + new Vector3(0, 0, 0.08f), s.GoldDark, 6, face);
        }
        else
        {
            float dishR = c.Tier >= 3 ? 0.9f : 0.6f;
            var face = new Vector3(0, 0.72f, 0.7f).Normalized();
            var at = c.Tier >= 3 ? new Vector3(0.25f, 1.35f, 0.2f) : mastAt + new Vector3(0, h * 0.66f, 0.2f);
            if (c.Tier >= 3)
            {
                // the az-el pedestal: a drum, the yoke and the counterweight
                p.Cyl(0.28f, 0.7f, new Vector3(at.X, 0.35f, at.Z - 0.15f), IndMarsSteel, 14);
                p.Box(new Vector3(0.6f, 0.4f, 0.3f), new Vector3(at.X, 0.9f, at.Z - 0.2f), s.Machine);
                p.Box(new Vector3(0.3f, 0.25f, 0.3f), at - face * 0.55f, s.Dark);
            }
            else p.Box(new Vector3(0.12f, 0.12f, 0.3f), at - face * 0.15f, IndMarsSteel);
            p.Cyl(dishR * 0.18f, dishR * 0.32f, at, s.Radiator, 24, face, top: 5.5f);   // the dish: a shallow bowl, its mouth to the sky
            p.Cyl(dishR * 1.0f, 0.02f, at + face * dishR * 0.16f, s.Seam, 24, face);     // its rim
            // the feed: three legs to the feed horn at the focus (T3 with a subreflector)
            var focus = at + face * dishR * 0.75f;
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                var side = new Basis(face, Mathf.DegToRad(a)) * face.Cross(Vector3.Right).Normalized();
                p.Strut(at + face * dishR * 0.15f + side * dishR * 0.85f, focus, 0.012f, s.Dark);
            }
            p.Cyl(0.05f, 0.14f, focus, s.Dark, 8, face);
            if (c.Tier >= 3) p.Cyl(0.14f, 0.03f, focus + face * 0.08f, s.Shell, 12, face);
        }
        // the radio box with its white radiator and the status lamp, the cable up the mast
        var radio = new Vector3(w / 2 - 0.4f, 0, d / 2 - 0.35f);
        p.Box(new Vector3(0.55f, 0.6f, 0.4f), radio + new Vector3(0, 0.3f, 0), c.Tier >= 2 ? IndMarsSteel : s.Shell);
        p.Box(new Vector3(0.03f, 0.5f, 0.38f), radio + new Vector3(0.3f, 0.32f, 0), s.Radiator);
        p.Box(new Vector3(0.4f, 0.12f, 0.02f), radio + new Vector3(-0.03f, 0.42f, 0.21f), s.Dark);
        c.Beacon(radio + new Vector3(-0.15f, 0.68f, 0.1f), lamp, 0.07f);
        p.Strut(radio + new Vector3(-0.28f, 0.2f, -0.1f), mastAt + new Vector3(0.05f, 0.3f, 0.05f), 0.02f, s.Dark);
        if (c.Working)   // transmitting: a green link LED on the box's face
            g.Box(new Vector3(0.06f, 0.04f, 0.02f), radio + new Vector3(0.12f, 0.42f, 0.22f), ViewStyle.AirLook.Lamp[1]);
    }
}
