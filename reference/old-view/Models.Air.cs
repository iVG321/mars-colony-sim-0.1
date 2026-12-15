namespace MarsColony.Game.View;

/// The air family (asset pass 8, Ivo 2026-12-06: one proper model per building, tier by tier).
public static partial class Models
{
    public enum AirForm { Pilot, Oxygen, OxygenDouble, OxygenWorks, Atmosphere, AtmosphereTwin, GasWorks, AirPlant }

    /// One air look at one footprint: its body and its lamp in each state (baked when first shown).
    public sealed class AirSet
    {
        private ArrayMesh? _body;
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[3];
        internal AirForm Form;
        internal float W, D;

        public ArrayMesh Body => _body ??= BakeAir(Form, W, D);

        public ArrayMesh Lamp(int state) => _lamps[state = Math.Clamp(state, 0, 2)] ??= BakeAirLamp(Form, W, D, state);
    }

    private static readonly Dictionary<(AirForm, float, float), AirSet> AirSets = new();

    public static AirForm? AirFormOf(string kind)
    {
        if (IsIndustry(kind)) return null;   // the smelter's data still names the stack_skid look: it draws as industry (asset pass 11)
        bool tier2 = KindLook.TierBand(kind) is { Length: >= 3 };
        return KindLook.Model(kind) switch
        {
            "pilot_oxygen" => AirForm.Pilot,
            "oxygen_unit" => tier2 ? AirForm.OxygenDouble : AirForm.Oxygen,
            "plain" when KindLook.MakesO2(kind) => tier2 ? AirForm.OxygenDouble : AirForm.Oxygen,
            "stack_skid" => tier2 ? AirForm.AtmosphereTwin : AirForm.Atmosphere,
            "oxygen_works" => AirForm.OxygenWorks,
            "gas_works" => AirForm.GasWorks,
            "air_plant" => AirForm.AirPlant,
            _ => null,
        };
    }

    public static bool IsAir(string kind) => AirFormOf(kind) != null;

    public static AirSet Air(string kind, float w, float d)
    {
        var form = AirFormOf(kind) ?? AirForm.Oxygen;
        if (!AirSets.TryGetValue((form, w, d), out var set)) AirSets[(form, w, d)] = set = new AirSet { Form = form, W = w, D = d };
        return set;
    }

    public static int AirLampState(bool failed, bool enabled, bool running, bool shed) => failed || !enabled ? 2 : running && !shed ? 1 : 0;

    private static Model AirModel(string kind, float w, float d)
    {
        var m = new Model();
        m.AddKitMesh(Air(kind, w, d).Body, ViewStyle.KindColour(kind), body: true);
        return m;
    }

    // ---- parts ----------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<(int, int), CylinderMesh> AirCones = new();
    private static readonly SphereMesh AirBall = new() { Radius = 1f, Height = 2f, RadialSegments = 16, Rings = 8 };
    private static readonly SphereMesh AirDome = new() { Radius = 1f, Height = 1f, RadialSegments = 16, Rings = 4, IsHemisphere = true };

    /// Unit primitives in a parts list: boxes, cylinders and frustums, balls and domes, struts.
    private sealed class AirParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();

        public void Box(Vector3 size, Vector3 at, Color c, Vector3 rotDeg = default) =>
            Parts.Add((UnitBox, new Transform3D(Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)) * Basis.FromScale(size), at), c));

        public void Cyl(float r, float h, Vector3 at, Color c, int seg = 12, Vector3? up = null, float top = 1f)
        {
            int key = (int)Mathf.Round(top * 100);
            if (!AirCones.TryGetValue((seg, key), out var mesh))
                AirCones[(seg, key)] = mesh = new CylinderMesh { TopRadius = top, BottomRadius = 1f, Height = 1f, RadialSegments = seg, Rings = 1 };
            var basis = up is { } u && !u.Normalized().IsEqualApprox(Vector3.Up) ? new Basis(new Quaternion(Vector3.Up, u.Normalized())) : Basis.Identity;
            Parts.Add((mesh, new Transform3D(basis * Basis.FromScale(new Vector3(r, h, r)), at), c));
        }

        public void Ball(float r, Vector3 at, Color c) => Parts.Add((AirBall, new Transform3D(Basis.FromScale(new Vector3(r, r, r)), at), c));

        public void Dome(float r, Vector3 at, Color c) => Parts.Add((AirDome, new Transform3D(Basis.FromScale(new Vector3(r, r, r)), at), c));

        public void Strut(Vector3 a, Vector3 b, float r, Color c) => Cyl(r, a.DistanceTo(b), (a + b) / 2, c, 6, b - a);

        public float Skid(float w, float d, float margin = 0.06f, float plate = 0.12f, float feet = 0.08f)
        {
            var s = ViewStyle.AirLook;
            float pw = w - 2 * margin, pd = d - 2 * margin;
            foreach (float x in new[] { -pw / 2 + 0.12f, pw / 2 - 0.12f })
                foreach (float z in new[] { -pd / 2 + 0.12f, pd / 2 - 0.12f })
                    Cyl(0.06f, feet, new Vector3(x, feet / 2, z), s.Dark, 8);
            Box(new Vector3(pw, plate, pd), new Vector3(0, feet + plate / 2, 0), s.Skid);
            return feet + plate;
        }

        public void Bottle(float r, float h, Vector3 foot, Color body, Color band)
        {
            Cyl(r, h, foot + new Vector3(0, h / 2, 0), body, 16);
            Dome(r, foot + new Vector3(0, h, 0), body);
            Cyl(r + 0.012f, Mathf.Min(0.14f, h * 0.18f), foot + new Vector3(0, h * 0.62f, 0), band, 16);
        }

        public void Stack(float r, Vector3 foot, float topY, Color band)
        {
            var s = ViewStyle.AirLook;
            float h = topY - foot.Y;
            Cyl(r, h, foot + new Vector3(0, h / 2, 0), s.Steel, 8);
            Cyl(r + 0.01f, 0.12f, new Vector3(foot.X, topY - 0.25f, foot.Z), band, 8);
            Cyl(r * 2.2f, 0.05f, new Vector3(foot.X, topY + 0.07f, foot.Z), s.Dark, 10, top: 0.2f);
        }
    }

    // ---- baking ---------------------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeAir(AirForm form, float w, float d)
    {
        var p = new AirParts();
        switch (form)
        {
            case AirForm.Pilot: PilotOxygenLook(p, w, d); break;
            case AirForm.Oxygen: OxygenUnitLook(p, w, d, false); break;
            case AirForm.OxygenDouble: OxygenUnitLook(p, w, d, true); break;
            case AirForm.OxygenWorks: OxygenWorksLook(p, w, d); break;
            case AirForm.Atmosphere: AtmosphereLook(p, w, d, false); break;
            case AirForm.AtmosphereTwin: AtmosphereLook(p, w, d, true); break;
            case AirForm.GasWorks: GasWorksLook(p, w, d); break;
            default: AirPlantLook(p, w, d); break;
        }
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static float HotBox(AirParts p, Vector3 at, float w, float h, float d)
    {
        var s = ViewStyle.AirLook;
        p.Box(new Vector3(w, h, d), at + new Vector3(0, h / 2, 0), s.Gold);
        p.Box(new Vector3(w + 0.03f, 0.04f, d + 0.03f), at + new Vector3(0, h - 0.02f, 0), s.GoldDark);   // the lid's seam
        p.Box(new Vector3(w + 0.03f, 0.04f, d + 0.03f), at + new Vector3(0, 0.02f, 0), s.GoldDark);
        for (int i = 0; i < 3; i++)   // the foil's quilting
            p.Box(new Vector3(0.02f, h - 0.1f, d + 0.01f), at + new Vector3(-w / 2 + w * (i + 1) / 4f, h / 2, 0), s.GoldDark);
        return at.Y + h;
    }

    // ---- the oxygen makers ------------------------------------------------------------------------------------------------------------------------

    // the oxygen unit's plan (2 x 2 m): the hot box north-centre, the cabinet south-west, the bottle(s) south-east, the compressor east, the filter
    // north-east, the stack north-west
    private const float O2BoxW = 0.82f, O2BoxD = 0.62f, O2BoxH = 0.5f, O2Plinth = 0.18f;

    private static void OxygenUnitLook(AirParts p, float w, float d, bool twin)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        // the hot box (two for the double stack, one on the other on a manifold), its plinth and the recuperator fins behind it
        var box = new Vector3(-0.15f, deck, -d / 2 + 0.2f + O2BoxD / 2);
        p.Box(new Vector3(O2BoxW + 0.08f, O2Plinth, O2BoxD + 0.08f), box + new Vector3(0, O2Plinth / 2, 0), s.Shell);
        float top = HotBox(p, box + new Vector3(0, O2Plinth, 0), O2BoxW, O2BoxH, O2BoxD);
        if (twin)
        {
            p.Box(new Vector3(O2BoxW + 0.02f, 0.08f, O2BoxD + 0.02f), new Vector3(box.X, top + 0.04f, box.Z), s.Steel);   // the shared manifold
            top = HotBox(p, new Vector3(box.X, top + 0.08f, box.Z), O2BoxW, O2BoxH, O2BoxD);
        }
        for (int i = 0; i < 6; i++)   // the recuperator's fins on the north face
            p.Box(new Vector3(0.02f, top - deck - O2Plinth - 0.1f, 0.12f), new Vector3(box.X - O2BoxW / 2 + 0.12f + i * (O2BoxW - 0.24f) / 5, deck + O2Plinth + (top - deck - O2Plinth) / 2, box.Z - O2BoxD / 2 - 0.06f), s.Fin);
        // the electronics cabinet, south-west, its vent and the lamp's post on top (the lamp is its own mesh)
        var cab = new Vector3(-w / 2 + 0.42f, deck, d / 2 - 0.36f);
        p.Box(new Vector3(0.62f, 0.78f, 0.46f), cab + new Vector3(0, 0.39f, 0), s.Shell);
        p.Box(new Vector3(0.5f, 0.06f, 0.02f), cab + new Vector3(0, 0.6f, 0.24f), s.Dark);
        p.Box(new Vector3(0.5f, 0.06f, 0.02f), cab + new Vector3(0, 0.5f, 0.24f), s.Dark);
        p.Box(new Vector3(0.16f, 0.1f, 0.02f), cab + new Vector3(0.14f, 0.28f, 0.24f), s.Accent);   // the label plate
        p.Cyl(0.025f, 0.22f, cab + new Vector3(0.2f, 0.89f, -0.12f), s.Dark, 6);
        // the scroll compressor(s) along the east edge, the motor at its south end
        foreach (float zz in twin ? new[] { -0.36f, 0.06f } : new[] { -0.2f })
        {
            var c = new Vector3(w / 2 - 0.3f, deck + 0.24f, zz);
            p.Cyl(0.2f, 0.46f, c, s.Machine, 14, Vector3.Back);
            p.Cyl(0.22f, 0.05f, c + new Vector3(0, 0, -0.2f), s.Dark, 14, Vector3.Back);
            p.Cyl(0.13f, 0.18f, c + new Vector3(0, 0, 0.31f), s.Dark, 10, Vector3.Back);
            p.Strut(c + new Vector3(-0.2f, 0.05f, -0.05f), new Vector3(box.X + O2BoxW / 2, deck + O2Plinth + 0.18f, box.Z), 0.035f, s.Steel);   // CO2 into the stack
        }
        // the dust filter cartridge under its louvred hood, north-east, on the compressor's intake
        var fl = new Vector3(w / 2 - 0.28f, deck, -d / 2 + 0.28f);
        p.Cyl(0.17f, 0.62f, fl + new Vector3(0, 0.31f, 0), s.Filter, 16);
        for (int i = 0; i < 4; i++) p.Cyl(0.18f, 0.03f, fl + new Vector3(0, 0.12f + i * 0.13f, 0), s.Steel, 16);
        p.Cyl(0.24f, 0.16f, fl + new Vector3(0, 0.72f, 0), s.Shell, 16, top: 0.75f);
        p.Cyl(0.26f, 0.03f, fl + new Vector3(0, 0.63f, 0), s.Dark, 16);
        // the O2 bottle(s), south-east, and the line from the stack
        float bx = twin ? 0.22f : 0.38f;
        foreach (float x in twin ? new[] { bx - 0.02f, bx + 0.4f } : new[] { bx })
        {
            p.Bottle(0.17f, 0.82f, new Vector3(x, deck, d / 2 - 0.3f), s.Shell, s.OxygenBand);
            p.Strut(new Vector3(box.X + 0.2f, deck + O2Plinth + 0.1f, box.Z + O2BoxD / 2), new Vector3(x, deck + 0.3f, d / 2 - 0.3f), 0.025f, s.Steel);
        }
        // the CO exhaust stack(s), north-west, red-banded
        p.Stack(0.055f, new Vector3(-w / 2 + 0.2f, deck, -d / 2 + 0.22f), twin ? 2.05f : 1.85f, s.CoBand);
        if (twin) p.Stack(0.045f, new Vector3(-w / 2 + 0.2f, deck, -d / 2 + 0.5f), 1.7f, s.CoBand);
        p.Strut(new Vector3(-w / 2 + 0.2f, deck + 0.3f, -d / 2 + 0.22f), new Vector3(box.X - O2BoxW / 2, deck + O2Plinth + 0.2f, box.Z - 0.1f), 0.03f, s.Steel);
    }

    private static void PilotOxygenLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        var box = new Vector3(-w / 2 + 0.55f, deck, -d / 2 + 0.5f);
        p.Box(new Vector3(0.7f, 0.12f, 0.6f), box + new Vector3(0, 0.06f, 0), s.Shell);
        HotBox(p, box + new Vector3(0, 0.12f, 0), 0.6f, 0.42f, 0.5f);
        // the squat O2 tank, east: a short drum with a domed top
        var tank = new Vector3(w / 2 - 0.5f, deck, 0.05f);
        p.Cyl(0.4f, 0.55f, tank + new Vector3(0, 0.3f, 0), s.Shell, 18);
        p.Dome(0.4f, tank + new Vector3(0, 0.57f, 0), s.Shell);
        p.Cyl(0.41f, 0.1f, tank + new Vector3(0, 0.42f, 0), s.OxygenBand, 18);
        p.Cyl(0.03f, 0.12f, tank + new Vector3(0, 1.02f, 0), s.Steel, 6);
        // the scroll pump, south-west, lying east-west, with its filter cartridge on the intake
        var pump = new Vector3(-w / 2 + 0.5f, deck + 0.2f, d / 2 - 0.42f);
        p.Cyl(0.17f, 0.42f, pump, s.Machine, 12, Vector3.Right);
        p.Cyl(0.19f, 0.04f, pump + new Vector3(0.2f, 0, 0), s.Dark, 12, Vector3.Right);
        p.Cyl(0.12f, 0.4f, pump + new Vector3(-0.08f, 0.33f, 0), s.Filter, 12);
        p.Cyl(0.17f, 0.1f, pump + new Vector3(-0.08f, 0.57f, 0), s.Shell, 12, top: 0.7f);
        p.Strut(pump + new Vector3(0, 0.1f, -0.15f), box + new Vector3(0, 0.3f, 0.25f), 0.03f, s.Steel);
        p.Strut(box + new Vector3(0.3f, 0.3f, 0), tank + new Vector3(-0.4f, 0.35f, 0), 0.025f, s.Steel);
        // the radiator plate on two posts behind the box, and the CO vent
        p.Box(new Vector3(0.75f, 0.03f, 0.5f), new Vector3(box.X, deck + 0.95f, box.Z - 0.05f), s.Radiator, new Vector3(30, 0, 0));
        p.Cyl(0.02f, 0.85f, new Vector3(box.X - 0.3f, deck + 0.43f, box.Z - 0.18f), s.Steel, 6);
        p.Cyl(0.02f, 0.85f, new Vector3(box.X + 0.3f, deck + 0.43f, box.Z - 0.18f), s.Steel, 6);
        p.Stack(0.035f, new Vector3(0.05f, deck, d / 2 - 0.25f), 1.3f, s.CoBand);
    }

    // the oxygen works' plan (10 x 7 m): the cell hall along the north, the intake house south-west, the spheres east, the radiator wing south
    private static (float X, float Z, float W, float D, float H) WorksHall(float w, float d) => (-w / 2 + 0.4f + w * 0.31f, -d / 2 + 0.35f + d * 0.27f, w * 0.62f, d * 0.54f, 1.9f);

    private static void OxygenWorksLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.14f, feet: 0.06f);
        var (hx, hz, hw, hd, hh) = WorksHall(w, d);
        // the cell hall: white walls, a dark plinth, ribs, the accent band under the roof edge
        p.Box(new Vector3(hw, hh, hd), new Vector3(hx, deck + hh / 2, hz), s.Shell);
        p.Box(new Vector3(hw + 0.06f, 0.16f, hd + 0.06f), new Vector3(hx, deck + 0.08f, hz), s.Dark);
        p.Box(new Vector3(hw + 0.06f, 0.14f, hd + 0.06f), new Vector3(hx, deck + hh - 0.2f, hz), s.Accent);
        int ribs = (int)(hw / 1.2f);
        for (int i = 0; i <= ribs; i++) p.Box(new Vector3(0.08f, hh, hd + 0.05f), new Vector3(hx - hw / 2 + hw * i / ribs, deck + hh / 2, hz), s.Seam);
        p.Box(new Vector3(1.1f, 1.5f, 0.05f), new Vector3(hx - hw / 2 + 1.1f, deck + 0.75f, hz + hd / 2 + 0.02f), s.Dark);   // the service door
        // the stacks on the roof: two rows of gold hot boxes, each on its plinth; the O2 header between the rows
        int n = 6;
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < n; i++)
            {
                var at = new Vector3(hx - hw / 2 + 0.7f + i * (hw - 1.4f) / (n - 1), deck + hh, hz - hd / 4 + row * hd / 2);
                p.Box(new Vector3(0.9f, 0.12f, hd * 0.36f), at + new Vector3(0, 0.06f, 0), s.Shell);
                HotBox(p, at + new Vector3(0, 0.12f, 0), 0.78f, 0.62f, hd * 0.3f);
            }
        p.Cyl(0.1f, hw - 0.6f, new Vector3(hx, deck + hh + 0.3f, hz), s.Steel, 8, Vector3.Right);
        // the intake house south-west, its filter tower (HEPA housings) and the line into the hall
        float ix = -w / 2 + 1.4f, iz = d / 2 - 1.25f;
        p.Box(new Vector3(2.2f, 1.3f, 1.6f), new Vector3(ix, deck + 0.65f, iz), s.Machine);
        p.Box(new Vector3(2.24f, 0.1f, 1.64f), new Vector3(ix, deck + 1.3f, iz), s.Dark);
        for (int i = 0; i < 3; i++) p.Box(new Vector3(0.5f, 0.06f, 0.02f), new Vector3(ix + 0.5f, deck + 0.5f + i * 0.16f, iz + 0.81f), s.Dark);
        float tx = ix - 0.55f, th = 4.6f;
        p.Box(new Vector3(0.8f, th - 1.3f, 0.8f), new Vector3(tx, deck + 1.3f + (th - 1.3f) / 2, iz), s.Shell);
        for (int i = 0; i < 3; i++) p.Box(new Vector3(0.86f, 0.08f, 0.86f), new Vector3(tx, deck + 2.0f + i * 0.9f, iz), s.Steel);
        p.Box(new Vector3(1.1f, 0.5f, 1.1f), new Vector3(tx, deck + th + 0.25f, iz), s.Filter);   // the louvred head
        for (int i = 0; i < 3; i++) p.Box(new Vector3(1.12f, 0.04f, 1.12f), new Vector3(tx, deck + th + 0.08f + i * 0.14f, iz), s.Dark);
        p.Box(new Vector3(1.2f, 0.06f, 1.2f), new Vector3(tx, deck + th + 0.53f, iz), s.Shell);
        p.Strut(new Vector3(ix + 1.0f, deck + 1.0f, iz - 0.6f), new Vector3(ix + 1.0f, deck + 1.0f, hz + hd / 2), 0.12f, s.Steel);
        // the CO stack: tall, red-banded, from the hall's west end
        p.Stack(0.14f, new Vector3(hx - hw / 2 + 0.4f, deck + hh, hz - hd / 2 + 0.35f), 5.4f, s.CoBand);
        // the two O2 spheres on their legs, east, the line from the hall
        float r = Mathf.Min(d * 0.18f, 1.25f), sx = w / 2 - r - 0.5f;
        foreach (float z in new[] { -d / 4 + 0.1f, d / 4 - 0.1f })
        {
            float sy = deck + 1.0f + r;
            for (int leg = 0; leg < 4; leg++)
            {
                float a = leg * Mathf.Pi / 2 + Mathf.Pi / 4;
                p.Strut(new Vector3(sx + Mathf.Cos(a) * r * 0.85f, deck, z + Mathf.Sin(a) * r * 0.85f), new Vector3(sx + Mathf.Cos(a) * r * 0.6f, sy, z + Mathf.Sin(a) * r * 0.6f), 0.07f, s.Dark);
            }
            p.Ball(r, new Vector3(sx, sy, z), s.Shell);
            p.Cyl(r + 0.02f, 0.16f, new Vector3(sx, sy, z), s.OxygenBand, 24);
            p.Strut(new Vector3(sx - r * 0.7f, sy - r * 0.5f, z), new Vector3(hx + hw / 2, deck + 1.2f, z * 0.5f), 0.07f, s.Steel);
        }
        // the compressor's radiator wing along the south edge, tilted to the sky
        int panels = 3;
        float rx0 = -w / 2 + 3.0f, rx1 = w / 2 - 3.2f, pw = (rx1 - rx0) / panels;
        for (int i = 0; i < panels; i++)
            p.Box(new Vector3(pw - 0.15f, 0.05f, 1.3f), new Vector3(rx0 + pw * (i + 0.5f), deck + 1.05f, d / 2 - 0.95f), s.Radiator, new Vector3(30, 0, 0));
        for (int i = 0; i <= panels; i++)
            p.Cyl(0.05f, 1.0f, new Vector3(rx0 + pw * i, deck + 0.5f, d / 2 - 0.95f), s.Steel, 6);
    }

    // ---- the buffer-gas makers --------------------------------------------------------------------------------------------------------------------

    // the processor's plan (2 x 2 m): the filter tower north-west, the compressor(s) along the west and south, the cold box centre, the membranes and the
    // bottle(s) east, the radiator panel along the north edge (the twin's second along the east)
    private static void AtmosphereLook(AirParts p, float w, float d, bool twin)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        // the dust filter tower, north-west: the cartridge, the louvred head
        var ft = new Vector3(-w / 2 + 0.3f, deck, -d / 2 + 0.3f);
        p.Cyl(0.18f, 1.1f, ft + new Vector3(0, 0.55f, 0), s.Filter, 14);
        for (int i = 0; i < 5; i++) p.Cyl(0.19f, 0.03f, ft + new Vector3(0, 0.15f + i * 0.2f, 0), s.Steel, 14);
        p.Cyl(0.26f, 0.22f, ft + new Vector3(0, 1.21f, 0), s.Shell, 14);
        for (int i = 0; i < 3; i++) p.Cyl(0.27f, 0.025f, ft + new Vector3(0, 1.14f + i * 0.07f, 0), s.Dark, 14);
        p.Cyl(0.3f, 0.05f, ft + new Vector3(0, 1.35f, 0), s.Dark, 14, top: 0.6f);
        // the multistage compressor(s): a motor box and a staged drum, lying along the south edge
        foreach (float zz in twin ? new[] { d / 2 - 0.25f, d / 2 - 0.68f } : new[] { d / 2 - 0.3f })
        {
            var c = new Vector3(-0.15f, deck + 0.22f, zz);
            p.Box(new Vector3(0.36f, 0.36f, 0.32f), new Vector3(-w / 2 + 0.32f, deck + 0.18f, zz), s.Machine);
            p.Cyl(0.17f, 0.7f, c, s.Machine, 12, Vector3.Right);
            for (int b = 0; b < 3; b++) p.Cyl(0.185f, 0.05f, c + new Vector3(-0.28f + b * 0.28f, 0, 0), s.Dark, 12, Vector3.Right);   // the stages' flanges
            p.Cyl(0.1f, 0.2f, c + new Vector3(0.45f, 0, 0), s.Steel, 10, Vector3.Right);
        }
        p.Strut(ft + new Vector3(0, 0.15f, 0.15f), new Vector3(-w / 2 + 0.32f, deck + 0.3f, d / 2 - 0.42f), 0.04f, s.Steel);
        // the cold box: insulated white box, the cryocooler(s) standing on it (a finned reject head and the cold finger), the frost ring is a lamp part
        var cb = new Vector3(0.1f, deck, -0.15f);
        p.Box(new Vector3(0.62f, 0.62f, 0.56f), cb + new Vector3(0, 0.31f, 0), s.Frost);
        p.Box(new Vector3(0.64f, 0.04f, 0.58f), cb + new Vector3(0, 0.62f, 0), s.Steel);
        foreach (float xx in twin ? new[] { -0.14f, 0.16f } : new[] { 0f })
        {
            var cc = cb + new Vector3(xx, 0.64f, 0);
            p.Cyl(0.08f, 0.32f, cc + new Vector3(0, 0.16f, 0), s.Gold, 12);
            for (int f = 0; f < 4; f++) p.Cyl(0.12f, 0.025f, cc + new Vector3(0, 0.2f + f * 0.05f, 0), s.Fin, 12);
            p.Cyl(0.1f, 0.06f, cc + new Vector3(0, 0.38f, 0), s.Dark, 12);
        }
        // the membrane modules (hollow fibre), east of the cold box on a rack
        var mr = new Vector3(w / 2 - 0.42f, deck, -0.2f);
        p.Box(new Vector3(0.06f, 0.6f, 0.5f), mr + new Vector3(-0.3f, 0.3f, 0), s.Steel);
        p.Box(new Vector3(0.06f, 0.6f, 0.5f), mr + new Vector3(0.3f, 0.3f, 0), s.Steel);
        for (int i = 0; i < (twin ? 4 : 3); i++)
            p.Cyl(0.065f, 0.72f, mr + new Vector3(0, 0.14f + i * 0.14f, i % 2 == 0 ? -0.08f : 0.08f), s.Shell, 10, Vector3.Right);
        // the buffer-gas bottle(s), east, lying north-south and teal-banded
        foreach (float xx in twin ? new[] { w / 2 - 0.22f, w / 2 - 0.62f } : new[] { w / 2 - 0.3f })
        {
            var b = new Vector3(xx, deck + 0.2f, d / 2 - 0.62f + (twin ? 0.36f : 0.2f));
            p.Cyl(0.16f, 0.66f, b, s.Shell, 14, Vector3.Back);
            p.Ball(0.16f, b + new Vector3(0, 0, -0.33f), s.Shell);
            p.Ball(0.16f, b + new Vector3(0, 0, 0.33f), s.Shell);
            p.Cyl(0.17f, 0.12f, b + new Vector3(0, 0, 0.12f), s.BufferBand, 14, Vector3.Back);
        }
        p.Strut(cb + new Vector3(0.3f, 0.3f, 0), mr + new Vector3(-0.3f, 0.3f, 0), 0.03f, s.Steel);
        // the radiator panel(s): standing on posts, both faces shed (the data's 4 m2, the twin's 8 m2)
        float ry = deck + 0.85f;
        p.Box(new Vector3(w * 0.62f, 1.1f, 0.04f), new Vector3(0.18f, ry + 0.55f, -d / 2 + 0.12f), s.Radiator);
        for (int i = 0; i < 7; i++) p.Box(new Vector3(0.03f, 1.1f, 0.06f), new Vector3(0.18f - w * 0.31f + i * w * 0.62f / 6, ry + 0.55f, -d / 2 + 0.12f), s.Seam);
        foreach (float xx in new[] { 0.18f - w * 0.31f, 0.18f + w * 0.31f }) p.Cyl(0.03f, ry, new Vector3(xx, ry / 2, -d / 2 + 0.12f), s.Steel, 6);
        if (twin)
        {
            p.Box(new Vector3(0.04f, 1.1f, d * 0.5f), new Vector3(w / 2 - 0.1f, ry + 0.75f, -0.35f), s.Radiator);
            for (int i = 0; i < 5; i++) p.Box(new Vector3(0.06f, 1.1f, 0.03f), new Vector3(w / 2 - 0.1f, ry + 0.75f, -0.35f - d * 0.25f + i * d * 0.5f / 4), s.Seam);
            foreach (float zz in new[] { -0.35f - d * 0.25f, -0.35f + d * 0.25f }) p.Cyl(0.03f, ry + 0.2f, new Vector3(w / 2 - 0.1f, (ry + 0.2f) / 2, zz), s.Steel, 6);
        }
        // the CO2 vent (the rest of the air goes back outside)
        p.Stack(0.04f, new Vector3(-0.55f, deck, -0.2f), 1.55f, s.Seam);
    }

    private static void GasWorksLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.14f, feet: 0.06f);
        // the intake tower, north-west: filter housings stacked on a square tower, a louvred head
        float tx = -w / 2 + 0.95f, tz = -d / 2 + 0.95f, th = 5.6f;
        p.Box(new Vector3(1.1f, th, 1.1f), new Vector3(tx, deck + th / 2, tz), s.Shell);
        for (int i = 0; i < 4; i++) p.Box(new Vector3(1.3f, 0.5f, 1.3f), new Vector3(tx, deck + 1.0f + i * 1.15f, tz), s.Filter);
        p.Box(new Vector3(1.5f, 0.6f, 1.5f), new Vector3(tx, deck + th + 0.3f, tz), s.Shell);
        for (int i = 0; i < 4; i++) p.Box(new Vector3(1.52f, 0.04f, 1.52f), new Vector3(tx, deck + th + 0.08f + i * 0.13f, tz), s.Dark);
        p.Box(new Vector3(1.56f, 0.12f, 1.56f), new Vector3(tx, deck + th + 0.64f, tz), s.Accent);
        // the two compressor trains along the pad, their motors, their intercooler pipes
        for (int i = 0; i < 2; i++)
        {
            float z = -d * 0.05f + i * d * 0.28f, len = w * 0.46f, x = -w / 2 + 1.9f + len / 2;
            p.Cyl(0.5f, len, new Vector3(x, deck + 0.7f, z), s.Machine, 18, Vector3.Right);
            for (int b = 0; b < 4; b++) p.Cyl(0.53f, 0.12f, new Vector3(x - len / 2 + 0.3f + b * (len - 0.6f) / 3, deck + 0.7f, z), s.Dark, 18, Vector3.Right);
            for (int leg = 0; leg < 2; leg++) p.Box(new Vector3(0.14f, 0.3f, 0.8f), new Vector3(x - len / 3 + leg * len * 2 / 3, deck + 0.15f, z), s.Steel);
            p.Box(new Vector3(0.9f, 0.9f, 0.9f), new Vector3(x - len / 2 - 0.5f, deck + 0.45f, z), s.Shell);   // its motor
            p.Strut(new Vector3(x + len / 2, deck + 0.9f, z), new Vector3(w / 2 - 1.6f, deck + 2.2f, -d / 2 + 1.3f), 0.09f, s.Steel);
        }
        p.Strut(new Vector3(tx + 0.55f, deck + 0.6f, tz + 0.3f), new Vector3(-w / 2 + 1.9f - 0.9f, deck + 0.6f, -d * 0.05f), 0.14f, s.Steel);
        // the cold box: tall, frost white, the cryogenic separation inside, cryocooler heads on its roof
        float cx = w / 2 - 1.6f, cz = -d / 2 + 1.3f, cw = 1.6f, ch = 5.4f;
        p.Box(new Vector3(cw, ch, cw), new Vector3(cx, deck + ch / 2, cz), s.Frost);
        for (int i = 1; i < 5; i++) p.Box(new Vector3(cw + 0.04f, 0.05f, cw + 0.04f), new Vector3(cx, deck + i * ch / 5, cz), s.Seam);
        p.Box(new Vector3(cw + 0.08f, 0.12f, cw + 0.08f), new Vector3(cx, deck + ch, cz), s.Steel);
        foreach (var (ox, oz) in new[] { (-0.4f, -0.4f), (0.4f, -0.4f), (-0.4f, 0.4f), (0.4f, 0.4f) })
        {
            var cc = new Vector3(cx + ox, deck + ch + 0.06f, cz + oz);
            p.Cyl(0.13f, 0.5f, cc + new Vector3(0, 0.25f, 0), s.Gold, 12);
            for (int f = 0; f < 4; f++) p.Cyl(0.2f, 0.035f, cc + new Vector3(0, 0.28f + f * 0.07f, 0), s.Fin, 12);
            p.Cyl(0.16f, 0.08f, cc + new Vector3(0, 0.6f, 0), s.Dark, 12);
        }
        // the membrane rack, south-east of the cold box
        float mx = cx - 0.2f, mz = cz + 1.9f;
        foreach (float xx in new[] { mx - 0.9f, mx + 0.9f }) p.Box(new Vector3(0.1f, 1.4f, 1.0f), new Vector3(xx, deck + 0.7f, mz), s.Steel);
        for (int i = 0; i < 6; i++) p.Cyl(0.12f, 1.9f, new Vector3(mx, deck + 0.28f + (i / 2) * 0.4f, mz + (i % 2 == 0 ? -0.22f : 0.22f)), s.Shell, 12, Vector3.Right);
        // the product spheres: N2 (teal), Ar (grey), on short legs, south-east
        foreach (var (x, band) in new[] { (w / 2 - 2.5f, s.BufferBand), (w / 2 - 1.0f, s.ArgonBand) })
        {
            float r = 0.62f, z = d / 2 - 0.95f, sy = deck + 0.5f + r;
            for (int leg = 0; leg < 4; leg++)
            {
                float a = leg * Mathf.Pi / 2 + Mathf.Pi / 4;
                p.Strut(new Vector3(x + Mathf.Cos(a) * r * 0.8f, deck, z + Mathf.Sin(a) * r * 0.8f), new Vector3(x + Mathf.Cos(a) * r * 0.55f, sy, z + Mathf.Sin(a) * r * 0.55f), 0.05f, s.Dark);
            }
            p.Ball(r, new Vector3(x, sy, z), s.Shell);
            p.Cyl(r + 0.015f, 0.12f, new Vector3(x, sy, z), band, 20);
        }
        // the radiator bank along the south-west, tilted to the sky
        int panels = 3;
        float rx0 = -w / 2 + 0.4f, rx1 = 0.2f, pw = (rx1 - rx0) / panels;
        for (int i = 0; i < panels; i++)
            p.Box(new Vector3(pw - 0.15f, 0.05f, 1.4f), new Vector3(rx0 + pw * (i + 0.5f), deck + 1.15f, d / 2 - 0.95f), s.Radiator, new Vector3(35, 0, 0));
        for (int i = 0; i <= panels; i++) p.Cyl(0.05f, 1.1f, new Vector3(rx0 + pw * i, deck + 0.55f, d / 2 - 0.95f), s.Steel, 6);
        // the CO2 vent stack
        p.Stack(0.12f, new Vector3(cx - 1.25f, deck, cz - 0.3f), 6.3f, s.Seam);
    }

    // ---- the CO2 plant ----------------------------------------------------------------------------------------------------------------------------

    // the air plant's plan (8 x 6 m): the blower house west, the two absorbers north-east, the stripper south-east, the heat exchanger between
    private static (float X, float Z, float R, float H)[] AirColumns(float w, float d, float deck)
    {
        float r = 0.62f, x1 = w / 2 - r - 0.4f, x0 = x1 - 2 * r - 0.35f;
        return [(x0, -d / 2 + r + 0.45f, r, 4.6f), (x1, -d / 2 + r + 0.45f, r, 4.6f), (x1 - 0.2f, d / 2 - r - 0.55f, r * 0.85f, 5.4f)];
    }

    private static (float X, float W, float D, float H) AirHouse(float w, float d) => (-w / 2 + 0.3f + w * 0.21f, w * 0.42f, d * 0.78f, 2.3f);

    private static void AirPlantLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.14f, feet: 0.06f);
        // the blower house: white, an accent band, ribs, a roll-up door, three fan coolers on the roof
        var (hx, hw, hd, hh) = AirHouse(w, d);
        p.Box(new Vector3(hw, hh, hd), new Vector3(hx, deck + hh / 2, 0), s.Shell);
        p.Box(new Vector3(hw + 0.06f, 0.14f, hd + 0.06f), new Vector3(hx, deck + hh - 0.25f, 0), s.Accent);
        p.Box(new Vector3(hw + 0.06f, 0.16f, hd + 0.06f), new Vector3(hx, deck + 0.08f, 0), s.Dark);
        for (int i = 0; i <= 3; i++) p.Box(new Vector3(0.07f, hh, hd + 0.04f), new Vector3(hx - hw / 2 + hw * i / 3, deck + hh / 2, 0), s.Seam);
        p.Box(new Vector3(1.2f, 1.6f, 0.05f), new Vector3(hx + 0.3f, deck + 0.8f, hd / 2 + 0.02f), s.Dark);
        for (int i = 0; i < 6; i++) p.Box(new Vector3(1.2f, 0.03f, 0.06f), new Vector3(hx + 0.3f, deck + 0.2f + i * 0.25f, hd / 2 + 0.03f), s.Seam);
        for (int i = 0; i < 3; i++)
        {
            var f = new Vector3(hx - hw / 2 + 0.6f + i * (hw - 1.2f) / 2, deck + hh, -hd * 0.12f);
            p.Box(new Vector3(0.95f, 0.3f, 0.95f), f + new Vector3(0, 0.15f, 0), s.Machine);
            p.Cyl(0.4f, 0.06f, f + new Vector3(0, 0.33f, 0), s.Dark, 18);
            p.Cyl(0.08f, 0.08f, f + new Vector3(0, 0.37f, 0), s.Steel, 8);
        }
        // the supply and return ducts out of the house's west wall, insulated, turning down to the ground toward the base
        foreach (float z in new[] { -hd * 0.22f, hd * 0.22f })
        {
            float y = deck + 1.5f, x0 = hx - hw / 2;
            p.Box(new Vector3(0.6f, 0.6f, 0.6f), new Vector3(x0 - 0.25f, y, z), s.Foil);
            p.Box(new Vector3(0.6f, y - deck, 0.6f), new Vector3(-w / 2 + 0.25f, deck + (y - deck) / 2, z), s.Foil);
            for (int b = 0; b < 3; b++) p.Box(new Vector3(0.64f, 0.06f, 0.64f), new Vector3(-w / 2 + 0.25f, deck + 0.25f + b * 0.45f, z), s.Steel);
        }
        // the columns: the absorbers (cool, accent-banded), the stripper (hot, brick-banded, its reboiler at the foot and its condenser drum on top)
        var cols = AirColumns(w, d, deck);
        for (int i = 0; i < cols.Length; i++)
        {
            var (cx, cz, r, h) = cols[i];
            bool stripper = i == 2;
            var foot = new Vector3(cx, deck, cz);
            p.Cyl(r + 0.08f, 0.5f, foot + new Vector3(0, 0.25f, 0), s.Steel, 20);   // the skirt
            p.Cyl(r, h, foot + new Vector3(0, 0.5f + h / 2, 0), stripper ? s.Foil : s.Shell, 24);
            p.Dome(r, foot + new Vector3(0, 0.5f + h, 0), stripper ? s.Foil : s.Shell);
            for (int b = 0; b < 3; b++) p.Cyl(r + 0.02f, 0.08f, foot + new Vector3(0, 0.5f + h * (0.25f + 0.25f * b), 0), s.Seam, 24);   // the packing's flanges
            p.Cyl(r + 0.03f, 0.22f, foot + new Vector3(0, 0.5f + h * 0.85f, 0), stripper ? s.Brick : s.Accent, 24);
            p.Cyl(0.08f, 0.5f, foot + new Vector3(0, 0.5f + h + r + 0.2f, 0), s.Steel, 8);
            // a ladder up the west face
            float lx = cx - r - 0.12f;
            p.Box(new Vector3(0.04f, h, 0.04f), new Vector3(lx, deck + 0.5f + h / 2, cz - 0.18f), s.Hazard);
            p.Box(new Vector3(0.04f, h, 0.04f), new Vector3(lx, deck + 0.5f + h / 2, cz + 0.18f), s.Hazard);
        }
        var (sxc, szc, sr, shc) = cols[2];
        p.Box(new Vector3(0.9f, 0.7f, 0.7f), new Vector3(sxc - sr - 0.45f, deck + 0.35f, szc), s.Machine);   // the reboiler (its glow is a lamp part)
        var cond = new Vector3(sxc, deck + 0.5f + shc + sr + 0.55f, szc);
        p.Cyl(0.32f, 1.3f, cond, s.Shell, 16, Vector3.Right);   // the condenser drum on the stripper's top
        p.Cyl(0.34f, 0.08f, cond + new Vector3(-0.5f, 0, 0), s.Seam, 16, Vector3.Right);
        p.Cyl(0.34f, 0.08f, cond + new Vector3(0.5f, 0, 0), s.Seam, 16, Vector3.Right);
        p.Stack(0.1f, cond + new Vector3(-0.55f, 0.2f, 0), cond.Y + 1.1f, s.Seam);   // the CO2 vent off the condenser
        // the lean/rich heat exchanger: a plate pack on a frame between the absorbers and the stripper, its pipes to both
        var hx2 = new Vector3((cols[0].X + cols[1].X) / 2, deck, 0.2f);
        p.Box(new Vector3(1.5f, 1.1f, 0.5f), hx2 + new Vector3(0, 0.75f, 0), s.Machine);
        for (int i = 0; i < 9; i++) p.Box(new Vector3(0.04f, 1.12f, 0.52f), hx2 + new Vector3(-0.68f + i * 0.17f, 0.75f, 0), s.Steel);
        foreach (var (cx, cz, r, _) in cols)
            p.Strut(new Vector3(cx, deck + 1.0f, cz + (cz < 0 ? r : -r)), hx2 + new Vector3(cx > hx2.X ? 0.6f : -0.6f, 1.0f, cz < 0 ? -0.25f : 0.25f), 0.07f, s.Steel);
        // the air headers from the house to the absorbers, high up
        foreach (var (cx, cz, r, _) in cols[..2])
            p.Strut(new Vector3(hx + hw / 2, deck + 1.9f, cz), new Vector3(cx - r, deck + 1.9f, cz), 0.16f, s.Foil);
        // the amine tank: a low horizontal drum on saddles, south of the house
        var tank = new Vector3(hx + hw / 2 + 1.0f, deck + 0.55f, d / 2 - 0.65f);
        p.Cyl(0.45f, 1.6f, tank, s.Shell, 16, Vector3.Right);
        p.Ball(0.45f, tank + new Vector3(-0.8f, 0, 0), s.Shell);
        p.Ball(0.45f, tank + new Vector3(0.8f, 0, 0), s.Shell);
        foreach (float x in new[] { -0.5f, 0.5f }) p.Box(new Vector3(0.12f, 0.5f, 0.7f), tank + new Vector3(x, -0.3f, 0), s.Steel);
        p.Cyl(0.46f, 0.12f, tank + new Vector3(0.3f, 0, 0), s.Accent, 16, Vector3.Right);
    }

    // ---- the lamps ------------------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeAirLamp(AirForm form, float w, float d, int state)
    {
        var s = ViewStyle.AirLook;
        var p = new AirParts();
        var colour = s.Lamp[state];
        void Beacon(Vector3 at, float size = 0.09f)
        {
            p.Box(new Vector3(size * 1.3f, size * 0.4f, size * 1.3f), at - new Vector3(0, size * 0.6f, 0), s.Dark);
            p.Box(new Vector3(size, size, size), at, colour);
        }
        bool making = state == 1;
        float deck;
        switch (form)
        {
            case AirForm.Pilot:
                deck = 0.2f;
                Beacon(new Vector3(-w / 2 + 0.55f, deck + 0.12f + 0.42f + 0.07f, -d / 2 + 0.5f + 0.18f));
                if (making) HotSlits(p, new Vector3(-w / 2 + 0.55f, deck + 0.12f, -d / 2 + 0.5f), 0.6f, 0.42f, 0.5f);
                break;
            case AirForm.Oxygen:
            case AirForm.OxygenDouble:
                deck = 0.2f;
                bool twin = form == AirForm.OxygenDouble;
                Beacon(new Vector3(-w / 2 + 0.42f + 0.2f, deck + 1.05f, d / 2 - 0.36f - 0.12f));
                if (making)
                {
                    var box = new Vector3(-0.15f, deck + O2Plinth, -d / 2 + 0.2f + O2BoxD / 2);
                    HotSlits(p, box, O2BoxW, O2BoxH, O2BoxD);
                    if (twin) HotSlits(p, box + new Vector3(0, O2BoxH + 0.08f, 0), O2BoxW, O2BoxH, O2BoxD);
                }
                break;
            case AirForm.OxygenWorks:
            {
                deck = 0.2f;
                var (hx, hz, hw, hd, hh) = WorksHall(w, d);
                Beacon(new Vector3(hx + hw / 2 - 0.4f, deck + hh - 0.45f, hz + hd / 2 + 0.06f), 0.16f);
                Beacon(new Vector3(-w / 2 + 1.4f - 0.55f, deck + 4.6f + 0.7f, d / 2 - 1.25f), 0.14f);
                if (making)
                    for (int row = 0; row < 2; row++)
                        for (int i = 0; i < 6; i++)
                            HotSlits(p, new Vector3(hx - hw / 2 + 0.7f + i * (hw - 1.4f) / 5, deck + hh + 0.12f, hz - hd / 4 + row * hd / 2), 0.78f, 0.62f, hd * 0.3f);
                break;
            }
            case AirForm.Atmosphere:
            case AirForm.AtmosphereTwin:
            {
                deck = 0.2f;
                bool two = form == AirForm.AtmosphereTwin;
                Beacon(new Vector3(-w / 2 + 0.32f, deck + 0.42f, d / 2 - 0.3f));
                if (making)
                    foreach (float xx in two ? new[] { -0.14f, 0.16f } : new[] { 0f })
                        p.Cyl(0.11f, 0.04f, new Vector3(0.1f + xx, deck + 0.66f, -0.15f), s.ColdGlow, 12);
                if (making)   // the frost line round the cold box's waist
                    p.Box(new Vector3(0.64f, 0.05f, 0.58f), new Vector3(0.1f, deck + 0.4f, -0.15f), s.ColdGlow);
                break;
            }
            case AirForm.GasWorks:
            {
                deck = 0.2f;
                float tx = -w / 2 + 0.95f, tz = -d / 2 + 0.95f, cx = w / 2 - 1.6f, cz = -d / 2 + 1.3f;
                Beacon(new Vector3(tx, deck + 5.6f + 0.85f, tz), 0.16f);
                Beacon(new Vector3(cx, deck + 0.9f, cz + 0.83f), 0.14f);
                if (making)
                    for (int i = 1; i < 5; i++) p.Box(new Vector3(1.66f, 0.06f, 1.66f), new Vector3(cx, deck + i * 5.4f / 5, cz), s.ColdGlow);
                break;
            }
            default:
            {
                deck = 0.2f;
                var (hx, hw, hd, hh) = AirHouse(w, d);
                Beacon(new Vector3(hx - hw / 2 + 0.35f, deck + hh + 0.1f, hd / 2 - 0.3f), 0.15f);
                var cols = AirColumns(w, d, deck);
                var (sx, sz, sr, sh) = cols[2];
                Beacon(new Vector3(sx, deck + 0.5f + sh + sr + 1.1f, sz), 0.12f);
                if (making)   // the reboiler's glow window and the hot band on the stripper
                {
                    p.Box(new Vector3(0.6f, 0.18f, 0.02f), new Vector3(sx - sr - 0.45f, deck + 0.42f, sz + 0.36f), s.HotGlow);
                    p.Cyl(sr + 0.04f, 0.06f, new Vector3(sx, deck + 0.5f + sh * 0.85f - 0.14f, sz), s.HotGlow, 24);
                }
                break;
            }
        }
        return MeshMerge.Build(p.Parts);
    }

    private static void HotSlits(AirParts p, Vector3 at, float w, float h, float d)
    {
        var glow = ViewStyle.AirLook.HotGlow;
        foreach (float y in new[] { 0.35f, 0.62f })
            p.Box(new Vector3(w * 0.7f, 0.035f, 0.012f), at + new Vector3(0, h * y, d / 2 + 0.008f), glow);
        foreach (float x in new[] { -w / 2 - 0.008f, w / 2 + 0.008f })
            p.Box(new Vector3(0.012f, 0.035f, d * 0.6f), at + new Vector3(x, h * 0.5f, 0), glow);
    }
}
