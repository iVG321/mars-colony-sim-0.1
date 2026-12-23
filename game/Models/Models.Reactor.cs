namespace MarsColony.View.Models;

/// The big fission plant (asset pass 7). The smaller reactors and the radiators are in Models.Painted.cs.
public static partial class Models
{
    private static readonly Dictionary<(float, float), ArrayMesh> FissionPlants = new();

    private static Model FissionPlant(float w, float d)
    {
        if (!FissionPlants.TryGetValue((w, d), out var mesh))
        {
            var p = new ReactorParts();
            FissionPlantLook(p, w, d, emplaced: true);
            FissionPlants[(w, d)] = mesh = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
        }
        var m = new Model();
        m.AddKitMesh(mesh, ViewStyle.PowerAmber, body: true);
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
                p.Cyl(r, 0.45f, new Vector3(0, 0.225f + 0.45f * i, 0), HullLook.Earthy(s.Berm.Darkened(0.04f * i)), 28, top: (r - 0.5f) / r);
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
}
