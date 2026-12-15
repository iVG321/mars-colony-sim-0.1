namespace MarsColony.Game.View;

/// The reactor family (asset pass 7, Ivo 2026-12-06: one proper model per building, tier by tier).
public static partial class Models
{
    public enum ReactorForm { Kilopower, Plant, Panel, Field }

    /// One reactor look at one footprint: its body in each variant and its lamp in each state (baked when first shown).
    public sealed class ReactorSet
    {
        private readonly ArrayMesh?[] _bodies = new ArrayMesh?[4];
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[5];
        internal ReactorForm Form;
        internal float W, D;

        public ArrayMesh Body(bool berm, bool bigRadiator) => _bodies[(berm ? 1 : 0) + (bigRadiator ? 2 : 0)] ??= BakeReactor(Form, W, D, berm, bigRadiator);

        public ArrayMesh Lamp(int state, bool bigRadiator) => _lamps[state = Math.Clamp(state, 0, 4)] ??= BakeReactorLamp(Form, W, D, state, bigRadiator);
    }

    private static readonly Dictionary<(ReactorForm, float, float), ReactorSet> ReactorSets = new();

    public static bool IsReactor(string kind, float w, float d) => KindLook.Model(kind) == "reactor_drum" || IsReactorPanel(kind, w, d);

    private static bool IsReactorPanel(string kind, float w, float d) => KindLook.Model(kind) is "radiator_array" or "radiator_field" && Mathf.Max(w, d) >= 10f;

    public static bool ReactorHasLamp(string kind) => KindLook.Model(kind) == "reactor_drum";

    public static ReactorSet Reactor(string kind, float w, float d)
    {
        var form = KindLook.Model(kind) == "radiator_field" ? ReactorForm.Field : IsReactorPanel(kind, w, d) ? ReactorForm.Panel : Mathf.Min(w, d) >= 11f ? ReactorForm.Plant : ReactorForm.Kilopower;
        if (!ReactorSets.TryGetValue((form, w, d), out var set)) ReactorSets[(form, w, d)] = set = new ReactorSet { Form = form, W = w, D = d };
        return set;
    }

    private static Model ReactorModel(string kind, float w, float d)
    {
        var m = new Model();
        m.AddKitMesh(Reactor(kind, w, d).Body(false, false), ViewStyle.KindColour(kind), body: true);
        return m;
    }

    // ---- parts ----------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<(int, int), CylinderMesh> UnitCones = new();

    /// Unit primitives in a parts list: boxes, cylinders and frustums, struts.
    private sealed class ReactorParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();

        public void Box(Vector3 size, Vector3 at, Color c, Vector3 rotDeg = default) =>
            Parts.Add((UnitBox, new Transform3D(Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)) * Basis.FromScale(size), at), c));

        public void Cyl(float r, float h, Vector3 at, Color c, int seg = 12, Vector3? up = null, float top = 1f)
        {
            int key = (int)Mathf.Round(top * 100);
            if (!UnitCones.TryGetValue((seg, key), out var mesh))
                UnitCones[(seg, key)] = mesh = new CylinderMesh { TopRadius = top, BottomRadius = 1f, Height = 1f, RadialSegments = seg, Rings = 1 };
            var basis = up is { } u && !u.Normalized().IsEqualApprox(Vector3.Up) ? new Basis(new Quaternion(Vector3.Up, u.Normalized())) : Basis.Identity;
            Parts.Add((mesh, new Transform3D(basis * Basis.FromScale(new Vector3(r, h, r)), at), c));
        }

        public void Strut(Vector3 a, Vector3 b, float r, Color c) => Cyl(r, a.DistanceTo(b), (a + b) / 2, c, 4, b - a);

        public void Frame(Vector3 lo, Vector3 hi, float r, Color c)
        {
            foreach (float y in new[] { lo.Y, hi.Y })
            {
                Strut(new(lo.X, y, lo.Z), new(hi.X, y, lo.Z), r, c);
                Strut(new(lo.X, y, hi.Z), new(hi.X, y, hi.Z), r, c);
                Strut(new(lo.X, y, lo.Z), new(lo.X, y, hi.Z), r, c);
                Strut(new(hi.X, y, lo.Z), new(hi.X, y, hi.Z), r, c);
            }
            foreach (float x in new[] { lo.X, hi.X })
                foreach (float z in new[] { lo.Z, hi.Z })
                    Strut(new(x, lo.Y, z), new(x, hi.Y, z), r, c);
        }

        public void Mound(Vector2 size, Vector3 at, float height, int steps, Color c)
        {
            for (int i = 0; i < steps; i++)
            {
                float k = 1f - 0.55f * i / steps, h = height / steps;
                Box(new Vector3(size.X * k, h, size.Y * k), at + new Vector3(0, h * (i + 0.5f), 0), HullLook.Dull(c.Darkened(0.035f * i)));
            }
        }
    }

    // ---- baking ---------------------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeReactor(ReactorForm form, float w, float d, bool berm, bool big)
    {
        var p = new ReactorParts();
        switch (form)
        {
            case ReactorForm.Plant: FissionPlantLook(p, w, d, berm); break;
            case ReactorForm.Panel: ReactorPanelLook(p, w, d); break;
            case ReactorForm.Field: RadiatorFieldLook(p, w, d); break;
            default: KilopowerLook(p, w, d, berm, big); break;
        }
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    // the kilopower's sled (NTRS 20220004670): its truss, along x, centred a little west of the pad so the control box fits east
    private const float SledLen = 4.6f, SledW = 1.6f, SledLeg = 0.6f, SledX = -0.6f, RadW = 4.4f, RadH = 12f, RadPanels = 10;

    private static void KilopowerLook(ReactorParts p, float w, float d, bool berm, bool big)
    {
        var s = ViewStyle.ReactorLook;
        // the graded pad and its hazard corners
        p.Box(new Vector3(w - 0.3f, 0.05f, d - 0.3f), new Vector3(0, 0.025f, 0), HullLook.Dull(s.Pad));
        foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                    p.Box(new Vector3(0.35f, 0.02f, 0.12f), new Vector3(x * (w / 2 - 0.5f), 0.06f, z * (d / 2 - 0.3f - i * 0.25f)), i % 2 == 0 ? s.Hazard : s.HazardDark);
        float x0 = SledX - SledLen / 2, x1 = SledX + SledLen / 2, zW = SledW / 2, deck = SledLeg + SledW;
        // the sled: its four legs and feet, the outriggers folded down to the ground (the base widens to 3.2 m)
        foreach (float x in new[] { x0 + 0.2f, x1 - 0.2f })
            foreach (float z in new[] { -zW + 0.1f, zW - 0.1f })
            {
                p.Box(new Vector3(0.14f, SledLeg, 0.14f), new Vector3(x, SledLeg / 2, z), s.Truss);
                p.Box(new Vector3(0.36f, 0.06f, 0.36f), new Vector3(x, 0.03f, z), s.TrussDark);
            }
        foreach (float z in new[] { -1f, 1f })
        {
            p.Strut(new Vector3(SledX - 0.4f, SledLeg + 0.1f, z * zW), new Vector3(SledX - 0.4f, 0.06f, z * 1.6f), 0.06f, s.Truss);
            p.Strut(new Vector3(SledX + 0.4f, SledLeg + 0.1f, z * zW), new Vector3(SledX + 0.4f, 0.06f, z * 1.6f), 0.06f, s.Truss);
            p.Box(new Vector3(1.1f, 0.06f, 0.4f), new Vector3(SledX, 0.03f, z * 1.6f), s.TrussDark);
        }
        // the box truss and its diagonals
        p.Box(new Vector3(SledLen, 0.08f, SledW), new Vector3(SledX, SledLeg, 0), s.TrussDark);
        p.Frame(new Vector3(x0, SledLeg, -zW), new Vector3(x1, deck, zW), 0.045f, s.Truss);
        for (int i = 0; i < 4; i++)
        {
            float a = x0 + SledLen * i / 4, b = x0 + SledLen * (i + 1) / 4;
            foreach (float z in new[] { -zW, zW })
                p.Strut(new Vector3(a, i % 2 == 0 ? SledLeg : deck, z), new Vector3(b, i % 2 == 0 ? deck : SledLeg, z), 0.03f, s.Truss);
        }
        // the reactor at the west end, lying along the truss: the core vessel and its reflector drums, then the shadow shield inboard of it
        float midY = SledLeg + SledW / 2, coreX = x0 + 0.45f;
        p.Cyl(0.42f, 0.8f, new Vector3(coreX, midY, 0), s.Core, 16, Vector3.Right);
        p.Cyl(0.44f, 0.08f, new Vector3(coreX - 0.42f, midY, 0), s.Shield, 16, Vector3.Right);
        p.Cyl(0.58f, 0.55f, new Vector3(coreX + 0.68f, midY, 0), s.Shield, 20, Vector3.Right, top: 1.32f);   // the shield cone widens away from the core
        p.Cyl(0.78f, 0.06f, new Vector3(coreX + 0.97f, midY, 0), s.Hazard, 20, Vector3.Right);   // its rim band
        // the heat pipes from the core through the shield to the hot heat exchanger
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2 + Mathf.Pi / 4;
            p.Cyl(0.035f, 1.3f, new Vector3(coreX + 1.4f, midY + 0.18f * Mathf.Sin(a), 0.18f * Mathf.Cos(a)), s.Core, 6, Vector3.Right);
        }
        // the hot heat exchanger and four opposed pairs of Stirling convertors (gold foil) across it
        float hx = SledX + 0.55f;
        p.Box(new Vector3(1.4f, 0.5f, 0.5f), new Vector3(hx, midY, 0), s.Core.Darkened(0.15f));
        for (int i = 0; i < 4; i++)
        {
            float cx = hx - 0.52f + i * 0.35f;
            foreach (float side in new[] { -1f, 1f })
            {
                p.Cyl(0.15f, 0.48f, new Vector3(cx, midY, side * 0.5f), s.Foil, 10, Vector3.Back);
                p.Cyl(0.12f, 0.06f, new Vector3(cx, midY, side * 0.76f), s.TrussDark, 10, Vector3.Back);
            }
        }
        // the radiator's two pump boxes at the east end and the coolant lines up the truss
        foreach (float z in new[] { -0.4f, 0.4f })
            p.Box(new Vector3(0.7f, 0.65f, 0.6f), new Vector3(x1 - 0.45f, SledLeg + 0.4f, z), HullLook.Dull(s.Box));
        foreach (float z in new[] { -0.25f, 0.25f })
            p.Cyl(0.05f, deck + 0.1f - SledLeg - 0.75f, new Vector3(x1 - 0.2f, (deck + 0.1f + SledLeg + 0.75f) / 2, z), s.Coolant, 8);
        // the top deck and the radiator's stowage canister, then the accordion
        p.Box(new Vector3(SledLen + 0.1f, 0.12f, SledW + 0.1f), new Vector3(SledX, deck + 0.06f, 0), s.TrussDark);
        Accordion(p, new Vector3(SledX, deck + 0.12f, 0), RadW, RadH, big ? -0.55f : 0f);
        if (big) Accordion(p, new Vector3(SledX, deck + 0.12f, 0.55f), RadW, RadH * 0.85f, 0f);   // U-3: a second accordion alongside
        // the control box and cable spool at the east edge, the HV cable out to the east
        float ex = w / 2 - 1.0f;
        p.Box(new Vector3(0.9f, 1.1f, 0.8f), new Vector3(ex, 0.6f, -0.8f), HullLook.Dull(s.Box));
        p.Box(new Vector3(0.92f, 0.08f, 0.82f), new Vector3(ex, 1.19f, -0.8f), s.Hazard);
        for (int f = 0; f < 5; f++)   // its electronics radiator fins on the north side
            p.Box(new Vector3(0.8f, 0.6f, 0.02f), new Vector3(ex, 0.75f, -1.24f - f * 0.06f), s.Radiator.Darkened(0.1f));
        p.Cyl(0.55f, 0.5f, new Vector3(ex, 0.6f, 0.75f), s.HighVolt, 16, Vector3.Back);   // the spool
        p.Cyl(0.2f, 0.56f, new Vector3(ex, 0.6f, 0.75f), s.TrussDark, 10, Vector3.Back);
        p.Box(new Vector3(0.12f, 0.6f, 0.9f), new Vector3(ex, 0.3f, 0.75f), s.Truss);
        p.Box(new Vector3(x1 - ex + 0.45f, 0.06f, 0.06f), new Vector3((x1 + ex - 0.45f) / 2, 0.05f, -0.35f), s.HighVolt);   // pump boxes to the control box
        p.Box(new Vector3(w / 2 - ex, 0.07f, 0.07f), new Vector3((w / 2 + ex) / 2, 0.05f, 0.75f), s.HighVolt);              // the cable out
        // the berm, once built: regolith banked round the reactor end (west, north and south), open to the east
        if (berm)
        {
            float west = -w / 2 + 0.4f, bx = x0 + 2.0f;
            p.Mound(new Vector2(1.0f, d - 1.2f), new Vector3(west + 0.5f, 0, 0), 2.4f, 3, s.Berm);
            foreach (float z in new[] { -1f, 1f })
                p.Mound(new Vector2(bx - west, 1.4f), new Vector3((bx + west) / 2, 0, z * (d / 2 - 1.0f)), 2.0f, 3, s.Berm);
        }
    }

    private static void Accordion(ReactorParts p, Vector3 at, float wide, float tall, float dz)
    {
        var s = ViewStyle.ReactorLook;
        var foot = at + new Vector3(0, 0, dz);
        p.Box(new Vector3(wide + 0.1f, 0.35f, 0.4f), foot + new Vector3(0, 0.17f, 0), HullLook.Dull(s.Box));   // the stowage canister
        int n = (int)RadPanels;
        float ph = (tall - 0.35f) / n, tilt = 7f;
        for (int i = 0; i < n; i++)
        {
            float y = foot.Y + 0.35f + ph * (i + 0.5f);
            p.Box(new Vector3(wide, ph - 0.02f, 0.05f), new Vector3(foot.X, y, foot.Z), HullLook.Dull(s.Radiator), new Vector3(i % 2 == 0 ? tilt : -tilt, 0, 0));
            p.Box(new Vector3(wide + 0.04f, 0.06f, 0.09f), new Vector3(foot.X, foot.Y + 0.35f + ph * (i + 1), foot.Z), s.TrussDark);   // the hinge and header
        }
        foreach (float x in new[] { -wide / 2 - 0.06f, wide / 2 + 0.06f })
            p.Cyl(0.06f, tall, new Vector3(foot.X + x, foot.Y + tall / 2, foot.Z), s.Truss, 8);
    }

    private static void KilopowerLampAt(List<Vector3> at, float w, float big)
    {
        float ex = w / 2 - 1.0f;
        at.Add(new Vector3(ex, 0.85f, -0.38f));
        at.Add(new Vector3(SledX - RadW / 2 - 0.06f, SledLeg + SledW + 0.12f + RadH + 0.12f, big));
    }

    // the plant in plan: the hole at the centre, the hall over it
    private const float HoleR = 2.2f, HallH = 4.0f;

    private static void FissionPlantLook(ReactorParts p, float w, float d, bool emplaced)
    {
        var s = ViewStyle.ReactorLook;
        var steel = ViewStyle.Shop.MarsSteel;
        p.Box(new Vector3(w - 0.3f, 0.05f, d - 0.3f), new Vector3(0, 0.025f, 0), HullLook.Dull(s.Pad));
        // the hole: dark while open; emplaced, the spoil is banked round it as the berm and the shield plug and vessel head sit flush
        if (emplaced)
        {
            for (int i = 0; i < 3; i++)   // the spoil ring: three terraces
            {
                float r = HoleR + 2.4f - 0.7f * i;
                p.Cyl(r, 0.45f, new Vector3(0, 0.225f + 0.45f * i, 0), HullLook.Dull(s.Berm.Darkened(0.04f * i)), 28, top: (r - 0.5f) / r);
            }
            p.Cyl(HoleR, 0.12f, new Vector3(0, 1.4f, 0), s.Shield, 28);                // the shield plug
            p.Cyl(1.1f, 0.35f, new Vector3(0, 1.6f, 0), s.Core, 24, top: 0.7f);         // the vessel head and its drives
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.Pi / 3;
                p.Cyl(0.09f, 0.5f, new Vector3(0.75f * Mathf.Cos(a), 1.65f, 0.75f * Mathf.Sin(a)), s.TrussDark, 8);   // the control drum drives
            }
        }
        else
        {
            p.Cyl(HoleR, 0.02f, new Vector3(0, 0.06f, 0), s.HazardDark, 28);           // the open hole
            p.Cyl(HoleR + 0.15f, 0.1f, new Vector3(0, 0.05f, 0), s.Hazard, 28, top: 1f);
            p.Cyl(HoleR + 0.02f, 0.11f, new Vector3(0, 0.06f, 0), s.HazardDark, 28);
            // the vessel waits on its cradle south-west of the hole
            p.Box(new Vector3(1.6f, 0.4f, 1.2f), new Vector3(-3.3f, 0.2f, 3.2f), s.Truss);
            p.Cyl(0.65f, 2.4f, new Vector3(-3.3f, 1.05f, 3.2f), s.Core, 18, Vector3.Right);
            p.Cyl(0.7f, 0.2f, new Vector3(-2.15f, 1.05f, 3.2f), s.Shield, 18, Vector3.Right);
        }
        // four Brayton engines round the head (turbine, alternator, compressor on one shaft; the recuperator box; the gas cooler), ducts to the head
        float ey = emplaced ? 0.9f : 0.05f, ring = HoleR + 1.6f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2 + Mathf.Pi / 4;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var side = new Vector3(-dir.Z, 0, dir.X);
            var c = dir * ring;
            p.Box(new Vector3(1.4f, 0.2f, 1.4f), c + new Vector3(0, ey + 0.1f, 0), s.Truss, new Vector3(0, -Mathf.RadToDeg(a), 0));
            p.Cyl(0.38f, 1.3f, c + new Vector3(0, ey + 0.65f, 0) + side * 0.25f, s.Core, 14, side);              // the TAC
            p.Cyl(0.3f, 0.12f, c + new Vector3(0, ey + 0.65f, 0) + side * 0.95f, s.Foil, 14, side);
            p.Box(new Vector3(0.7f, 0.9f, 0.7f), c + new Vector3(0, ey + 0.65f, 0) - side * 0.55f, HullLook.Dull(s.Box), new Vector3(0, -Mathf.RadToDeg(a), 0));   // the recuperator
            if (emplaced)
                p.Strut(c + new Vector3(0, ey + 0.65f, 0) - dir * 0.4f, new Vector3(0, 1.55f, 0) + dir * 1.0f, 0.12f, s.Coolant);   // the hot duct
        }
        // the coolant headers east and west to the radiator rows, on low stands
        foreach (float sx in new[] { -1f, 1f })
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                float a = sx * (HoleR + 0.4f), b = sx * (w / 2);
                p.Cyl(0.13f, Mathf.Abs(b - a), new Vector3((a + b) / 2, 0.9f, z), s.Coolant, 10, Vector3.Right);
                for (float x = a; Mathf.Abs(x) < w / 2; x += sx * 1.3f)
                    p.Box(new Vector3(0.1f, 0.85f, 0.1f), new Vector3(x, 0.43f, z), s.Truss);
            }
        // the engine hall: a Mars-steel portal frame over the hole, open sides, a slatted roof, and the gantry beam that lowered the vessel
        float hw = w - 1.2f, hd = d - 3.2f, hz = -0.6f;
        foreach (float x in new[] { -hw / 2, -hw / 6, hw / 6, hw / 2 })
            foreach (float z in new[] { hz - hd / 2, hz + hd / 2 })
            {
                p.Box(new Vector3(0.22f, HallH, 0.22f), new Vector3(x, HallH / 2, z), steel);
                if (z > hz) for (int b = 0; b < 4; b++) p.Box(new Vector3(0.24f, 0.15f, 0.24f), new Vector3(x, 0.15f + b * 0.15f, z), b % 2 == 0 ? s.Hazard : s.HazardDark);
            }
        foreach (float z in new[] { hz - hd / 2, hz + hd / 2 })
            p.Box(new Vector3(hw + 0.3f, 0.35f, 0.2f), new Vector3(0, HallH - 0.15f, z), steel);
        foreach (float x in new[] { -hw / 2, -hw / 6, hw / 6, hw / 2 })
            p.Box(new Vector3(0.2f, 0.3f, hd + 0.2f), new Vector3(x, HallH - 0.15f, hz), steel);
        foreach (float x in new[] { -hw / 3, 0f, hw / 3 })   // the roof purlins: open, so the engines and the head read from above
            p.Box(new Vector3(0.12f, 0.12f, hd + 0.2f), new Vector3(x, HallH + 0.06f, hz), steel.Lightened(0.1f));
        p.Box(new Vector3(hw + 0.4f, 0.4f, 0.32f), new Vector3(0, HallH - 0.55f, 0), s.Hazard);   // the gantry beam over the hole
        p.Box(new Vector3(0.6f, 0.5f, 0.6f), new Vector3(0.4f, HallH - 1.0f, 0), s.HazardDark);    // its trolley and hook block
        p.Cyl(0.03f, HallH - 1.25f - (emplaced ? 1.9f : 0.3f), new Vector3(0.4f, (HallH - 1.25f + (emplaced ? 1.9f : 0.3f)) / 2, 0), s.TrussDark, 4);
        // the transformer skid south, its fins and placard; the HV cable out of the south edge
        float tz = d / 2 - 1.1f;
        p.Box(new Vector3(3.0f, 0.12f, 1.4f), new Vector3(2.6f, 0.06f, tz), steel);
        p.Box(new Vector3(1.3f, 1.5f, 1.0f), new Vector3(2.0f, 0.87f, tz), HullLook.Dull(ViewStyle.Kit.Cabinet));
        p.Box(new Vector3(1.0f, 1.1f, 0.9f), new Vector3(3.4f, 0.67f, tz), HullLook.Dull(s.Box));
        for (int f = 0; f < 6; f++) p.Box(new Vector3(0.025f, 0.9f, 0.7f), new Vector3(3.95f + f * 0.08f, 0.6f, tz), s.Radiator.Darkened(0.1f));
        p.Box(new Vector3(0.24f, 0.24f, 0.01f), new Vector3(3.4f, 0.8f, tz + 0.46f), s.Hazard, new Vector3(0, 0, 45));
        foreach (float x in new[] { 1.8f, 2.0f, 2.2f })
            p.Box(new Vector3(0.08f, 0.08f, d / 2 - tz - 0.5f), new Vector3(x, 0.05f, (d / 2 + tz + 0.5f) / 2), s.HighVolt);
        // the lamp's bezel on the south fascia
        p.Box(new Vector3(1.3f, 0.3f, 0.04f), new Vector3(-hw / 2 + 1.0f, HallH - 0.15f, hz + hd / 2 + 0.11f), s.HazardDark);
    }

    private static void PlantLampAt(List<Vector3> at, float w, float d)
    {
        float hw = w - 1.2f, hd = d - 3.2f, hz = -0.6f;
        at.Add(new Vector3(-hw / 2 + 1.0f, HallH - 0.15f, hz + hd / 2 + 0.15f));
        at.Add(new Vector3(0, HallH + 0.25f, 0));
    }

    /// The colony's radiator field (night hand-play): three rows of the panel, the supply main at one end and the pump house on it.
    private static void RadiatorFieldLook(ReactorParts p, float w, float d)
    {
        var s = ViewStyle.ReactorLook;
        float run = w - 2.4f, gap = (d - 1f) / 2;
        for (int i = -1; i <= 1; i++) ReactorPanelLook(p, run, 1f, new Vector3(1.2f, 0, i * gap));
        float x = -w / 2 + 1.1f;
        p.Cyl(0.14f, d - 0.8f, new(x + 0.95f, 0.45f, 0), s.Coolant, 10, Vector3.Back);
        p.Box(new(2f, 0.1f, 4.2f), new(x, 0.05f, 0), HullLook.Dull(s.Pad));
        p.Box(new(1.6f, 1.7f, 3.6f), new(x, 0.95f, 0), HullLook.Dull(s.Panel));
        p.Box(new(1.7f, 0.12f, 3.7f), new(x, 1.84f, 0), ViewStyle.Shop.MarsSteel);
    }

    private static void ReactorPanelLook(ReactorParts p, float w, float d, Vector3 at = default)
    {
        var s = ViewStyle.ReactorLook;
        var steel = ViewStyle.Shop.MarsSteel;
        bool alongZ = d >= w;
        float len = Mathf.Max(w, d) - 0.3f, h = 3.0f, foot = 0.45f;
        Vector3 L(float along, float y, float across) => at + (alongZ ? new Vector3(across, y, along) : new Vector3(along, y, across));
        Vector3 S(float along, float y, float across) => alongZ ? new Vector3(across, y, along) : new Vector3(along, y, across);
        // the footing and the A-frame stands every 4 m
        p.Box(S(len + 0.2f, 0.08f, 0.6f), L(0, 0.04f, 0), HullLook.Dull(s.Pad.Darkened(0.08f)));
        for (float a = -len / 2 + 0.3f; a <= len / 2; a += 4f)
        {
            p.Strut(L(a, 0.05f, -0.45f), L(a, foot + 0.1f, 0), 0.05f, steel);
            p.Strut(L(a, 0.05f, 0.45f), L(a, foot + 0.1f, 0), 0.05f, steel);
        }
        // the bottom manifold, the panel, its heat-pipe ribs both faces, the insulated header on top
        p.Cyl(0.1f, len, L(0, foot, 0), s.Coolant, 10, alongZ ? Vector3.Back : Vector3.Right);
        p.Box(S(len, h - foot - 0.2f, 0.05f), L(0, (h + foot) / 2 - 0.1f, 0), HullLook.Dull(s.Panel));
        for (float a = -len / 2 + 0.25f; a < len / 2; a += 0.5f)
            foreach (float side in new[] { -0.04f, 0.04f })
                p.Box(S(0.04f, h - foot - 0.2f, 0.03f), L(a, (h + foot) / 2 - 0.1f, side), s.Panel.Lightened(0.12f));
        p.Cyl(0.14f, len + 0.1f, L(0, h - 0.1f, 0), s.Coolant, 10, alongZ ? Vector3.Back : Vector3.Right);
        // the feeds down at the plant end (both ends: the panel does not know its side)
        foreach (float a in new[] { -len / 2 + 0.15f, len / 2 - 0.15f })
            p.Cyl(0.08f, h - foot - 0.1f, L(a, (h + foot) / 2, 0), s.Coolant, 8);
    }

    // ---- lamps ----------------------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeReactorLamp(ReactorForm form, float w, float d, int state, bool big)
    {
        var colour = ViewStyle.ReactorLook.Lamp[state];
        var at = new List<Vector3>();
        if (form == ReactorForm.Plant) PlantLampAt(at, w, d);
        else KilopowerLampAt(at, w, big ? -0.55f : 0f);
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            (UnitBox, new Transform3D(Basis.FromScale(new Vector3(form == ReactorForm.Plant ? 1.0f : 0.5f, 0.16f, 0.04f)), at[0]), colour),
            (LampBall, new Transform3D(Basis.FromScale(Vector3.One * (form == ReactorForm.Plant ? 0.32f : 0.24f)), at[1]), colour),
        };
        return MeshMerge.Build(parts);
    }

    private static readonly SphereMesh LampBall = new() { Radius = 0.5f, Height = 1f, RadialSegments = 10, Rings = 5 };

    // ---- the lander's reactor (tier 1) -----------------------------------------------------------------------------------------------------------

    private static readonly Vector3 LanderCore = new(0.6f, 1.0f, -6.6f);

    private static ArrayMesh? _landerReactor;

    private static ArrayMesh LanderReactorMesh()
    {
        if (_landerReactor != null) return _landerReactor;
        var p = new ReactorParts();
        var s = ViewStyle.ReactorLook;
        var c = LanderCore;
        // the truss from the drum's flank out to the stack's frame, and the frame's four legs
        foreach (float x in new[] { c.X - 0.7f, c.X + 0.7f })
        {
            p.Strut(new Vector3(x, 2.4f, -4.4f), new Vector3(x, 2.4f, c.Z + 0.7f), 0.07f, s.Truss);
            p.Strut(new Vector3(x, 0.6f, -4.5f), new Vector3(x, 2.4f, c.Z + 0.7f), 0.05f, s.Truss);
            foreach (float z in new[] { c.Z - 0.7f, c.Z + 0.7f })
            {
                p.Strut(new Vector3(x, 0.0f, z), new Vector3(x, 2.4f, z), 0.06f, s.Truss);
                p.Box(new Vector3(0.3f, 0.05f, 0.3f), new Vector3(x, 0.025f, z), s.TrussDark);
            }
        }
        p.Box(new Vector3(1.6f, 0.08f, 1.6f), new Vector3(c.X, 2.4f, c.Z), s.TrussDark);
        // the core at the foot, its reflector, the heat pipes up to the Stirling ring, the umbrella radiator on top (Kilopower's layout)
        p.Cyl(0.32f, 0.9f, c, s.Core, 16);
        p.Cyl(0.36f, 0.08f, c + new Vector3(0, -0.45f, 0), s.Shield, 16);
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.Pi / 3;
            p.Cyl(0.03f, 2.2f, c + new Vector3(0.18f * Mathf.Cos(a), 1.55f, 0.18f * Mathf.Sin(a)), s.Core, 5);
        }
        p.Cyl(0.5f, 0.35f, c + new Vector3(0, 2.75f, 0), s.Foil, 16);   // the Stirling ring
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Pi / 2;
            p.Cyl(0.11f, 0.5f, c + new Vector3(0.55f * Mathf.Cos(a), 2.75f, 0.55f * Mathf.Sin(a)), s.Foil.Darkened(0.1f), 8, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
        }
        p.Cyl(0.06f, 3.0f, c + new Vector3(0, 4.3f, 0), s.Truss, 6);
        ParasolRadiator(p, c + new Vector3(0, 5.3f, 0));
        // the shadow shield between the core and the drum: tungsten over lithium hydride, a hazard band across it
        p.Box(new Vector3(2.0f, 2.2f, 0.45f), new Vector3(c.X, 1.2f, c.Z + 1.05f), HullLook.Dull(s.Shield));
        p.Box(new Vector3(2.02f, 0.14f, 0.47f), new Vector3(c.X, 2.1f, c.Z + 1.05f), s.Hazard);
        // the orange cable up the truss into the hull
        p.Strut(new Vector3(c.X - 0.3f, 1.0f, c.Z + 0.4f), new Vector3(c.X - 0.3f, 2.3f, -4.45f), 0.05f, s.HighVolt);
        return _landerReactor = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static void ParasolRadiator(ReactorParts p, Vector3 hub)
    {
        var s = ViewStyle.ReactorLook;
        const int Fins = 12;
        const float Slope = 22f * Mathf.Pi / 180f, Inner = 0.22f, Length = 1.75f;
        var tips = new Vector3[Fins];
        for (int i = 0; i < Fins; i++)
        {
            float a = i * Mathf.Tau / Fins;
            var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var tangent = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
            var down = radial * Mathf.Cos(Slope) - Vector3.Up * Mathf.Sin(Slope);
            var normal = tangent.Cross(down);
            var root = hub + radial * Inner;
            var mid = root + down * (Length / 2);
            // the panel: narrow at the hub, a little wider at the tip (two boxes), so the twelve fan out with gaps between them
            p.Parts.Add((UnitBox, new Transform3D(new Basis(down * (Length * 0.5f), normal * 0.03f, tangent * 0.2f), root + down * (Length * 0.25f)), HullLook.Dull(s.Radiator)));
            p.Parts.Add((UnitBox, new Transform3D(new Basis(down * (Length * 0.5f), normal * 0.03f, tangent * 0.34f), root + down * (Length * 0.75f)), HullLook.Dull(s.Radiator)));
            p.Strut(root - Vector3.Up * 0.05f, root + down * Length - Vector3.Up * 0.05f, 0.022f, s.Truss);   // the heat pipe under the panel
            tips[i] = root + down * Length - Vector3.Up * 0.04f;
        }
        for (int i = 0; i < Fins; i++) p.Strut(tips[i], tips[(i + 1) % Fins], 0.015f, s.Truss);   // the rim
        p.Cyl(0.24f, 0.22f, hub, s.Foil, 12);              // the hub and its hinge ring
        p.Cyl(0.1f, 0.12f, hub + new Vector3(0, 0.17f, 0), s.Truss, 8);
    }

    private static readonly ArrayMesh?[] LanderLamps = new ArrayMesh?[3];

    public static ArrayMesh LanderReactorLamp(int state)
    {
        state = Math.Clamp(state, 0, 2);
        if (LanderLamps[state] is { } mesh) return mesh;
        var colour = ViewStyle.ReactorLook.Lamp[state switch { 0 => 2, 1 => 0, _ => 3 }];
        var c = LanderCore;
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            (UnitBox, new Transform3D(Basis.FromScale(new Vector3(0.6f, 0.16f, 0.04f)), new Vector3(c.X, 1.75f, c.Z + 0.8f)), colour),
            (LampBall, new Transform3D(Basis.FromScale(Vector3.One * 0.22f), c + new Vector3(0, 5.5f, 0)), colour),
        };
        return LanderLamps[state] = MeshMerge.Build(parts);
    }
}
