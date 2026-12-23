using Godot;

namespace MarsColony.View.Models;

/// <summary>The air chain's looks (12-19 air port): the oxygen makers, the atmosphere processor and gas works, the air plant, after the old
/// game's air pass (reference/old-view/Models.Air.cs, asset pass 8, Ivo 2026-12-06: one proper model per building, tier by tier), copied
/// across with its parts list and baked once per look and footprint, body only (as the reactor and battery ports). Two clean placeholders are
/// new here: the amine scrubber's outdoor box and the gas tank farm's cylinder row.</summary>
public static partial class Models
{
    public enum AirForm { Oxygen, OxygenDouble, OxygenWorks, Atmosphere, GasWorks, AirPlant, Amine, Tanks, WaterWorks }

    private static readonly Dictionary<(AirForm, float, float), ArrayMesh> AirBodies = new();

    private static AirForm AirFormOf(string model) => model switch
    {
        "oxygen_unit" => AirForm.Oxygen,
        "oxygen_unit_twin" => AirForm.OxygenDouble,
        "oxygen_works" => AirForm.OxygenWorks,
        "stack_skid" => AirForm.Atmosphere,
        "gas_works" => AirForm.GasWorks,
        "amine_scrubber" => AirForm.Amine,
        "gas_tanks" => AirForm.Tanks,
        "water_works" => AirForm.WaterWorks,
        _ => AirForm.AirPlant,
    };

    private static Model AirModel(string model, float w, float d, Color accent)
    {
        var form = AirFormOf(model);
        if (!AirBodies.TryGetValue((form, w, d), out var mesh)) AirBodies[(form, w, d)] = mesh = BakeAir(form, w, d);
        var m = new Model();
        m.AddKitMesh(mesh, accent, body: true);
        m.AddKitMesh(YardLamp(w, d), accent, body: false, lamp: true);
        return m;
    }

    // ---- parts ----------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<(int, int), CylinderMesh> AirCones = new();
    private static readonly SphereMesh AirBall = new() { Radius = 1f, Height = 2f, RadialSegments = 16, Rings = 8 };
    private static readonly SphereMesh AirDome = new() { Radius = 1f, Height = 1f, RadialSegments = 16, Rings = 4, IsHemisphere = true };

    private static readonly Dictionary<(float, float), ArrayMesh> YardLamps = new();

    /// <summary>The working light of an open-air machine: a flood on its south-west corner and a small red one on the north-east, so a running
    /// plant reads at night from across the base.</summary>
    private static ArrayMesh YardLamp(float w, float d)
    {
        if (YardLamps.TryGetValue((w, d), out var mesh)) return mesh;
        float h = Mathf.Clamp(Mathf.Max(w, d) * 0.45f, 1.7f, 3.6f);
        var p = new AirParts();
        p.Box(new Vector3(0.26f, 0.1f, 0.18f), new Vector3(-w / 2 + 0.16f, h, d / 2 - 0.14f), ViewStyle.Command.Flood, new Vector3(25, 0, 0));
        p.Ball(0.055f, new Vector3(w / 2 - 0.14f, h * 0.85f, -d / 2 + 0.14f), ViewStyle.Command.Beacon);
        return YardLamps[(w, d)] = MeshMerge.Build(p.Parts);
    }

    /// <summary>The posts that lamp stands on.</summary>
    private static void YardPosts(AirParts p, float w, float d)
    {
        float h = Mathf.Clamp(Mathf.Max(w, d) * 0.45f, 1.7f, 3.6f);
        p.Cyl(0.03f, h, new Vector3(-w / 2 + 0.16f, h / 2, d / 2 - 0.16f), ViewStyle.AirLook.Dark, 6);
        p.Cyl(0.022f, h * 0.83f, new Vector3(w / 2 - 0.14f, h * 0.415f, -d / 2 + 0.14f), ViewStyle.AirLook.Dark, 6);
    }

    /// Unit primitives in a parts list: boxes, cylinders and frustums, balls and domes, struts.
    private sealed class AirParts
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();
        public readonly List<(Vector3 At, float R)> Vents = new();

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
            Vents.Add((new Vector3(foot.X, topY + 0.1f, foot.Z), r));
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
            case AirForm.Oxygen: OxygenUnitLook(p, w, d, false); break;
            case AirForm.OxygenDouble: OxygenUnitLook(p, w, d, true); break;
            case AirForm.OxygenWorks: OxygenWorksLook(p, w, d); break;
            case AirForm.Atmosphere: AtmosphereLook(p, w, d, false); break;
            case AirForm.Amine: AmineBoxLook(p, w, d); break;
            case AirForm.Tanks: GasTanksLook(p, w, d); break;
            case AirForm.GasWorks: GasWorksLook(p, w, d); break;
            case AirForm.WaterWorks: WaterWorksLook(p, w, d, ViewStyle.Kit.Water); break;   // Models.Water.cs
            default: AirPlantLook(p, w, d); break;
        }
        YardPosts(p, w, d);
        var mesh = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
        if (p.Vents.Count > 0) VentsOf[mesh] = p.Vents;
        return mesh;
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

    /// <summary>A square case in dark corner posts and rails, a sheet a side set back between them.</summary>
    private static void FramedCase(AirParts p, Vector3 foot, float w, float h, float d, Color sheet, float post = 0.07f)
    {
        var f = ViewStyle.HullFrame;
        p.Box(new Vector3(w - 0.03f, h - 0.03f, d - 0.03f), foot + new Vector3(0, h / 2, 0), sheet);
        foreach (float x in Sides)
            foreach (float z in Sides)
                p.Box(new Vector3(post, h, post), foot + new Vector3(x * (w - post) / 2, h / 2, z * (d - post) / 2), f);
        foreach (float y in new[] { post / 2, h - post / 2 })
        {
            foreach (float z in Sides) p.Box(new Vector3(w - post, post, post * 0.96f), foot + new Vector3(0, y, z * (d - post) / 2), f);
            foreach (float x in Sides) p.Box(new Vector3(post * 0.96f, post, d - post), foot + new Vector3(x * (w - post) / 2, y, 0), f);
        }
    }

    /// <summary>The steel bed a machine was shipped on: two long beams on feet, cross members, a grating between. Returns its top.</summary>
    private static float SteelBed(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        var f = ViewStyle.HullFrame;
        const float deck = 0.24f;
        foreach (float z in Sides)
        {
            p.Box(new Vector3(w - 0.12f, 0.12f, 0.12f), new Vector3(0, deck - 0.06f, z * (d / 2 - 0.14f)), f);
            foreach (float x in Sides) { p.Box(new Vector3(0.24f, 0.04f, 0.24f), new Vector3(x * (w / 2 - 0.2f), 0.02f, z * (d / 2 - 0.14f)), f); p.Box(new Vector3(0.1f, 0.1f, 0.1f), new Vector3(x * (w / 2 - 0.2f), 0.08f, z * (d / 2 - 0.14f)), s.Steel); }
        }
        for (int i = 0; i < 4; i++) p.Box(new Vector3(0.1f, 0.1f, d - 0.36f), new Vector3((w - 0.3f) * (i / 3f - 0.5f), deck - 0.06f, 0), f);
        p.Box(new Vector3(w - 0.24f, 0.02f, d - 0.4f), new Vector3(0, deck - 0.005f, 0), s.Skid.Darkened(0.25f));
        return deck;
    }

    /// <summary>A big intake fan in its ring, facing south: a black well, its blades, the guard in front.</summary>
    private static void IntakeFan(AirParts p, Vector3 at, float r)
    {
        var s = ViewStyle.AirLook;
        p.Cyl(r, 0.06f, at + new Vector3(0, 0, 0.02f), ViewStyle.HullFrame, 24, Vector3.Back);
        p.Cyl(r * 0.88f, 0.02f, at + new Vector3(0, 0, 0.045f), s.Dark.Darkened(0.5f), 24, Vector3.Back);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 40f;
            var arm = new Basis(Vector3.Back, Mathf.DegToRad(a));
            p.Box(new Vector3(r * 0.20f, r * 0.66f, 0.012f), at + arm * new Vector3(0, r * 0.48f, 0) + new Vector3(0, 0, 0.062f), s.Seam, new Vector3(0, 0, a + 14f));
        }
        p.Cyl(r * 0.20f, 0.07f, at + new Vector3(0, 0, 0.06f), s.Steel, 14, Vector3.Back);
        foreach (float x in new[] { -0.5f, 0f, 0.5f }) p.Box(new Vector3(0.014f, 1.84f * r * Mathf.Sqrt(1 - x * x), 0.014f), at + new Vector3(x * r * 0.92f, 0, 0.10f), ViewStyle.HullFrame);
        p.Box(new Vector3(1.84f * r, 0.014f, 0.014f), at + new Vector3(0, 0, 0.105f), ViewStyle.HullFrame);
    }

    /// <summary>A pipe through a few points, a ball in each bend, a flange at each end.</summary>
    private static void PipeRun(AirParts p, float r, Color c, params Vector3[] at)
    {
        for (int i = 0; i + 1 < at.Length; i++)
        {
            p.Cyl(r, at[i].DistanceTo(at[i + 1]), (at[i] + at[i + 1]) / 2, c, 10, at[i + 1] - at[i]);
            if (i > 0) p.Ball(r * 1.12f, at[i], c);
        }
        p.Cyl(r * 1.6f, 0.035f, at[0], ViewStyle.HullFrame, 10, at[1] - at[0]);
        p.Cyl(r * 1.6f, 0.035f, at[^1], ViewStyle.HullFrame, 10, at[^1] - at[^2]);
    }

    /// <summary>The oxygen maker (after docs/art-target/oxygen_plant.png): a white case on a steel frame with a big fan drawing in Mars, the hot stack
    /// that splits its CO2 standing on top in gold foil, and the oxygen's bottle strapped beside it. The twin has a second of each.</summary>
    private static void OxygenUnitLook(AirParts p, float w, float d, bool twin)
    {
        var s = ViewStyle.AirLook;
        var f = ViewStyle.HullFrame;
        float deck = SteelBed(p, w, d);
        float side = 0.52f;                                        // the strip on the east for the bottles
        float cw = w - side - 0.24f, cd = d - 0.44f, ch = 1.18f, cx = -w / 2 + 0.12f + cw / 2, cz = -0.02f;
        FramedCase(p, new Vector3(cx, deck, cz), cw, ch, cd, s.Shell);
        float south = cz + cd / 2, top = deck + ch;
        int fans = twin ? 2 : 1;
        float bay = cw / fans, fr = Mathf.Min(bay, ch) / 2 - 0.13f;
        for (int n = 0; n < fans; n++) IntakeFan(p, new Vector3(cx - cw / 2 + bay * (n + 0.5f), deck + ch / 2 + 0.02f, south - 0.01f), fr);
        foreach (float x in Sides) p.Box(new Vector3(0.12f, 0.12f, 0.012f), new Vector3(cx + x * (cw / 2 - 0.13f), deck + 0.13f, south + 0.004f), s.Hazard);
        // the west side: a service door with its louvres and handle
        float west = cx - cw / 2;
        p.Box(new Vector3(0.02f, 0.84f, 0.62f), new Vector3(west - 0.005f, deck + 0.56f, cz + 0.18f), s.Shell.Darkened(0.10f));
        for (int i = 0; i < 5; i++) p.Box(new Vector3(0.03f, 0.03f, 0.46f), new Vector3(west - 0.015f, deck + 0.34f + i * 0.07f, cz + 0.18f), s.Dark);
        p.Box(new Vector3(0.04f, 0.14f, 0.03f), new Vector3(west - 0.03f, deck + 0.82f, cz + 0.40f), s.Dark);
        p.Box(new Vector3(0.03f, 0.10f, 0.20f), new Vector3(west - 0.012f, deck + 0.88f, cz + 0.10f), s.Accent);
        // on top: the hot stack in its foil on a dark collar, with the exhaust's pipe out of it; hatches beside it
        for (int n = 0; n < fans; n++)
        {
            var hot = new Vector3(cx - cw / 2 + bay * (n + 0.5f) - 0.12f, top, cz - 0.24f);
            p.Cyl(0.30f, 0.07f, hot + new Vector3(0, 0.035f, 0), f, 18);
            p.Cyl(0.23f, 0.40f, hot + new Vector3(0, 0.27f, 0), s.GoldDark, 18);
            for (int i = 0; i < 3; i++) p.Cyl(0.245f, 0.03f, hot + new Vector3(0, 0.13f + i * 0.13f, 0), f, 18);
            p.Cyl(0.26f, 0.06f, hot + new Vector3(0, 0.50f, 0), f, 18);
            p.Stack(0.055f, hot + new Vector3(0, 0.5f, 0), 2.35f, s.CoBand);
            p.Box(new Vector3(0.40f, 0.04f, 0.32f), new Vector3(hot.X + 0.12f, top + 0.02f, cz + 0.36f), s.Shell.Darkened(0.12f));
            for (int i = 0; i < 4; i++) p.Box(new Vector3(0.32f, 0.02f, 0.03f), new Vector3(hot.X + 0.12f, top + 0.05f, cz + 0.27f + i * 0.06f), s.Dark);
        }
        p.Cyl(0.015f, 0.7f, new Vector3(west + 0.12f, top + 0.35f, cz + cd / 2 - 0.12f), s.Steel, 5);
        // the oxygen: a bottle a case, standing in its cradle, straps round it, a valve on its crown, and the pipe down from the stack
        float bx = w / 2 - 0.12f - 0.21f;
        for (int n = 0; n < fans; n++)
        {
            float z = twin ? (n == 0 ? 0.40f : -0.34f) : 0.30f;
            var foot = new Vector3(bx, deck + 0.10f, z);
            p.Cyl(0.22f, 0.10f, new Vector3(bx, deck + 0.05f, z), f, 16);
            p.Cyl(0.20f, 0.92f, foot + new Vector3(0, 0.46f, 0), s.Shell, 18);
            p.Dome(0.20f, foot + new Vector3(0, 0.92f, 0), s.Shell);
            p.Cyl(0.206f, 0.12f, foot + new Vector3(0, 0.70f, 0), s.OxygenBand, 18);
            foreach (float y in new[] { 0.22f, 0.52f }) p.Cyl(0.212f, 0.045f, foot + new Vector3(0, y, 0), f, 18);
            p.Cyl(0.05f, 0.12f, foot + new Vector3(0, 1.14f, 0), s.Steel, 8);
            p.Cyl(0.075f, 0.025f, foot + new Vector3(0, 1.21f, 0), s.Hazard, 10);
            p.Box(new Vector3(0.10f, 0.05f, 0.05f), new Vector3(bx - 0.23f, deck + 0.62f, z), f);
            PipeRun(p, 0.04f, s.Steel, new Vector3(cx + cw / 2 - 0.2f, top + 0.02f, z - 0.12f), new Vector3(cx + cw / 2 - 0.2f, top + 0.2f, z - 0.12f), new Vector3(bx, top + 0.2f, z - 0.12f), new Vector3(bx, deck + 1.16f, z - 0.02f));
        }
        // the compressor behind it, and the pipes along the foot of the case
        if (!twin)
        {
            var c = new Vector3(bx, deck + 0.24f, -0.42f);
            p.Cyl(0.18f, 0.46f, c, s.Machine, 14, Vector3.Back);
            foreach (float z in Sides) p.Cyl(0.20f, 0.05f, c + new Vector3(0, 0, z * 0.2f), f, 14, Vector3.Back);
            PipeRun(p, 0.045f, s.Steel, c + new Vector3(0, 0.16f, 0), c + new Vector3(0, 0.42f, 0), new Vector3(cx + cw / 2 - 0.02f, c.Y + 0.42f, c.Z));
        }
        PipeRun(p, 0.035f, s.Steel, new Vector3(west + 0.25f, deck + 0.10f, south + 0.08f), new Vector3(bx, deck + 0.10f, south + 0.08f), new Vector3(bx, deck + 0.10f, twin ? 0.62f : 0.5f));
    }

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
        float deck = SteelBed(p, w, d);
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
        FramedCase(p, cb, 0.66f, 0.64f, 0.60f, s.Frost, 0.055f);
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
        foreach (float xx in new[] { 0.18f - w * 0.31f, 0.18f + w * 0.31f }) p.Box(new Vector3(0.07f, ry + 1.14f, 0.09f), new Vector3(xx, (ry + 1.14f) / 2, -d / 2 + 0.12f), ViewStyle.HullFrame);
        foreach (float yy in new[] { ry, ry + 1.1f }) p.Box(new Vector3(w * 0.62f, 0.07f, 0.08f), new Vector3(0.18f, yy, -d / 2 + 0.12f), ViewStyle.HullFrame);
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

    // ---- the two new placeholders ---------------------------------------------------------------------------------------------------------

    /// <summary>The amine scrubber (2 x 2 m): two gold amine beds standing on the skid, the blower drum between them, the vacuum dump stack
    /// and the insulated duct to the base's air.</summary>
    private static void AmineBoxLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        foreach (float x in new[] { -w / 2 + 0.45f, w / 2 - 0.45f })
        {
            p.Cyl(0.26f, 1.2f, new Vector3(x, deck + 0.6f, -0.2f), s.Gold, 16);
            p.Cyl(0.28f, 0.06f, new Vector3(x, deck + 1.2f, -0.2f), s.GoldDark, 16);
            p.Cyl(0.28f, 0.06f, new Vector3(x, deck + 0.05f, -0.2f), s.GoldDark, 16);
            p.Dome(0.26f, new Vector3(x, deck + 1.2f, -0.2f), s.Gold);
        }
        p.Box(new Vector3(w - 1.4f, 0.1f, 0.12f), new Vector3(0, deck + 1.35f, -0.2f), s.Steel);   // the valve manifold over the beds
        p.Cyl(0.2f, 0.4f, new Vector3(0, deck + 0.35f, 0.25f), s.Machine, 14, Vector3.Back);   // the blower
        p.Box(new Vector3(0.62f, 0.5f, 0.4f), new Vector3(0, deck + 0.25f, d / 2 - 0.3f), s.Shell);   // the controller
        p.Box(new Vector3(0.16f, 0.1f, 0.02f), new Vector3(0.12f, deck + 0.38f, d / 2 - 0.09f), s.Accent);
        p.Stack(0.05f, new Vector3(0, deck, -d / 2 + 0.2f), 1.9f, s.CoBand);   // the CO2 dump to vacuum
        p.Strut(new Vector3(0, deck + 0.35f, 0.05f), new Vector3(w / 2 - 0.05f, deck + 0.35f, 0.05f), 0.09f, s.Shell);   // the duct to the base
    }

    /// <summary>The gas tank farm: a row of white O2 cylinders (teal bands) and a pair of buffer gas cylinders (grey bands) lying on cradles,
    /// with the regulator box at one end.</summary>
    private static void GasTanksLook(AirParts p, float w, float d)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        int n = Mathf.Max(3, (int)(d / 0.7f));
        float r = Mathf.Min(0.3f, d / n * 0.42f), len = w - 1.1f, x0 = -w / 2 + 0.25f + len / 2;
        for (int i = 0; i < n; i++)
        {
            float z = -d / 2 + (i + 0.5f) * d / n;
            bool buffer = i >= n - 2;
            var c = new Vector3(x0, deck + 0.12f + r, z);
            p.Cyl(r, len, c, s.Shell, 16, Vector3.Right);
            p.Ball(r, c + new Vector3(len / 2, 0, 0), s.Shell);
            p.Ball(r, c - new Vector3(len / 2, 0, 0), s.Shell);
            p.Cyl(r + 0.012f, 0.14f, c + new Vector3(len * 0.3f, 0, 0), buffer ? s.BufferBand : s.OxygenBand, 16, Vector3.Right);
            foreach (float x in new[] { -len * 0.3f, len * 0.3f }) p.Box(new Vector3(0.1f, 0.14f, r * 1.8f), new Vector3(x0 + x, deck + 0.07f, z), s.Dark);
        }
        var reg = new Vector3(w / 2 - 0.35f, deck, 0);
        p.Box(new Vector3(0.45f, 0.8f, 0.6f), reg + new Vector3(0, 0.4f, 0), s.Shell);
        p.Box(new Vector3(0.02f, 0.12f, 0.2f), reg + new Vector3(0.23f, 0.55f, 0), s.Accent);
        p.Strut(reg + new Vector3(0, 0.7f, 0), reg + new Vector3(0, 1.3f, 0), 0.03f, s.Steel);
    }
}
