using Godot;

namespace MarsColony.View.Models;

/// <summary>The air chain's looks (12-19 air port): the oxygen makers, the atmosphere processor and gas works, the air plant, after the old
/// game's air pass (reference/old-view/Models.Air.cs, asset pass 8, Ivo 2026-12-06: one proper model per building, tier by tier), copied
/// across with its parts list and baked once per look and footprint, body only (as the reactor and battery ports). Two clean placeholders are
/// new here: the amine scrubber's outdoor box and the gas tank farm's cylinder row.</summary>
public static partial class Models
{
    public enum AirForm { Oxygen, OxygenDouble }

    private static readonly Dictionary<(AirForm, float, float), ArrayMesh> AirBodies = new();

    private static AirForm AirFormOf(string model) => model == "oxygen_unit_twin" ? AirForm.OxygenDouble : AirForm.Oxygen;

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
        OxygenUnitLook(p, w, d, twin: form == AirForm.OxygenDouble);
        YardPosts(p, w, d);
        var mesh = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
        if (p.Vents.Count > 0) VentsOf[mesh] = p.Vents;
        return mesh;
    }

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
}
