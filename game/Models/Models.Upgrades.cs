using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>A part of an upgrade that moves: it hangs at Pivot (in the frame of the part On, or of the upgrade itself: -1) and turns about Axis by Angle(turns run so far).
/// Its mesh is in its own frame.</summary>
public sealed record UpgradeMove(ModelPart Part, Transform3D Place, int On, Vector3 Pivot, Vector3 Axis, Func<float, float> Angle);

/// <summary>What an upgrade looks like on one kind of building, in that building's frame: what stands still and what moves.</summary>
public sealed class UpgradeModel
{
    public readonly Model Still = new();
    public readonly List<UpgradeMove> Moves = new();
    /// <summary>How far from the building's middle it gets, m.</summary>
    public float ReachM;

    /// <summary>Where the moving parts are after so many turns (building frame).</summary>
    public void At(float turned, Transform3D[] pose)
    {
        for (int i = 0; i < Moves.Count; i++)
        {
            var m = Moves[i];
            pose[i] = (m.On < 0 ? m.Place : pose[m.On]) * new Transform3D(new Basis(m.Axis, m.Angle(turned)), m.Pivot);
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
    private sealed class FitBuild(IReadOnlyDictionary<string, double> at, BuildingDef on, float h, Func<Model> host, int beside)
    {
        /// <summary>The long sides a room stands at (1 north, 2 south), for an airlock.</summary>
        public readonly int Beside = beside;
        public readonly KitParts P = new(UpRed);
        public readonly List<(KitParts Parts, int On, Vector3 Pivot, Vector3 Axis, Func<float, float> Angle)> Moves = new();
        /// <summary>Lamps that go with the roof, on a look whose other lamps stay.</summary>
        public readonly List<(Mesh, Transform3D, Color)> RoofLamps = new();
        public readonly BuildingDef On = on;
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

    public static void CheckLook(UpgradeDef u) { if (u.Look.Model is not ("bags" or "banks")) Builder(u); }

    static Action<FitBuild> Builder(UpgradeDef u) => u.Look.Model switch
    {
        "motor" => FitMotor,
        "gears" => FitGears,
        "arm" => FitArm,
        "robot" => FitRobot,
        "hood" => FitHood,
        "still" => FitStill,
        "bunks" => FitBunks,
        "liner" => FitLiner,
        "lamps" => FitLamps,
        "control_room" => FitControlRoom,
        "wings" => FitWings,
        "film" => FitFilm,
        "beds" => FitBeds,
        "seals" => FitSeals,
        "spring_beds" => FitSpringBeds,
        "long_table" => FitLongTable,
        "suit_rack" => FitSuitRack,
        "sauna" => FitSauna,
        "table_football" => FitTableFootball,
        _ => throw new DataException($"upgrades.json: {u.Id}: no look is called '{u.Look.Model}'"),
    };

    /// <summary>An upgrade's model on this kind of building.</summary>
    public static UpgradeModel Upgrade(UpgradeDef u, BuildingDef on, float h, Func<Model> host, int beside = 0)
    {
        var look = u.Look;
        if (look.Model == "banks") return new UpgradeModel();   // dirt only: View/Banks.cs draws it
        if (look.Model == "bags") return BagsOn(u, on, h, host);
        var f = new FitBuild(look.On[on.Id], on, h, host, beside);
        Builder(u)(f);
        var m = new UpgradeModel();
        bool roof = f.N("roof") > 0;   // it stands on the roof, and goes with it
        Put("", roof ? PartLayer.Roof : PartLayer.Body, roof);
        if (f.N("in_size") > 0) Put("in_", PartLayer.Floor, false);   // and what shows of it with the roof off
        void Put(string where, PartLayer layer, bool inRoof)
        {
            var place = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(f.N(where + "turn"))) * Basis.FromScale(Vector3.One * f.N(where + "size", 1)), new Vector3(f.N(where + "x"), f.N(where + "y"), f.N(where + "z")));
            void Take(List<(Mesh, Transform3D, Color)> parts, PartLayer to, bool hides)
            {
                if (parts.Count > 0) m.Still.Parts.Add(new ModelPart(MeshMerge.Build(parts.Select(p => (p.Item1, place * p.Item2, p.Item3)).ToList()), Transform3D.Identity, null, to, 0f, hides));
            }
            Take(f.P.Parts.Concat(f.P.Lit).ToList(), layer, inRoof);
            Take(f.P.Lamps, PartLayer.Lamp, inRoof);
            Take(f.P.Windows, PartLayer.Window, inRoof || f.P.Roof.Count > 0);
            if (where.Length == 0)
            {
                Take(f.P.Roof.Concat(f.P.RoofLit).ToList(), PartLayer.Roof, true);
                Take(f.P.Inside, PartLayer.Floor, false);
                Take(f.RoofLamps, PartLayer.Lamp, true);
            }
            int first = m.Moves.Count;
            foreach (var (parts, onto, pivot, axis, angle) in f.Moves)
                m.Moves.Add(new UpgradeMove(new ModelPart(MeshMerge.Build(parts.Parts.Concat(parts.Lit).ToList()), Transform3D.Identity, null, layer, 0f, inRoof), place, onto < 0 ? -1 : first + onto, pivot, axis.Normalized(), angle));
        }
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

    /// <summary>Robotics kit: a pale cabinet, a mast with two camera eyes that look about, and one slim arm that reaches over to the machine (its x) and back.</summary>
    private static void FitRobot(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        FitBed(p, 1.3f, 1.1f);
        p.Box(0.52f, 0.80f, 0.62f, -0.30f, 0.57f, 0, k.Pale);
        p.Box(0.54f, 0.08f, 0.64f, -0.30f, 0.83f, 0, UpRed);
        p.Box(0.02f, 0.44f, 0.42f, -0.57f, 0.50f, 0, WorksBlack);
        p.Cyl(0.05f, 0.95f, -0.38f, 1.42f, -0.16f, k.Steel, seg: 10);
        p.Cyl(0.20f, 0.34f, 0.32f, 0.34f, 0, k.Dark, seg: 16);
        p.Pipe(0.035f, WorksBlack, new Vector3(-0.05f, 0.45f, 0.18f), new Vector3(0.10f, 0.24f, 0.22f), new Vector3(0.28f, 0.30f, 0.14f));
        // the head: it looks at the machine, then round the yard
        var head = f.Loose(new Vector3(-0.38f, 1.98f, -0.16f), Vector3.Up, t => 0.9f * ThereAndBack(t + 0.3f));
        head.Box(0.24f, 0.17f, 0.42f, 0, 0, 0, k.Pale);
        foreach (float s in Sides) { head.Cyl(0.065f, 0.06f, 0.14f, 0, s * 0.11f, WorksBlack, new Vector3(0, 0, 90), seg: 14); head.Cyl(0.035f, 0.02f, 0.175f, 0, s * 0.11f, MetalPaint.Teal, new Vector3(0, 0, 90), seg: 10); }
        // the arm
        var turret = f.Loose(new Vector3(0.32f, 0.52f, 0), Vector3.Up, t => 1.0f * ThereAndBack(t));
        turret.Cyl(0.17f, 0.16f, 0, 0.08f, 0, k.Pale, seg: 16);
        turret.Beam(new Vector3(0, 0.12f, 0), new Vector3(0.16f, 0.92f, 0), 0.14f, k.Pale);
        turret.Cyl(0.11f, 0.22f, 0.16f, 0.92f, 0, UpRed, new Vector3(90, 0, 0), seg: 14);
        var arm = f.Loose(new Vector3(0.16f, 0.92f, 0), Vector3.Back, t => -Mathf.DegToRad(4 + 26 * Mathf.Pow(Mathf.Abs(ThereAndBack(t)), 6)), on: 1);
        arm.Box(0.92f, 0.10f, 0.10f, 0.46f, 0, 0, k.Pale);
        arm.Cyl(0.08f, 0.16f, 0.92f, 0, 0, WorksBlack, new Vector3(90, 0, 0), seg: 12);
        arm.Box(0.08f, 0.26f, 0.08f, 0.92f, -0.15f, 0, k.Steel);
        foreach (float s in Sides) arm.Box(0.07f, 0.16f, 0.03f, 0.92f, -0.34f, s * 0.07f, k.Dark, new Vector3(s * 12, 0, 0));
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

    /// <summary>Brine still: a copper pot with a swan's neck into its cooler, and the salt it leaves, white in a tray.</summary>
    private static void FitStill(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        FitBed(p, 1.7f, 1.0f);
        const float px = -0.32f, cx = 0.52f;
        p.Cyl(0.34f, 0.30f, px, 0.33f, 0, ViewStyle.HullFrame, seg: 16);
        p.Lamp(0.06f, px, 0.34f, 0.35f, IndHot);
        p.Ball(0.44f, px, 0.86f, 0, UpCopper);
        p.Cyl(0.46f, 0.06f, px, 0.86f, 0, UpCopper.Darkened(0.35f), seg: 20);
        p.Cyl(0.24f, 0.42f, px, 1.42f, 0, UpCopper, topR: 0.10f, seg: 16);
        p.Pipe(0.085f, UpCopper, new Vector3(px, 1.60f, 0), new Vector3(px, 1.86f, 0), new Vector3(px + 0.30f, 1.98f, 0), new Vector3(cx, 1.62f, 0), new Vector3(cx, 1.30f, 0));
        p.Cyl(0.24f, 1.05f, cx, 0.72f, 0, k.Pale, seg: 18);
        for (int i = 0; i < 5; i++) p.Cyl(0.27f, 0.05f, cx, 0.40f + i * 0.17f, 0, UpCopper, seg: 18);   // the coil round it
        p.Cyl(0.26f, 0.06f, cx, 1.26f, 0, ViewStyle.HullFrame, seg: 18);
        p.Bin(0.62f, 0.20f, 0.42f, 0.1f, 0.17f, 0.62f, k.Steel, UpSalt);
    }

    /// <summary>Stacked bunks: a dormer along the roof with a row of small lit windows; inside, a third bed over every pair (a second over every single one).</summary>
    private static void FitBunks(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        float len = f.N("len", 3), wide = f.N("wide", 1.3f), h = 0.62f, x = f.N("x"), y = f.N("y"), z = f.N("z");
        // the roof's part is in the building's frame: its place is only for the dormer
        p.Layer = KitParts.Layers.Roof;
        p.Box(len, h, wide, 0, h / 2, 0, ViewStyle.HullWhite);
        p.Cyl(wide / 2, len, 0, h, 0, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 20);
        foreach (float e in new[] { -1f, 0f, 1f }) { p.Cyl(wide / 2 + 0.03f, 0.10f, e * (len / 2 - 0.05f), h, 0, ViewStyle.HullFrame, new Vector3(0, 0, 90), seg: 20); p.Box(0.10f, h, wide + 0.06f, e * (len / 2 - 0.05f), h / 2, 0, ViewStyle.HullFrame); }
        p.Box(len + 0.2f, 0.10f, wide + 0.24f, 0, 0.03f, 0, ViewStyle.HullFrame);
        int n = Math.Max(2, (int)(len / 0.62f));
        for (int i = 0; i < n; i++)
            foreach (float s in Sides)
            {
                float at = (i - (n - 1) / 2f) * (len - 0.3f) / n;
                p.Box(0.42f, 0.36f, 0.05f, at, h * 0.62f, s * (wide / 2 + 0.015f), new Color(0.45f, 0.40f, 0.70f));
                p.Windows.Add((new BoxMesh { Size = new Vector3(0.30f, 0.24f, 0.05f) }, new Transform3D(Basis.Identity, new Vector3(at, h * 0.62f, s * (wide / 2 + 0.03f))), k.Dark));
            }
        // the beds: over the highest there is at each spot
        var from = new Vector3(x, y, z);
        foreach (var spot in f.Host().Places.Where(b => b.Spot == IndoorSpot.Bunk).GroupBy(b => (Mathf.Round(b.At.X * 20), Mathf.Round(b.At.Z * 20))).Select(g => g.OrderBy(b => b.At.Y).Last()))
        {
            float under = spot.At.Y, up = 0.92f;
            bool single = under < 0.9f;
            var foot = new Vector3(spot.At.X, under - (single ? 0.42f : BunkHighM), spot.At.Z);   // the floor it stands on
            float bed = under - foot.Y + up;
            var b = new Fit(p.Inside, foot - from, spot.YawDeg);
            float w = single ? 0.62f : 0.90f, l = single ? 1.7f : 2.0f;
            MadeBed(b, w, l, bed, (int)Mathf.Round(foot.X * 5 + foot.Z * 11));
            foreach (float a in Sides) foreach (float c in Sides) b.Box(0.06f, bed + 0.30f, 0.06f, a * w / 2, (bed + 0.30f) / 2, c * l / 2, UpBunk);
            foreach (float a in Sides) b.Box(0.04f, 0.06f, l, a * w / 2, bed + 0.24f, 0, UpBunk);
            foreach (float c in Sides) b.Box(w, 0.06f, 0.04f, 0, bed + 0.24f, c * l / 2, UpBunk);
        }
    }

    /// <summary>Second liner: gold foil quilting over the hull, pad by pad, clear of its windows; inside, foil along the walls. round: a barrel lying along x (its axis at
    /// axis) or, with drum, standing; otherwise the flat walls of a box. rows: how many rows of pads up, gap apart.</summary>
    private static void FitLiner(FitBuild f)
    {
        var p = f.P;
        float w = (float)f.On.FootprintW, d = (float)f.On.FootprintD, r = f.N("round");
        Color Pad(int i) => (i % 3) switch { 0 => new Color(0.80f, 0.56f, 0.20f), 1 => new Color(0.90f, 0.66f, 0.27f), _ => new Color(0.85f, 0.61f, 0.23f) };
        const float thick = 0.10f, seam = 0.05f;
        p.Layer = KitParts.Layers.Roof;
        int rows = (int)f.N("rows", 1);
        float low = f.N("low", 1.3f), tall = f.N("tall", 0.95f), gap = f.N("gap", 1f);
        void Tuft(Vector3 at, Vector3 n) => p.Mesh(new BoxMesh { Size = new Vector3(0.10f, 0.10f, 0.10f) }, new Transform3D(new Basis(new Quaternion(Vector3.Up, n)), at), ViewStyle.HullFrame);
        if (f.N("drum") > 0)
        {
            int round = 20; float side = Mathf.Tau * r / round - seam;
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < round; i++)
                {
                    float a = Mathf.Tau * (i + 0.5f * (j % 2)) / round, y = low + j * gap + tall / 2;
                    var n = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    p.Box(side, tall, thick, n.X * r, y, n.Z * r, Pad(i + j), new Vector3(0, 90 - Mathf.RadToDeg(a), 0));
                    Tuft(n * (r + 0.03f) + new Vector3(0, y, 0), n);
                }
        }
        else if (r > 0)
        {
            float x0 = f.N("from"), x1 = f.N("to"), axis = f.N("axis"), open = Mathf.DegToRad(f.N("open", 35));
            int along = Math.Max(2, (int)Mathf.Round((x1 - x0) / 1.15f)), arc = 7;
            float each = (Mathf.Pi - 2 * open) / arc;
            for (int i = 0; i < along; i++)
                for (int j = 0; j < arc; j++)
                {
                    float x = x0 + (x1 - x0) * (i + 0.5f) / along, a = open + each * (j + 0.5f);
                    var n = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                    p.Box((x1 - x0) / along - seam, thick, each * r - seam, x, axis + n.Y * r, n.Z * r, Pad(i + j), new Vector3(90 - Mathf.RadToDeg(a), 0, 0));
                    Tuft(new Vector3(x, axis + n.Y * (r + 0.03f), n.Z * (r + 0.03f)), n);
                }
        }
        else if (f.N("crest") > 0)   // a home under soil: the quilt lies along its back
        {
            float run = f.N("crest"); int along = (int)(run / 1.2f);
            for (int i = 0; i < along; i++)
                foreach (float s in new[] { -1f, 0f, 1f })
                {
                    var at = new Vector3((i - (along - 1) / 2f) * run / along, low - Mathf.Abs(s) * 0.05f, s * 1.1f);
                    p.Box(run / along - seam, thick * 1.6f, 1.05f, at.X, at.Y, at.Z, Pad(i + (int)s + 1), new Vector3(s * 5, 0, 0));
                    Tuft(at + new Vector3(0, 0.06f, 0), Vector3.Up);
                }
        }
        else
            for (int j = 0; j < rows; j++)
                foreach (float s in Sides)
                {
                    float y = low + j * gap + tall / 2, back = j * f.N("step");   // a base's upper decks stand a step back
                    foreach (var (len, off, alongX) in new[] { (w - 2 * back, d / 2 - back, true), (d - 2 * back, w / 2 - back, false) })
                    {
                        float span = len / 2 - 1.05f - 0.30f; int n = Math.Max(1, (int)Mathf.Round(span / 1.1f));   // clear of the port in the middle and of the corners
                        for (int i = 0; i < n; i++)
                            foreach (float e in Sides)
                            {
                                float at = e * (1.05f + span * (i + 0.5f) / n);
                                var c = alongX ? new Vector3(at, y, s * (off + 0.03f)) : new Vector3(s * (off + 0.03f), y, at);
                                p.Box(alongX ? span / n - seam : thick, tall, alongX ? thick : span / n - seam, c.X, c.Y, c.Z, Pad(i + j));
                                Tuft(c + (alongX ? new Vector3(0, 0, s * 0.03f) : new Vector3(s * 0.03f, 0, 0)), alongX ? new Vector3(0, 0, s) : new Vector3(s, 0, 0));
                            }
                    }
                }
        // inside: foil boards stand along the walls, a little higher than the cut
        p.Layer = KitParts.Layers.Inside;
        float ih = f.N("in_h", 1.25f), iy = f.N("in_y"), ix = f.N("in_mid");
        if (f.N("drum") > 0)
            for (int i = 0; i < 20; i++)
            {
                float a = Mathf.Tau * i / 20, ir = r - 0.24f;
                p.Box(Mathf.Tau * ir / 20 - 0.03f, ih, 0.05f, Mathf.Cos(a) * ir, iy + ih / 2, Mathf.Sin(a) * ir, UpLining(i), new Vector3(0, 90 - Mathf.RadToDeg(a), 0));
            }
        else
        {
            float iw = f.N("in_w", w - 0.40f), id = f.N("in_d", d - 0.40f), door = f.N("in_door", 0.75f);
            foreach (float s in Sides)
                foreach (var (len, off, alongX) in new[] { (iw, id / 2, true), (id, iw / 2, false) })
                {
                    float span = len / 2 - door; int n = Math.Max(1, (int)Mathf.Round(span / 0.8f));
                    for (int i = 0; i < n; i++)
                        foreach (float e in Sides)
                        {
                            float at = e * (door + span * (i + 0.5f) / n);
                            p.Box(alongX ? span / n - 0.03f : 0.05f, ih, alongX ? 0.05f : span / n - 0.03f, ix + (alongX ? at : s * off), iy + ih / 2, alongX ? s * off : at, UpLining(i));
                        }
                }
        }
    }

    static readonly Color UpBunk = new(0.45f, 0.40f, 0.70f), UpPink = new(1.0f, 0.42f, 0.82f), UpSeal = new(0.62f, 0.86f, 0.12f), UpSorbent = new(0.30f, 0.62f, 0.52f), UpFilm = new(0.06f, 0.33f, 0.44f, HullLook.Glass);
    static Color UpLining(int i) => i % 2 == 0 ? new Color(0.90f, 0.74f, 0.40f) : new Color(0.82f, 0.66f, 0.34f);

    /// <summary>Bright lamps: pink light bars over every bed; from outside, a row of roof lights glowing the same pink, and slits of it in the end walls.</summary>
    private static void FitLamps(FitBuild f)
    {
        var p = f.P;
        float w = (float)f.On.FootprintW, d = (float)f.On.FootprintD, ridge = f.HostH;
        var form = GreenFormOf(f.On.Model);
        if (form == GreenForm.Vault) ridge = BermProfile(Mathf.Min(w, d), f.HostH).Item1.Max(q => q.Y);
        void Glow(List<(Mesh, Transform3D, Color)> to, float sx, float sy, float sz, float x, float y, float z) => to.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, At(x, y, z), UpPink));
        p.Layer = KitParts.Layers.Inside;
        foreach (var b in GreenBeds(form, w, d))
        {
            float y = KitFloorM + LuminaireY(form, w, d, b);
            foreach (float s in Sides) Glow(p.Lamps, b.L - 0.2f, 0.05f, 0.13f, b.X, y + 0.03f, b.Z + s * 0.18f);
            p.Box(b.L - 0.1f, 0.03f, 0.62f, b.X, y + 0.0f, b.Z, UpFoil);   // the reflector they hang under
        }
        p.Layer = KitParts.Layers.Roof;
        bool alongX = w >= d; float len = Mathf.Max(w, d);
        int n = Math.Max(3, (int)(len / 1.5f));
        for (int i = 0; i < n; i++)
        {
            float at = (i - (n - 1) / 2f) * (len - 0.8f) / n;
            var c = alongX ? new Vector3(at, ridge, 0) : new Vector3(0, ridge, at);
            p.Box(0.86f, 0.26f, 0.86f, c.X, c.Y, c.Z, ViewStyle.HullFrame);
            Glow(f.RoofLamps, 0.68f, 0.08f, 0.68f, c.X, c.Y + 0.13f, c.Z);
        }
    }

    /// <summary>Manned control: a brick control room with a lit window and a mast, and one more wing on the reactor's radiator.</summary>
    private static void FitControlRoom(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        const float w = 2.6f, d = 2.0f, h = 2.05f;
        const int courses = 12;
        int first = p.Parts.Count, lamp = p.Lamps.Count;
        for (int i = 0; i < courses; i++) p.Box(w - i % 2 * 0.03f, h / courses - 0.012f, d - i % 2 * 0.03f, 0, h * (i + 0.5f) / courses, 0, i % 2 == 0 ? UpBrickA : UpBrickB);
        p.Box(w + 0.35f, 0.16f, d + 0.35f, 0, h + 0.08f, 0, ViewStyle.HullWhite);
        p.Box(w + 0.40f, 0.07f, d + 0.40f, 0, h + 0.02f, 0, ViewStyle.HullFrame);
        p.Box(1.30f, 0.80f, 0.08f, 0.40f, 1.30f, d / 2 + 0.01f, ViewStyle.HullFrame);
        p.LampBox(1.14f, 0.64f, 0.05f, 0.40f, 1.30f, d / 2 + 0.05f, new Color(1f, 0.80f, 0.52f));
        foreach (float x in new[] { 0.21f, 0.60f }) p.Box(0.05f, 0.66f, 0.04f, x, 1.30f, d / 2 + 0.08f, ViewStyle.HullFrame);
        p.Box(0.76f, 1.72f, 0.08f, -0.80f, 0.90f, d / 2 + 0.02f, new Color(0.86f, 0.55f, 0.12f));
        p.Box(0.26f, 0.26f, 0.05f, -0.80f, 1.40f, d / 2 + 0.06f, k.Dark);
        p.Box(1.0f, 0.10f, 0.5f, -0.80f, 0.05f, d / 2 + 0.30f, k.Steel);
        p.Box(0.8f, 0.30f, 0.7f, 0.5f, h + 0.30f, -0.3f, k.Pale);   // its air unit
        p.Cyl(0.035f, 1.9f, -1.0f, h + 1.05f, -0.6f, k.Steel, seg: 6);
        p.Lamp(0.09f, -1.0f, h + 2.05f, -0.6f, new Color(1f, 0.45f, 0.08f));
        var hut = At(f.N("hut_x"), 0, f.N("hut_z"));
        for (int i = first; i < p.Parts.Count; i++) p.Parts[i] = (p.Parts[i].Item1, hut * p.Parts[i].Item2, p.Parts[i].Item3);
        for (int i = lamp; i < p.Lamps.Count; i++) p.Lamps[i] = (p.Lamps[i].Item1, hut * p.Lamps[i].Item2, p.Lamps[i].Item3);
        Wing(f, f.N("wing_x"));
    }

    /// <summary>Radiator wings: manned control's wing twice, side by side behind the reactor.</summary>
    private static void FitWings(FitBuild f)
    {
        foreach (float s in Sides) Wing(f, s * f.N("wing_x"));
    }

    /// <summary>A wing: white panels in a frame beside the reactor's own, a red header along its foot.</summary>
    private static void Wing(FitBuild f, float x0)
    {
        var p = f.P;
        float z0 = f.N("wing_z"), foot = f.N("wing_y"), wh = f.N("wing_h"), ww = f.N("wing_w");
        int panels = Math.Max(3, (int)Mathf.Round(wh / 1.2f));
        for (int i = 0; i < panels; i++) p.Box(ww, wh / panels - 0.06f, 0.07f, x0, foot + wh * (i + 0.5f) / panels, z0, i % 2 == 0 ? ViewStyle.HullWhite : ViewStyle.HullWhite.Darkened(0.08f));
        foreach (float s in Sides) p.Box(0.10f, wh + 0.2f, 0.14f, x0 + s * (ww / 2 + 0.02f), foot + wh / 2, z0, UpRed);
        p.Cyl(0.13f, ww + 0.3f, x0, foot - 0.10f, z0, UpRed, new Vector3(0, 0, 90), seg: 12);
        p.Box(0.16f, foot, 0.16f, x0, foot / 2, z0, ViewStyle.HullFrame);
        foreach (float s in Sides) p.Beam(new Vector3(x0, foot * 0.9f, z0), new Vector3(x0 + s * 0.2f, 0.05f, z0 + 0.9f * s), 0.09f, ViewStyle.HullFrame);
    }

    /// <summary>Dust-shedding film: the panels turn from navy to a clean blue-green, a comb of bright wires over them, a small box with a blue lamp that charges it.</summary>
    private static void FitFilm(FitBuild f)
    {
        var p = f.P;
        float w = (float)f.On.FootprintW, d = (float)f.On.FootprintD, low = f.N("low"), tilt = f.N("tilt", 25), edge = f.N("edge", 0.06f), over = f.N("over", 0.045f);
        var wire = new Color(0.95f, 0.80f, 0.42f);
        void Sheet(float cx, float cz, float across, float slope, float step)
        {
            var table = TableFrame(cx, cz, slope, tilt, low);
            void On(float sx, float sy, float sz, float x, float y, float z, Color c) => p.Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, table * At(x, y, z), c);
            float sw = across - 2 * edge, sl = slope - 2 * edge;
            On(sw, 0.012f, sl, 0, over, 0, UpFilm);
            int n = Math.Max(3, (int)Mathf.Round(sw / step));
            for (int i = 0; i < n; i++) On(0.028f, 0.012f, sl * 0.88f, sw * ((i + 0.5f) / n - 0.5f), over + 0.012f, (i % 2 == 0 ? 0.05f : -0.05f) * sl, wire);   // every other wire from the other end, like two combs
            foreach (float s in Sides) On(sw, 0.014f, 0.05f, 0, over + 0.012f, s * (sl / 2 - 0.03f), wire);
        }
        int rows = (int)f.N("rows", 0);
        if (rows == 0)
        {
            var (across, slope) = PanelSize(w, d, tilt);
            Sheet(0, 0, across, slope, f.N("step", 0.28f));
            var table = TableFrame(0, 0, slope, tilt, low);
            Vector3 box = table * new Vector3(across / 2 + 0.02f, 0.05f, -slope / 2 + 0.45f);
            p.Box(0.20f, 0.26f, 0.34f, box.X, box.Y, box.Z, ViewStyle.HullWhite);
            p.LampBox(0.10f, 0.05f, 0.16f, box.X, box.Y + 0.15f, box.Z, new Color(0.35f, 0.80f, 1f));
        }
        else
        {
            float x0 = -w / 2 + f.N("west"), x1 = w / 2 - f.N("east"), pitch = (d - 1.2f) / rows;   // as ArrayBlock lays its rows
            for (int r = 0; r < rows; r++)
            {
                float z = -d / 2 + 0.6f + pitch * (r + 0.4f);
                Sheet((x0 + x1) / 2, z, x1 - x0, f.N("slope"), f.N("step", 0.5f));
                p.Box(0.45f, 0.55f, 0.35f, x0 - 0.55f, 0.35f, z + 0.7f, ViewStyle.HullWhite);
                p.LampBox(0.22f, 0.06f, 0.16f, x0 - 0.55f, 0.66f, z + 0.7f, new Color(0.35f, 0.80f, 1f));
            }
        }
    }

    /// <summary>Deep scrubber beds: two fat sea-green canisters strapped side by side, a clear band showing the sorbent, black hoses over their tops.</summary>
    private static void FitBeds(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        p.Box(1.55f, 0.14f, 0.86f, 0, 0.07f, 0, ViewStyle.HullFrame);
        foreach (float s in Sides)
        {
            float x = s * 0.38f;
            p.Cyl(0.35f, 1.15f, x, 0.72f, 0, UpSorbent, seg: 20);
            p.Mesh(new SphereMesh { Radius = 0.35f, Height = 0.22f, IsHemisphere = true, RadialSegments = 20, Rings = 4 }, At(x, 1.29f, 0), UpSorbent);
            p.Cyl(0.365f, 0.26f, x, 0.80f, 0, UpSalt.Darkened(0.08f), seg: 20);
            foreach (float y in new[] { 0.30f, 0.64f, 0.96f, 1.24f }) p.Cyl(0.375f, 0.05f, x, y, 0, k.Dark, seg: 20);
            p.Cyl(0.10f, 0.12f, x, 1.55f, 0, k.Steel, seg: 10);
        }
        p.Pipe(0.06f, WorksBlack, new Vector3(-0.38f, 1.58f, 0), new Vector3(-0.38f, 1.74f, 0), new Vector3(0.38f, 1.74f, 0), new Vector3(0.38f, 1.58f, 0));
        p.Box(0.24f, 0.34f, 0.12f, 0, 0.70f, 0.36f, k.Pale);
        p.LampBox(0.10f, 0.06f, 0.03f, 0, 0.78f, 0.43f, new Color(0.30f, 0.95f, 0.45f));
    }

    /// <summary>Quick seals: a fat lime-green seal round each suitport and round the hatch, and lime clamps all the way round the lock's joint.</summary>
    private static void FitSeals(FitBuild f)
    {
        var p = f.P; var k = ViewStyle.Kit;
        void Ring(float r, float thick, Vector3 at, Vector3 rot) => p.Mesh(new TorusMesh { InnerRadius = r - thick, OuterRadius = r + thick, Rings = 28, RingSegments = 8 }, new Transform3D(Basis.FromEuler(rot * (Mathf.Pi / 180f)), at), UpSeal);
        int ports = (int)f.On.Special!.Num.GetValueOrDefault("suitports", 1);   // side by side as LockLayer hangs its suits
        float face = f.N("face"), py = f.N("port_y"), step = PortStep(ports, (float)f.On.FootprintD);
        for (int i = 0; i < ports; i++) Ring(Mathf.Min(0.31f, step * 0.42f), 0.05f, new Vector3(face, py, (i - (ports - 1) / 2f) * step), new Vector3(0, 0, 90));
        if (f.On.Model == "suit_hall") return;   // a room: it has no joint and no outer hatch
        p.Layer = KitParts.Layers.Roof;   // these go with the hull they sit on, when the lock is cut open
        // the clamps round the bulkhead joint, over the top and down both sides
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.DegToRad(-20 + 220 * i / 8f), r = LockR + 0.10f;
            p.Box(0.46f, 0.12f, 0.26f, LockJointX - 0.02f, LockAxisY + Mathf.Sin(a) * r, Mathf.Cos(a) * r, UpSeal, new Vector3(90 - Mathf.RadToDeg(a), 0, 0));
            p.Box(0.12f, 0.16f, 0.12f, LockJointX - 0.02f, LockAxisY + Mathf.Sin(a) * (r + 0.04f), Mathf.Cos(a) * (r + 0.04f), k.Dark, new Vector3(90 - Mathf.RadToDeg(a), 0, 0));
        }
        if ((f.Beside & 2) != 0) return;   // a room stands where the outer hatch was
        // the seal round the outer hatch
        float hx = HatchX, hz = f.N("hatch_z"), hw = 0.98f, hh = 1.80f, hy = f.N("hatch_y");
        foreach (float s in Sides) { p.Box(0.09f, hh, 0.10f, hx + s * hw / 2, hy, hz, UpSeal); p.Box(hw + 0.09f, 0.09f, 0.10f, hx, hy + s * hh / 2, hz, UpSeal); }
    }
}
