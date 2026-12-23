using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>A part of an upgrade that moves: it hangs at Pivot (in the frame of the part On, or of the upgrade itself: -1) and turns about Axis by Angle(turns run so far).
/// Its mesh is in its own frame.</summary>
public sealed record UpgradeMove(ModelPart Part, int On, Vector3 Pivot, Vector3 Axis, Func<float, float> Angle);

/// <summary>What an upgrade looks like on one kind of building, in that building's frame: what stands still and what moves.</summary>
public sealed class UpgradeModel
{
    public readonly Model Still = new();
    public readonly List<UpgradeMove> Moves = new();
    public Transform3D Place = Transform3D.Identity;
    /// <summary>How far from the building's middle it gets, m.</summary>
    public float ReachM;

    /// <summary>Where the moving parts are after so many turns (building frame).</summary>
    public void At(float turned, Transform3D[] pose)
    {
        for (int i = 0; i < Moves.Count; i++)
        {
            var m = Moves[i];
            pose[i] = (m.On < 0 ? Place : pose[m.On]) * new Transform3D(new Basis(m.Axis, m.Angle(turned)), m.Pivot);
        }
    }
}

/// <summary>The upgrades (data/upgrades.json, "look"): a model each, so one is told from the other from across the base. Each stands on a small bed of its own or
/// lies on its building's hull; where, and how big, is in the data.</summary>
public static partial class Models
{
    static readonly Color UpRed = new(0.70f, 0.15f, 0.06f), UpGreen = new(0.13f, 0.34f, 0.27f), UpBrass = new(0.80f, 0.56f, 0.20f), UpFoil = new(0.88f, 0.87f, 0.84f),
        UpCopper = new(0.80f, 0.40f, 0.18f), UpBrickA = new(0.55f, 0.24f, 0.14f, HullLook.Matte), UpBrickB = new(0.43f, 0.18f, 0.11f, HullLook.Matte), UpSalt = new(0.93f, 0.92f, 0.90f, HullLook.Matte);

    /// <summary>What a look is built with: its parts, what moves, and the numbers its place in the data has.</summary>
    private sealed class FitBuild(IReadOnlyDictionary<string, double> at, float h, Func<Model> host)
    {
        public readonly KitParts P = new(UpRed);
        public readonly List<(KitParts Parts, int On, Vector3 Pivot, Vector3 Axis, Func<float, float> Angle)> Moves = new();
        /// <summary>The building's height, and its own model (for what goes by its furniture).</summary>
        public readonly float HostH = h;
        public readonly Func<Model> Host = host;
        public float N(string key, float or = 0) => at.TryGetValue(key, out double v) ? (float)v : or;

        /// <summary>A loose part: build it round the origin of the parts it gives back.</summary>
        public KitParts Loose(Vector3 pivot, Vector3 axis, Func<float, float> angle, int on = -1)
        {
            var parts = new KitParts(UpRed);
            Moves.Add((parts, on, pivot, axis, angle));
            return parts;
        }
    }

    /// <summary>An upgrade's model on this kind of building. A name the view does not know stops the game at once, with the name.</summary>
    public static UpgradeModel Upgrade(UpgradeDef u, BuildingDef on, float h, Func<Model> host)
    {
        var look = u.Look ?? throw new DataException($"upgrades.json: {u.Id} has no look");
        var f = new FitBuild(look.On[on.Id], h, host);
        Action<FitBuild> build = look.Model switch
        {
            "motor" => FitMotor,
            "gears" => FitGears,
            "arm" => FitArm,
            "hood" => FitHood,
            _ => throw new DataException($"upgrades.json: {u.Id}: no look is called '{look.Model}'"),
        };
        build(f);
        float size = f.N("size", 1);
        var place = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(f.N("turn"))) * Basis.FromScale(Vector3.One * size), new Vector3(f.N("x"), f.N("y"), f.N("z")));
        var m = new UpgradeModel { Place = place };
        bool roof = f.N("roof") > 0;   // it stands on the roof, and goes with it
        void Take(List<(Mesh, Transform3D, Color)> parts, PartLayer layer, bool inRoof)
        {
            if (parts.Count > 0) m.Still.Parts.Add(new ModelPart(MeshMerge.Build(parts.Select(p => (p.Item1, place * p.Item2, p.Item3)).ToList()), Transform3D.Identity, null, layer, 0f, inRoof));
        }
        Take(f.P.Parts.Concat(f.P.Lit).ToList(), roof ? PartLayer.Roof : PartLayer.Body, roof);
        Take(f.P.Roof.Concat(f.P.RoofLit).ToList(), PartLayer.Roof, true);
        Take(f.P.Inside, PartLayer.Floor, false);
        Take(f.P.Windows, PartLayer.Window, roof || f.P.Roof.Count > 0);
        Take(f.P.Lamps, PartLayer.Lamp, roof);
        foreach (var (parts, onto, pivot, axis, angle) in f.Moves)
            m.Moves.Add(new UpgradeMove(new ModelPart(MeshMerge.Build(parts.Parts.Concat(parts.Lit).ToList()), Transform3D.Identity, null, roof ? PartLayer.Roof : PartLayer.Body, 0f, roof), onto, pivot, axis.Normalized(), angle));
        foreach (var p in m.Still.Parts) { var box = p.Mesh.GetAabb(); for (int i = 0; i < 8; i++) m.ReachM = Mathf.Max(m.ReachM, (box.GetEndpoint(i) with { Y = 0 }).Length()); }
        m.ReachM += 2;
        return m;
    }

    static void FitBed(KitParts p, float w, float d)
    {
        foreach (float s in Sides) p.Box(w, 0.14f, 0.12f, 0, 0.09f, s * (d / 2 - 0.08f), ViewStyle.HullFrame);
        p.Box(w - 0.1f, 0.05f, d - 0.1f, 0, 0.15f, 0, ViewStyle.AirLook.Skid.Darkened(0.25f));
    }

    /// <summary>Hard drive: a red finned motor as big as a colonist, its shaft into the machine, a fan on top that never stops while it works.</summary>
    private static void FitMotor(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit; var along = new Vector3(0, 0, 90);
        FitBed(p, 1.9f, 1.15f);
        foreach (float x in Sides) p.Box(0.22f, 0.36f, 0.9f, x * 0.42f, 0.33f, 0, ViewStyle.HullFrame);
        p.Cyl(0.44f, 1.2f, 0.05f, 0.74f, 0, UpRed, along, seg: 24);
        for (int i = 0; i < 7; i++) p.Cyl(0.52f, 0.045f, -0.36f + i * 0.14f, 0.74f, 0, UpRed.Darkened(0.35f), along, seg: 24);
        p.Cyl(0.40f, 0.16f, 0.73f, 0.74f, 0, k.Steel, along, seg: 20);
        p.Cyl(0.13f, 0.75f, -0.85f, 0.74f, 0, k.Steel, along, seg: 12);
        foreach (float x in new[] { -0.72f, -0.80f }) p.Cyl(0.27f, 0.05f, x, 0.74f, 0, k.Dark, along, seg: 16);
        p.Box(0.42f, 0.26f, 0.12f, 0.2f, 0.78f, 0.52f, k.Pale);   // the terminal box and its cable
        p.Pipe(0.045f, WorksBlack, new Vector3(0.2f, 0.68f, 0.56f), new Vector3(0.2f, 0.2f, 0.56f), new Vector3(-0.85f, 0.2f, 0.56f));
        // the fan on its plenum
        p.Box(0.9f, 0.16f, 0.8f, 0.05f, 1.24f, 0, ViewStyle.HullFrame);
        p.Cyl(0.56f, 0.24f, 0.05f, 1.42f, 0, k.Pale, seg: 24);
        p.Cyl(0.58f, 0.05f, 0.05f, 1.54f, 0, UpRed, seg: 24);
        p.Cyl(0.51f, 0.02f, 0.05f, 1.565f, 0, WorksBlack, seg: 24);
        var fan = f.Loose(new Vector3(0.05f, 1.59f, 0), Vector3.Up, t => -t * Mathf.Tau);
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.Tau * i / 5;
            fan.Box(0.38f, 0.02f, 0.20f, Mathf.Cos(a) * 0.28f, 0.02f, -Mathf.Sin(a) * 0.28f, UpFoil, new Vector3(22, Mathf.RadToDeg(a), 0));
        }
        fan.Cyl(0.11f, 0.09f, 0, 0.03f, 0, UpRed, seg: 12);
    }

    /// <summary>A gear lying flat round the origin: teeth, a dished web and its spokes.</summary>
    static void Cog(KitParts p, float r, int teeth, float thick, Color c)
    {
        float tooth = Mathf.Tau * r / teeth * 0.5f;
        p.Cyl(r - 0.06f, thick, 0, 0, 0, c, seg: 28);
        for (int i = 0; i < teeth; i++)
        {
            float a = Mathf.Tau * i / teeth;
            p.Box(0.16f, thick, tooth, Mathf.Cos(a) * (r - 0.01f), 0, -Mathf.Sin(a) * (r - 0.01f), c, new Vector3(0, Mathf.RadToDeg(a), 0));
        }
        if (r > 0.45f)
        {
            p.Cyl(r - 0.17f, 0.01f, 0, thick / 2 + 0.002f, 0, WorksBlack, seg: 24);
            for (int i = 0; i < 5; i++) { float a = Mathf.Tau * i / 5; p.Box(r - 0.2f, 0.05f, 0.11f, Mathf.Cos(a) * (r - 0.2f) / 2, thick / 2 + 0.02f, -Mathf.Sin(a) * (r - 0.2f) / 2, c, new Vector3(0, Mathf.RadToDeg(a), 0)); }
        }
        p.Cyl(r * 0.24f, thick + 0.16f, 0, 0.04f, 0, ViewStyle.Kit.Steel, seg: 14);
    }

    /// <summary>Easy gears: an open green gearbox, a big brass wheel going round slowly against a small steel one.</summary>
    private static void FitGears(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        const float big = 0.72f, small = 0.36f, y = 0.86f, bx = -0.32f;
        float sx = bx + big + small - 0.02f;
        FitBed(p, 2.3f, 1.5f);
        p.Box(2.0f, 0.42f, 1.25f, 0.02f, 0.38f, 0, UpGreen);
        p.Box(2.12f, 0.07f, 1.37f, 0.02f, 0.62f, 0, UpGreen.Lightened(0.12f));
        p.Cyl(0.30f, 0.16f, bx, 0.72f, 0, ViewStyle.HullFrame, seg: 16);
        p.Cyl(0.20f, 0.16f, sx, 0.72f, 0, ViewStyle.HullFrame, seg: 14);
        for (int i = 0; i < 4; i++) p.Box(0.06f, 0.30f, 0.04f, -0.75f + i * 0.5f, 0.38f, 0.64f, UpGreen.Darkened(0.35f));
        p.Cyl(0.12f, 0.6f, -1.2f, 0.42f, 0, k.Steel, new Vector3(0, 0, 90), seg: 12);
        p.Cyl(0.06f, 0.10f, 0.72f, 0.46f, 0.66f, UpBrass, new Vector3(90, 0, 0), seg: 12);   // the oil glass
        Cog(f.Loose(new Vector3(bx, y, 0), Vector3.Up, t => t * Mathf.Tau), big, 20, 0.15f, UpBrass);
        Cog(f.Loose(new Vector3(sx, y, 0), Vector3.Up, t => -t * 2 * Mathf.Tau + Mathf.Pi / 10), small, 10, 0.17f, k.Steel.Lightened(0.15f));
    }

    /// <summary>There, a wait, back, a wait: -1 to 1 over a turn.</summary>
    static float ThereAndBack(float t)
    {
        t = Mathf.PosMod(t, 1);
        return t < 0.18f ? -1 : t < 0.5f ? Mathf.SmoothStep(0.18f, 0.5f, t) * 2 - 1 : t < 0.68f ? 1 : 1 - 2 * Mathf.SmoothStep(0.68f, 1f, t);
    }

    /// <summary>Loading arm: a yellow arm twice a colonist's height on a post, swinging from its bin to the machine with a piece in its claw.</summary>
    private static void FitArm(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit; var yellow = ViewStyle.Shop.Crane;
        p.Cyl(0.56f, 0.12f, 0, 0.06f, 0, ViewStyle.HullFrame, seg: 18);
        p.Cyl(0.32f, 0.62f, 0, 0.42f, 0, k.Pale, seg: 18);
        p.Cyl(0.335f, 0.12f, 0, 0.60f, 0, WorksBlack, seg: 18);
        // the bin it takes from, at one end of its swing
        float swing = Mathf.DegToRad(f.N("swing", 65)), far = 1.42f;
        p.Bin(0.75f, 0.42f, 0.75f, Mathf.Cos(swing) * far, 0, Mathf.Sin(swing) * far, k.Steel, WorksSoil);
        // the swing, dipping at each end
        var turret = f.Loose(new Vector3(0, 0.74f, 0), Vector3.Up, t => swing * ThereAndBack(t));
        turret.Cyl(0.36f, 0.22f, 0, 0.11f, 0, yellow, seg: 18);
        foreach (float s in Sides) turret.Box(0.30f, 0.50f, 0.08f, 0, 0.42f, s * 0.19f, yellow);
        turret.Beam(new Vector3(0, 0.45f, 0), new Vector3(-0.38f, 1.85f, 0), 0.24f, yellow);
        turret.Beam(new Vector3(0.18f, 0.35f, 0), new Vector3(-0.20f, 1.35f, 0), 0.08f, k.Steel);   // its ram
        turret.Cyl(0.20f, 0.34f, -0.38f, 1.85f, 0, ViewStyle.HullFrame, new Vector3(90, 0, 0), seg: 14);
        turret.Box(0.34f, 0.26f, 0.30f, -0.66f, 1.80f, 0, ViewStyle.HullFrame);   // the counterweight
        var arm = f.Loose(new Vector3(-0.38f, 1.85f, 0), Vector3.Back, t => -Mathf.DegToRad(6 + 24 * Mathf.Pow(Mathf.Abs(ThereAndBack(t)), 6)), on: 0);
        arm.Box(1.75f, 0.19f, 0.18f, 0.86f, 0, 0, yellow);
        arm.Box(0.30f, 0.21f, 0.20f, 0.55f, 0, 0, WorksBlack);
        arm.Box(0.13f, 0.55f, 0.13f, 1.72f, -0.24f, 0, k.Steel);
        foreach (float s in Sides) arm.Box(0.20f, 0.30f, 0.05f, 1.72f, -0.60f, s * 0.15f, ViewStyle.HullFrame, new Vector3(s * 14, 0, 0));
        arm.Box(0.46f, 0.17f, 0.20f, 1.72f, -0.70f, 0, ViewStyle.Shop.MarsSteel.Lightened(0.1f));
    }

    /// <summary>Furnace hood: brick courses round the hot end, a cap of bright foil strapped over them. r: round one; w and d: a square one.</summary>
    private static void FitHood(FitBuild f)
    {
        var p = f.P;
        float r = f.N("r"), w = f.N("w"), d = f.N("d"), h = f.N("h"), cap = f.N("cap");
        int courses = Math.Max(3, (int)Mathf.Round(h / 0.17f));
        for (int i = 0; i < courses; i++)
        {
            var c = i % 2 == 0 ? UpBrickA : UpBrickB;
            float y = h * (i + 0.5f) / courses, inset = i % 2 * 0.03f, t = h / courses - 0.012f;
            if (r > 0) p.Cyl(r - inset, t, 0, y, 0, c, seg: 16);
            else
            {
                foreach (float s in Sides) { p.Box(w - inset, t, 0.14f, 0, y, s * (d / 2 - 0.07f), c); p.Box(0.14f, t, d - inset, s * (w / 2 - 0.07f), y, 0, c); }
            }
        }
        if (r > 0)
        {
            p.Cyl(r + 0.05f, 0.09f, 0, h + 0.03f, 0, ViewStyle.HullFrame, seg: 16);
            p.Cyl(r + 0.02f, cap, 0, h + 0.07f + cap / 2, 0, UpFoil, topR: f.N("top", r * 0.5f), seg: 12);
            for (int i = 0; i < 6; i++)   // the straps down the foil
            {
                float a = Mathf.Tau * (i + 0.5f) / 6, top = f.N("top", r * 0.5f) + 0.02f;
                p.Beam(new Vector3(Mathf.Cos(a) * (r + 0.03f), h + 0.09f, Mathf.Sin(a) * (r + 0.03f)), new Vector3(Mathf.Cos(a) * top, h + 0.08f + cap, Mathf.Sin(a) * top), 0.05f, ViewStyle.HullBand);
            }
        }
        else
            foreach (float s in Sides)
            {
                p.Box(w + 0.06f, cap, 0.20f, 0, h + cap / 2, s * (d / 2 - 0.08f), UpFoil);
                p.Box(0.20f, cap, d + 0.06f, s * (w / 2 - 0.08f), h + cap / 2, 0, UpFoil);
                foreach (float e in new[] { -0.3f, 0.3f }) { p.Box(0.07f, cap + 0.03f, 0.23f, e * w, h + cap / 2, s * (d / 2 - 0.08f), ViewStyle.HullBand); p.Box(0.23f, cap + 0.03f, 0.07f, s * (w / 2 - 0.08f), h + cap / 2, e * d, ViewStyle.HullBand); }
            }
    }
}
