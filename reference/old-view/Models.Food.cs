namespace MarsColony.Game.View;

/// The food chain (asset pass 9, Ivo 2026-12-07: one proper model per building, tier by tier).
public static partial class Models
{
    public enum GreenForm { Module, Vault, Hall }
    public enum FoodForm { Algae, Protein, FoodWorks }

    // ---- colours [proposal; tune freely] ----------------------------------------------------------------------------------------------------------

    private static readonly Color FoodLedDim = new(0.55f, 0.16f, 0.48f), FoodLed = new(0.92f, 0.30f, 0.78f), FoodSun = new(0.98f, 0.84f, 0.52f),
        FoodBoth = new(0.92f, 0.62f, 0.80f), FoodDarkGlass = new(0.13f, 0.17f, 0.24f), FoodSky = new(0.52f, 0.64f, 0.74f),
        FoodLeaf = new(0.26f, 0.52f, 0.20f), FoodLeafYoung = new(0.45f, 0.68f, 0.30f), FoodRipe = new(0.80f, 0.70f, 0.28f),
        FoodSoil = new(0.24f, 0.18f, 0.14f), FoodCulture = new(0.10f, 0.42f, 0.24f), FoodCultureLit = new(0.30f, 0.95f, 0.45f),
        FoodBroth = new(0.85f, 0.72f, 0.40f), FoodBrothLit = new(1.0f, 0.86f, 0.45f), FoodFoil = new(0.86f, 0.86f, 0.84f), FoodSeam = new(0.70f, 0.71f, 0.72f);

    // ---- the greenhouses (kit rooms: their body, interior and roof bake in KitModel; their lights and crop here) ------------------------------------

    public static GreenForm GreenFormOf(string? roof) => roof switch
    {
        "low_vault" => GreenForm.Hall,
        "shielded" or "vault" or "dome" => GreenForm.Vault,
        _ => GreenForm.Module,
    };

    public static bool IsGreenhouse(string kind) => KindLook.Model(kind) == "grow_room";

    /// One greenhouse look at one footprint: its lamp and luminaires, its roof glow and its crop in each state (baked when first shown).
    public sealed class GreenSet
    {
        private readonly ArrayMesh?[] _glow = new ArrayMesh?[18], _sky = new ArrayMesh?[6], _crop = new ArrayMesh?[8];
        internal GreenForm Form;
        internal float W, D, H;

        public ArrayMesh Glow(int state) => _glow[state = Math.Clamp(state, 0, 17)] ??= BakeGreenGlow(this, state % 3, state / 3 % 3, state >= 9);

        public ArrayMesh Sky(int state) => _sky[state = Math.Clamp(state, 0, 5)] ??= BakeGreenSky(this, state % 3, state >= 3);

        public ArrayMesh Crop(int state) => _crop[state = Math.Clamp(state, 0, 7)] ??= BakeGreenCrop(this, state % 4, state >= 4);
    }

    private static readonly Dictionary<(GreenForm, float, float, float), GreenSet> GreenSets = new();

    public static GreenSet Greenhouse(string kind, float w, float d)
    {
        var form = GreenFormOf(KindLook.Text(kind, "roof"));
        float h = ViewStyle.HeightM(kind);
        if (!GreenSets.TryGetValue((form, w, d, h), out var set)) GreenSets[(form, w, d, h)] = set = new GreenSet { Form = form, W = w, D = d, H = h };
        return set;
    }

    /// One bed: its centre, its length along x and depth along z, and its top (the tray's surface).
    private readonly record struct Bed(float X, float Z, float L, float D, float Y);

    private static List<Bed> GreenBeds(GreenForm form, float w, float d)
    {
        const float t = KitWallT;
        var beds = new List<Bed>();
        if (form == GreenForm.Module)
        {
            float half = w / 2 - t - 0.15f - 0.75f;   // each wall's rack runs from the end wall to the side door's aisle
            foreach (float z in new[] { -d / 2 + t + 0.4f, d / 2 - t - 0.4f })
                foreach (float x in new[] { -(0.75f + half / 2), 0.75f + half / 2 })
                    foreach (float y in new[] { 0.48f, 1.32f })
                        beds.Add(new Bed(x, z, half, 0.6f, y));
            return beds;
        }
        float pitch = form == GreenForm.Hall ? 1.35f : 1.3f, north = -d / 2 + t + 0.25f, south = d / 2 - t - 1.0f;   // a 0.5 m path between beds, the south aisle free
        int rows = Math.Max(1, (int)((south - north) / pitch));
        float halfL = w / 2 - t - 0.8f - 0.6f;   // clear of the east and west doors and the middle aisle
        for (int i = 0; i < rows; i++)
        {
            float z = north + pitch * (i + 0.5f);
            foreach (float x in new[] { -(0.6f + halfL / 2), 0.6f + halfL / 2 }) beds.Add(new Bed(x, z, halfL, 0.8f, 0.55f));
        }
        return beds;
    }

    private static float GreenRoofY(GreenForm form, float w, float d, float h, float x, float z)
    {
        float across = w >= d ? z : x, span = Mathf.Min(w, d);
        if (form == GreenForm.Vault)
        {
            float y0 = KitWallM + 0.08f, f = Mathf.Clamp(across / (span / 2), -1f, 1f);
            return y0 + (h + 0.7f - y0) * Mathf.Sqrt(1 - f * f);
        }
        if (form == GreenForm.Hall)
        {
            var v = HallVault(w, d, h);
            float a = Mathf.Clamp(across, -span / 2, span / 2);
            return h - v.Radius + Mathf.Sqrt(v.Radius * v.Radius - a * a);
        }
        return h;
    }

    private static void GrowRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        const float t = KitWallT;
        float y = KitFloorM;
        var form = GreenFormOf(p.Variant);
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        foreach (var b in GreenBeds(form, w, d))
        {
            p.Box(b.L, 0.12f, b.D, b.X, y + b.Y - 0.06f, b.Z, c.Tray);              // the tray
            p.Box(b.L - 0.06f, 0.03f, b.D - 0.06f, b.X, y + b.Y + 0.005f, b.Z, FoodSoil);   // the root bed
            if (form == GreenForm.Module)
            {
                // the rack's posts and each tier's LED hood (dark housing; its light is in the glow node)
                foreach (float x in new[] { b.X - b.L / 2 + 0.03f, b.X + b.L / 2 - 0.03f })
                    p.Box(0.05f, 0.84f, 0.05f, x, y + b.Y + 0.36f - 0.42f, b.Z - b.D / 2 + 0.03f, c.Frame);
                p.Box(b.L, 0.06f, b.D, b.X, y + b.Y + 0.72f, b.Z, k.Dark);
            }
            else
            {
                foreach (float x in new[] { b.X - b.L / 2 + 0.05f, b.X + b.L / 2 - 0.05f })
                    p.Box(0.06f, b.Y, 0.06f, x, y + b.Y / 2, b.Z, c.Frame);   // the bed's legs
                float top = LuminaireY(form, w, d, b);
                foreach (float x in new[] { b.X - b.L / 2 + 0.1f, b.X + b.L / 2 - 0.1f })
                    p.Box(0.04f, top - b.Y, 0.04f, x, y + (b.Y + top) / 2, b.Z, c.Frame);   // the luminaire's hangers
                p.Box(b.L - 0.1f, 0.06f, 0.2f, b.X, y + top + 0.03f, b.Z, k.Dark);        // its housing
            }
        }
        if (form == GreenForm.Hall)
        {
            // the tending gantry: a rail along each long wall and a bridge across, parked at the west third
            float rail = 2.7f, across = d / 2 - t - 0.2f;
            foreach (float z in new[] { -across, across }) p.Box(w - 0.6f, 0.12f, 0.14f, 0, y + rail, z, k.Steel);
            foreach (float x in new[] { -w / 2 + 0.4f, w / 2 - 0.4f })
                foreach (float z in new[] { -across, across }) p.Box(0.14f, rail, 0.14f, x, y + rail / 2, z, k.Steel);
            p.Box(0.35f, 0.25f, 2 * across, -w / 6, y + rail + 0.18f, 0, ViewStyle.AirLook.Hazard);
            p.Box(0.6f, 0.4f, 0.6f, -w / 6, y + rail - 0.1f, -d / 8, k.Dark);   // its tool head
        }
        if (form == GreenForm.Module)
        {
            foreach (float x in new[] { -w / 4, w / 4 }) p.Station(new Vector3(x, y, 0.05f), 180f);
            p.Floor = (new Vector3(0, 0, 0), 0.4f);
        }
        else
        {
            foreach (float x in new[] { -w / 4, w / 4 }) p.Station(new Vector3(x, y, d / 2 - t - 0.5f), 180f);
            p.Floor = (new Vector3(0, 0, d / 2 - t - 0.5f), 0.45f);   // the free floor is the south aisle
        }
        p.Layer = KitParts.Layers.Body;
        switch (form)
        {
            case GreenForm.Module:
                p.ModuleHull(w, d, h, windows: false);
                ModuleRoofKit(p, w, d, h);
                break;
            case GreenForm.Vault:
                BermVault(p, w, d, h);
                break;
            default:
                LowVault(p, w, d, h);
                break;
        }
        p.Layer = KitParts.Layers.Body;
    }

    private static float LuminaireY(GreenForm form, float w, float d, Bed b)
    {
        float edge = Mathf.Min(GreenRoofY(form, w, d, form == GreenForm.Hall ? 4.6f : 2.8f, b.X - b.L / 2, b.Z), GreenRoofY(form, w, d, form == GreenForm.Hall ? 4.6f : 2.8f, b.X + b.L / 2, b.Z));
        return Mathf.Clamp(Mathf.Min(b.Y + 1.0f, edge - 0.35f), b.Y + 0.55f, 2.4f);
    }

    private static void ModuleRoofKit(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var keep = p.Layer;
        p.Layer = KitParts.Layers.Roof;
        float x = w / 2 - 1.1f, across = Mathf.Min(w, d);
        p.Box(1.3f, 0.45f, across * 0.5f, x, h + 0.2f, 0, k.Pale);
        foreach (float fz in new[] { -across * 0.12f, across * 0.12f })
        {
            p.Cyl(0.24f, 0.05f, x, h + 0.45f, fz, k.Dark, seg: 14);
            p.Cyl(0.06f, 0.06f, x, h + 0.47f, fz, k.Steel, seg: 8);
        }
        p.Box(1.32f, 0.06f, across * 0.5f + 0.02f, x, h + 0.02f, 0, p.Accent);
        p.Cyl(0.28f, 0.7f, -w / 2 + 1.0f, h + 0.05f, 0, k.Pale, new Vector3(0, 0, 90), seg: 14);   // the nutrient tank lying on the roof
        p.Cyl(0.285f, 0.1f, -w / 2 + 1.0f, h + 0.05f, 0, p.Accent, new Vector3(0, 0, 90), seg: 14);
        p.Cyl(0.04f, w - 3.0f, 0, h - 0.02f, across * 0.18f, k.Steel, new Vector3(0, 0, 90), seg: 6);   // the condensate line between them
        p.Layer = keep;
    }

    private static (Vector2[] Points, Vector2[] Normals) BermProfile(float span, float h, int steps = 18)
    {
        float y0 = KitWallM + 0.08f, a = span / 2, b = h + 0.7f - y0;
        var pts = new Vector2[steps + 1];
        var ns = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = Mathf.Pi * i / steps;
            float z = -a * Mathf.Cos(t), yy = b * Mathf.Sin(t);
            pts[i] = new Vector2(z, y0 + yy);
            ns[i] = new Vector2(z / (a * a), yy / (b * b)).Normalized();
        }
        return (pts, ns);
    }

    private static List<Vector3> GreenCollectors(GreenForm form, float w, float d, float h)
    {
        var spots = new List<Vector3>();
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d);
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        if (form == GreenForm.Vault)
        {
            int n = length * span >= 60 ? 3 : 2;   // the bay's three, the large greenhouse's two
            for (int i = 0; i < n; i++)
            {
                float x = -length / 2 + length * (i + 0.5f) / n;
                spots.Add(turn * new Vector3(x, h + 0.7f, 0));
            }
        }
        else if (form == GreenForm.Hall)
        {
            var v = HallVault(w, d, h);
            int n = Math.Max(2, (int)(length / 5f));
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < n; i++)
                {
                    float x = -length / 2 + length * (i + 0.5f) / n, a = side * span * 0.3f;
                    spots.Add(turn * new Vector3(x, h - v.Radius + Mathf.Sqrt(v.Radius * v.Radius - a * a), a));
                }
        }
        return spots;
    }

    private const float CollectorMastM = 1.1f, CollectorTiltDeg = 35f, CollectorR = 0.62f;

    private static (Vector3 Head, Vector3 U, Vector3 V, Vector3 N) CollectorHead(Vector3 foot)
    {
        float tilt = Mathf.DegToRad(CollectorTiltDeg);
        var n = new Vector3(0, Mathf.Cos(tilt), Mathf.Sin(tilt));
        var v = new Vector3(0, Mathf.Sin(tilt), -Mathf.Cos(tilt));
        return (foot + new Vector3(0, CollectorMastM + 0.15f, 0.05f), Vector3.Right, v, n);
    }

    private static void Collector(KitParts p, Vector3 foot)
    {
        var k = ViewStyle.Kit;
        p.Cyl(0.18f, 0.12f, foot.X, foot.Y + 0.02f, foot.Z, k.Steel, seg: 10);   // the base ring
        p.Cyl(0.06f, CollectorMastM, foot.X, foot.Y + CollectorMastM / 2, foot.Z, k.Steel, seg: 8);
        p.Box(0.9f, 0.08f, 0.1f, foot.X, foot.Y + CollectorMastM, foot.Z, k.Dark);   // the yoke
        foreach (float sx in new[] { -0.45f, 0.45f }) p.Box(0.06f, 0.3f, 0.08f, foot.X + sx, foot.Y + CollectorMastM + 0.15f, foot.Z, k.Dark);
        var (head, _, _, _) = CollectorHead(foot);
        p.Cyl(CollectorR, 0.1f, head.X, head.Y, head.Z, k.Dark.Lightened(0.1f), new Vector3(CollectorTiltDeg, 0, 0), seg: 6);
        p.Cyl(CollectorR + 0.03f, 0.06f, head.X, head.Y, head.Z, k.Steel, new Vector3(CollectorTiltDeg, 0, 0), seg: 6);   // the hexagonal lens frame
        p.Cyl(0.025f, CollectorMastM + 0.1f, foot.X + 0.12f, foot.Y + CollectorMastM / 2, foot.Z, k.Dark, seg: 5);   // the fibre bundle
    }

    private static IEnumerable<Vector3> CollectorLenses(Vector3 foot)
    {
        var (head, u, v, n) = CollectorHead(foot);
        var face = head + n * 0.045f;
        yield return face;
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Pi / 3 * i + Mathf.Pi / 6;
            yield return face + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * 0.36f;
        }
    }

    private static void BermVault(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d), y0 = KitWallM + 0.08f;
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        var (berm, bermN) = BermProfile(span, h);
        var regolith = HullLook.Dull(k.Brick.Darkened(0.08f));
        p.Roof.Add((Extrude(berm, bermN, length, 0f), new Transform3D(turn, Vector3.Zero), regolith));
        // the bagged-regolith courses: a faint step every ~1.2 m along the mound, so it reads as built, not a hill
        int courses = Math.Max(2, (int)(length / 1.2f));
        for (int i = 1; i < courses; i++)
            p.Roof.Add((Extrude(berm, bermN, 0.08f, 0.03f), new Transform3D(turn, turn * new Vector3(-length / 2 + length * i / courses, 0, 0)), HullLook.Dull(k.Brick.Darkened(0.16f))));
        // the portal arch round each end, white, proud of the mound
        foreach (float end in new[] { -1f, 1f })
            p.Roof.Add((Extrude(berm, bermN, 0.3f, 0.12f), new Transform3D(turn, turn * new Vector3(end * (length / 2 - 0.15f), 0, 0)), ViewStyle.HullWhite));
        foreach (float side in new[] { -1f, 1f })
            p.RoofLit.Add((new BoxMesh { Size = new Vector3(length + 0.1f, 0.14f, 0.3f) }, new Transform3D(turn, turn * new Vector3(0, y0 + 0.07f, side * (span / 2 + 0.03f))), p.Accent));
        var keep = p.Layer;
        p.Layer = KitParts.Layers.Roof;
        foreach (var foot in GreenCollectors(GreenForm.Vault, w, d, h)) Collector(p, foot);
        p.Layer = keep;
    }

    private static (float Length, float Span, Basis Turn, float Radius, float Half, float GlazeHalf, float Y0) HallVault(float w, float d, float h)
    {
        float length = Mathf.Max(w, d), span = Mathf.Min(w, d), y0 = KitWallM + 0.08f, rise = h - y0;
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        float radius = (span * span / 4 + rise * rise) / (2 * rise);
        return (length, span, turn, radius, Mathf.Asin(span / 2 / radius), Mathf.Asin(span / 6 / radius), y0);
    }

    private static (Vector2[] Points, Vector2[] Normals) HallArc(float h, float radius, float from, float to, int steps)
    {
        var pts = new Vector2[steps + 1];
        var ns = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / steps);
            ns[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            pts[i] = new Vector2(0, h - radius) + ns[i] * radius;
        }
        return (pts, ns);
    }

    private static void LowVault(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var v = HallVault(w, d, h);
        var (vault, vaultN) = HallArc(h, v.Radius, -v.Half, v.Half, 24);
        p.Roof.Add((Extrude(vault, vaultN, v.Length, 0f), new Transform3D(v.Turn, Vector3.Zero), HullLook.Dull(k.Brick.Darkened(0.05f))));
        var (glaze, glazeN) = HallArc(h, v.Radius, -v.GlazeHalf, v.GlazeHalf, 8);
        int ribs = Math.Max(2, (int)Mathf.Round((v.Length - 0.6f) / 2.4f));
        for (int i = 0; i <= ribs; i++)
        {
            float x = -(v.Length - 0.6f) / 2 + (v.Length - 0.6f) * i / ribs;
            p.Roof.Add((Extrude(glaze, glazeN, 0.12f, 0.1f), new Transform3D(v.Turn, v.Turn * new Vector3(x, 0, 0)), ViewStyle.HullWhite));
        }
        foreach (float side in new[] { -1f, 1f })
        {
            var edge = new Vector2(0, h - v.Radius) + new Vector2(Mathf.Sin(side * v.GlazeHalf), Mathf.Cos(v.GlazeHalf)) * (v.Radius + 0.08f);
            p.Roof.Add((new BoxMesh { Size = new Vector3(v.Length - 0.5f, 0.12f, 0.2f) },
                new Transform3D(v.Turn * new Basis(Vector3.Right, -side * v.GlazeHalf), v.Turn * new Vector3(0, edge.Y, edge.X)), ViewStyle.HullWhite));
        }
        foreach (float end in new[] { -1f, 1f })
            p.Roof.Add((Extrude(vault, vaultN, 0.35f, 0.06f), new Transform3D(v.Turn, v.Turn * new Vector3(end * (v.Length / 2 - 0.17f), 0, 0)), ViewStyle.HullWhite));
        foreach (float side in new[] { -1f, 1f })
            p.RoofLit.Add((new BoxMesh { Size = new Vector3(v.Length + 0.1f, 0.14f, 0.35f) }, new Transform3D(v.Turn, v.Turn * new Vector3(0, v.Y0 + 0.07f, side * (v.Span / 2 + 0.05f))), p.Accent));
        var keep = p.Layer;
        p.Layer = KitParts.Layers.Roof;
        foreach (var foot in GreenCollectors(GreenForm.Hall, w, d, h)) Collector(p, foot);
        p.Layer = keep;
    }

    // ---- the greenhouses' state meshes ----------------------------------------------------------------------------------------------------------

    private static Color LightColour(int led, bool sun, Color off) => (led, sun) switch
    {
        (0, false) => off,
        (0, true) => FoodSun,
        (_, true) => FoodBoth,
        (1, _) => FoodLedDim,
        _ => FoodLed,
    };

    private static ArrayMesh BakeGreenGlow(GreenSet set, int lamp, int led, bool sun)
    {
        var p = new AirParts();
        float w = set.W, d = set.D, y = KitFloorM;
        var lampColour = ViewStyle.AirLook.Lamp[lamp];
        float lx = KitDoorM / 2 + 0.35f, lz = d / 2 + 0.02f;
        p.Box(new Vector3(0.2f, 0.06f, 0.1f), new Vector3(lx, 0.88f, lz), ViewStyle.AirLook.Dark);
        p.Box(new Vector3(0.14f, 0.14f, 0.1f), new Vector3(lx, 0.98f, lz + 0.02f), lampColour);
        var light = LightColour(led, set.Form == GreenForm.Module ? false : sun, Colors.Black);
        if (light != Colors.Black)
            foreach (var b in GreenBeds(set.Form, w, d))
            {
                // the lit luminaire wraps its dark housing, so the light reads from the camera above, not only from under it
                if (set.Form == GreenForm.Module) p.Box(new Vector3(b.L + 0.02f, 0.075f, b.D + 0.02f), new Vector3(b.X, y + b.Y + 0.72f, b.Z), light);
                else p.Box(new Vector3(b.L - 0.08f, 0.075f, 0.23f), new Vector3(b.X, y + LuminaireY(set.Form, w, d, b) + 0.03f, b.Z), light);
            }
        return MeshMerge.Build(p.Parts);
    }

    private static ArrayMesh BakeGreenSky(GreenSet set, int led, bool sun)
    {
        var p = new AirParts();
        float w = set.W, d = set.D, h = set.H;
        switch (set.Form)
        {
            case GreenForm.Module:
            {
                var pane = LightColour(led, false, FoodDarkGlass);
                foreach (var at in HullWindows(w, d, h)) p.Parts.Add((new BoxMesh { Size = new Vector3(0.5f, 0.38f, 0.05f) }, at, pane));
                break;
            }
            case GreenForm.Vault:
            {
                var lens = sun ? FoodSun : FoodDarkGlass;
                foreach (var foot in GreenCollectors(GreenForm.Vault, w, d, h))
                    foreach (var at in CollectorLenses(foot)) p.Cyl(0.155f, 0.02f, at, lens, 6, CollectorHead(foot).N);
                // a window over each end door, in the portal: what lights the crop shows through it
                float length = Mathf.Max(w, d), across = KitWallM + 0.55f;
                var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
                var pane = led == 0 ? (sun ? FoodSky : FoodDarkGlass) : LightColour(led, sun, FoodDarkGlass);
                foreach (float end in new[] { -1f, 1f })
                    p.Parts.Add((new BoxMesh { Size = new Vector3(0.05f, 0.4f, 1.4f) }, new Transform3D(turn, turn * new Vector3(end * (length / 2 + 0.03f), across, 0)), pane));
                break;
            }
            default:
            {
                var v = HallVault(w, d, h);
                var (glaze, glazeN) = HallArc(h, v.Radius, -v.GlazeHalf, v.GlazeHalf, 8);
                p.Parts.Add((Extrude(glaze, glazeN, v.Length - 0.6f, 0.05f), new Transform3D(v.Turn, Vector3.Zero), led == 0 ? (sun ? FoodSky : FoodDarkGlass) : LightColour(led, sun, FoodDarkGlass)));
                var lens = sun ? FoodSun : FoodDarkGlass;
                foreach (var foot in GreenCollectors(GreenForm.Hall, w, d, h))
                    foreach (var at in CollectorLenses(foot)) p.Cyl(0.155f, 0.02f, at, lens, 6, CollectorHead(foot).N);
                break;
            }
        }
        return MeshMerge.Build(p.Parts);
    }

    private static ArrayMesh BakeGreenCrop(GreenSet set, int step, bool ripe)
    {
        var p = new AirParts();
        float[] heights = set.Form == GreenForm.Module ? [0.03f, 0.1f, 0.2f, 0.3f] : [0.04f, 0.16f, 0.34f, 0.5f];
        float[] spreads = [0.04f, 0.08f, 0.12f, 0.14f];
        step = Math.Clamp(step, 0, 3);
        float hgt = heights[step], r = spreads[step];
        var leaf = ripe ? FoodRipe : step <= 1 ? FoodLeafYoung : FoodLeaf;
        int n = 0;
        foreach (var b in GreenBeds(set.Form, set.W, set.D))
        {
            float pitch = 0.3f;
            int count = Math.Max(1, (int)((b.L - 0.1f) / pitch));
            float start = b.X - (count - 1) * pitch / 2;
            foreach (float dz in new[] { -b.D / 4, b.D / 4 })
                for (int i = 0; i < count; i++, n++)
                {
                    float hh = hgt * (0.85f + 0.15f * ((n * 7) % 3) / 2f);
                    var colour = (n * 5) % 3 == 0 ? leaf.Lightened(0.08f) : (n * 5) % 3 == 1 ? leaf : leaf.Darkened(0.08f);
                    p.Cyl(r * 0.55f, hh, new Vector3(start + i * pitch, KitFloorM + b.Y + 0.02f + hh / 2, b.Z + dz), colour, 6, top: 1.8f);
                }
        }
        return MeshMerge.Build(p.Parts);
    }

    // ---- the skids: algae tanks, protein plant, food works -----------------------------------------------------------------------------------

    public static FoodForm? FoodFormOf(string kind) => KindLook.Model(kind) switch
    {
        "algae_rack" => FoodForm.Algae,
        "fermenter_skid" => FoodForm.Protein,
        "food_works_hall" => FoodForm.FoodWorks,
        _ => null,
    };

    public static bool IsFoodSkid(string kind) => FoodFormOf(kind) != null;

    /// One skid look at one footprint and accent: its body and its lamp-and-glow in each state (0 standing by, 1 making, 2 stopped).
    public sealed class FoodSet
    {
        private ArrayMesh? _body;
        private readonly ArrayMesh?[] _lamps = new ArrayMesh?[3];
        internal FoodForm Form;
        internal float W, D;
        internal Color Accent;

        public ArrayMesh Body => _body ??= BakeFood(Form, W, D, Accent);
        public ArrayMesh Lamp(int state) => _lamps[state = Math.Clamp(state, 0, 2)] ??= BakeFoodLamp(Form, W, D, state);
    }

    private static readonly Dictionary<(FoodForm, float, float), FoodSet> FoodSets = new();

    public static FoodSet Food(string kind, float w, float d)
    {
        var form = FoodFormOf(kind) ?? FoodForm.Protein;
        if (!FoodSets.TryGetValue((form, w, d), out var set)) FoodSets[(form, w, d)] = set = new FoodSet { Form = form, W = w, D = d, Accent = ViewStyle.KindColour(kind) };
        return set;
    }

    private static Model FoodSkidModel(string kind, float w, float d)
    {
        var m = new Model();
        m.AddKitMesh(Food(kind, w, d).Body, ViewStyle.KindColour(kind), body: true);
        return m;
    }

    private static ArrayMesh BakeFood(FoodForm form, float w, float d, Color accent)
    {
        var p = new AirParts();
        switch (form)
        {
            case FoodForm.Algae: AlgaeLook(p, w, d, accent); break;
            case FoodForm.Protein: ProteinLook(p, w, d, accent); break;
            default: FoodWorksLook(p, w, d, accent); break;
        }
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    // the algae shed's plan (4 x 3 m): the shed on the east 3.2 m, its window band on the south face, the harvest skid at the west end
    private static (float X, float W, float D, float H) AlgaeShed(float w, float d) => (0.35f, w - 0.9f, d - 0.4f, 1.75f);

    private static void AlgaeLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        var (sx, sw, sd, sh) = AlgaeShed(w, d);
        p.Box(new Vector3(sw, sh, sd), new Vector3(sx, deck + sh / 2, 0), FoodFoil);
        for (int i = 1; i < 6; i++) p.Box(new Vector3(0.025f, sh - 0.1f, sd + 0.02f), new Vector3(sx - sw / 2 + sw * i / 6, deck + sh / 2, 0), FoodSeam);   // the quilting
        p.Box(new Vector3(sw + 0.1f, 0.1f, sd + 0.1f), new Vector3(sx, deck + sh + 0.05f, 0), s.Shell);
        p.Box(new Vector3(sw + 0.12f, 0.12f, sd + 0.12f), new Vector3(sx, deck + 0.3f, 0), accent);   // the category band
        // the window band's frame (its glass is the lamp glow), and the panels' dark edges behind it
        p.Box(new Vector3(sw - 0.3f, 0.08f, 0.06f), new Vector3(sx, deck + 0.62f, sd / 2 + 0.02f), s.Dark);
        p.Box(new Vector3(sw - 0.3f, 0.08f, 0.06f), new Vector3(sx, deck + 1.38f, sd / 2 + 0.02f), s.Dark);
        // the roof: the CO2 feed (filter can and pipe) and the O2 vent with its gold band
        p.Cyl(0.16f, 0.4f, new Vector3(sx - sw / 4, deck + sh + 0.3f, -sd / 4), s.Filter, 12);
        p.Stack(0.05f, new Vector3(sx + sw / 3, deck + sh + 0.1f, -sd / 4), deck + sh + 0.9f, s.OxygenBand);
        p.Box(new Vector3(0.7f, 0.25f, 0.5f), new Vector3(sx + 0.2f, deck + sh + 0.22f, sd / 5), s.Machine);   // the air handler
        // the harvest skid at the west end: the pump box, the filter drum and the pipes into the shed
        float hx = -w / 2 + 0.3f;
        p.Box(new Vector3(0.42f, 0.5f, 0.7f), new Vector3(hx, deck + 0.25f, -d / 4), s.Machine);
        p.Box(new Vector3(0.44f, 0.05f, 0.72f), new Vector3(hx, deck + 0.52f, -d / 4), accent);
        p.Cyl(0.22f, 0.7f, new Vector3(hx, deck + 0.35f, d / 4), s.Shell, 14);
        p.Cyl(0.225f, 0.1f, new Vector3(hx, deck + 0.55f, d / 4), FoodCulture, 14);
        foreach (float z in new[] { -d / 4, d / 4 }) p.Cyl(0.04f, 0.5f, new Vector3(hx + 0.35f, deck + 0.6f, z), s.Steel, 6, Vector3.Right);
    }

    // the protein plant's plan (6 x 4 m): the two fermenters north-west, the electrolyser east, the bottles along the east edge, the fat reactor and the
    // dryer along the south, the radiator wing at the west
    private static (Vector3 Foot, float R, float H)[] ProteinFermenters(float w, float d, float deck) =>
        [(new Vector3(-w / 2 + 1.35f, deck, -d / 2 + 1.0f), 0.55f, 2.4f), (new Vector3(-w / 2 + 2.6f, deck, -d / 2 + 0.85f), 0.36f, 1.6f)];

    private static void LoopFermenter(AirParts p, Vector3 foot, float r, float h, Color accent, bool loop = true)
    {
        var s = ViewStyle.AirLook;
        p.Cyl(r, h, foot + new Vector3(0, h / 2, 0), s.Shell, 24);
        p.Dome(r, foot + new Vector3(0, h, 0), s.Shell);
        p.Cyl(r * 0.55f, 0.25f, foot + new Vector3(0, 0.12f, 0), s.Dark, 12);   // the skirt
        foreach (float f in new[] { 0.3f, 0.72f }) p.Cyl(r + 0.015f, Mathf.Min(0.18f, h * 0.07f), foot + new Vector3(0, h * f, 0), accent, 24);
        if (loop)
        {
            float lx = r + 0.22f, pr = Mathf.Max(0.06f, r * 0.16f);
            p.Cyl(pr, h * 0.72f, foot + new Vector3(lx, h * 0.48f, 0), s.Steel, 10);   // the downcomer
            foreach (float f in new[] { 0.12f, 0.84f }) p.Cyl(pr, 0.26f + 0.02f, foot + new Vector3(r + 0.1f, h * f, 0), s.Steel, 10, Vector3.Right);
        }
        p.Cyl(0.04f, 0.5f, foot + new Vector3(0, h + r + 0.2f, 0), s.Steel, 6);   // the off-gas line
        p.Box(new Vector3(0.3f, h, 0.04f), foot + new Vector3(0, h / 2, -r - 0.04f), s.Dark);   // the ladder on the north side
    }

    private static void ProteinLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d);
        var ferm = ProteinFermenters(w, d, deck);
        LoopFermenter(p, ferm[0].Foot, ferm[0].R, ferm[0].H, accent);
        LoopFermenter(p, ferm[1].Foot, ferm[1].R, ferm[1].H, accent, loop: false);
        // the electrolyser: a cabinet with its stack ribs and the finned cooler on top
        float ex = w / 2 - 1.25f, ez = -d / 2 + 0.95f;
        p.Box(new Vector3(1.6f, 1.3f, 1.3f), new Vector3(ex, deck + 0.65f, ez), s.Machine);
        for (int i = 0; i < 6; i++) p.Box(new Vector3(0.04f, 1.1f, 1.32f), new Vector3(ex - 0.7f + i * 0.28f, deck + 0.65f, ez), s.Fin);
        p.Box(new Vector3(1.62f, 0.08f, 1.32f), new Vector3(ex, deck + 1.32f, ez), accent);
        p.Box(new Vector3(1.2f, 0.25f, 0.9f), new Vector3(ex, deck + 1.5f, ez), s.Fin);
        // the hydrogen bullet (red band) along the east edge, the oxygen bottle (gold band) beside it
        p.Cyl(0.3f, 1.5f, new Vector3(w / 2 - 0.4f, deck + 0.4f, 0.55f), s.Shell, 16, Vector3.Back);
        p.Cyl(0.31f, 0.14f, new Vector3(w / 2 - 0.4f, deck + 0.4f, 0.25f), s.CoBand, 16, Vector3.Back);
        p.Bottle(0.22f, 1.4f, new Vector3(w / 2 - 1.05f, deck, 0.35f), s.Shell, s.OxygenBand);
        // the fat reactor lying along the south edge, and the dryer box with its cyclone
        float rx = -w / 2 + 0.4f + w * 0.24f, rz = d / 2 - 0.55f;
        p.Cyl(0.32f, w * 0.44f, new Vector3(rx, deck + 0.45f, rz), s.Steel, 18, Vector3.Right);
        p.Cyl(0.33f, 0.14f, new Vector3(rx + w * 0.1f, deck + 0.45f, rz), accent, 18, Vector3.Right);
        foreach (float f in new[] { -0.4f, 0.4f }) p.Box(new Vector3(0.12f, 0.2f, 0.5f), new Vector3(rx + f * w * 0.2f, deck + 0.1f, rz), s.Dark);
        float dx = w / 2 - 1.2f;
        p.Box(new Vector3(1.0f, 0.9f, 0.8f), new Vector3(dx, deck + 0.45f, rz - 0.05f), s.Shell);
        p.Cyl(0.2f, 0.5f, new Vector3(dx + 0.25f, deck + 1.15f, rz - 0.05f), s.Shell, 12);
        p.Cyl(0.2f, 0.25f, new Vector3(dx + 0.25f, deck + 0.78f, rz - 0.05f), s.Shell, 12, Vector3.Down, top: 0.25f);   // the cyclone's cone, point down into the box
        // the radiator at the west, tilted to the sky, on two posts
        p.Box(new Vector3(0.05f, 1.2f, 1.5f), new Vector3(-w / 2 + 0.45f, deck + 1.35f, d / 2 - 1.35f), s.Radiator, new Vector3(0, 0, 30));
        foreach (float z in new[] { -0.5f, 0.5f }) p.Cyl(0.04f, 1.0f, new Vector3(-w / 2 + 0.6f, deck + 0.5f, d / 2 - 1.35f + z), s.Dark, 6);
        // the gas header from the electrolyser to the fermenter
        p.Cyl(0.05f, ex - 0.8f - ferm[0].Foot.X - ferm[0].R, new Vector3((ex - 0.8f + ferm[0].Foot.X + ferm[0].R) / 2, deck + 1.1f, ez), s.Steel, 6, Vector3.Right);
    }

    // the food works' plan (16 x 12 m): the electrolyser hall north-west, the two big fermenters north-east, the gas spheres east, the pipe rack between,
    // the fat reactor and the dryer house south, the radiator bank west
    private static (float X, float Z, float W, float D, float H) WorksHallFood(float w, float d) => (-w / 2 + 0.6f + w * 0.27f, -d / 2 + 0.5f + d * 0.2f, w * 0.54f, d * 0.4f, 2.6f);
    private static (Vector3 Foot, float R, float H)[] WorksFermenters(float w, float d, float deck) =>
        [(new Vector3(w / 2 - 4.4f, deck, -d / 2 + 2.0f), 1.25f, 5.0f), (new Vector3(w / 2 - 1.9f, deck, -d / 2 + 2.0f), 1.25f, 5.0f)];

    private static void FoodWorksLook(AirParts p, float w, float d, Color accent)
    {
        var s = ViewStyle.AirLook;
        float deck = p.Skid(w, d, margin: 0.1f, plate: 0.15f);
        var (hx, hz, hw, hd, hh) = WorksHallFood(w, d);
        p.Box(new Vector3(hw, hh, hd), new Vector3(hx, deck + hh / 2, hz), s.Shell);
        p.Box(new Vector3(hw + 0.06f, 0.16f, hd + 0.06f), new Vector3(hx, deck + hh - 0.08f, hz), accent);
        for (int i = 0; i < 6; i++)
        {
            float x = hx - hw / 2 + 0.9f + i * (hw - 1.8f) / 5;
            p.Box(new Vector3(0.6f, 0.4f, hd * 0.6f), new Vector3(x, deck + hh + 0.2f, hz), s.Fin);   // a stack bay's roof vent
            p.Box(new Vector3(0.05f, hh - 0.3f, hd + 0.02f), new Vector3(x + (hw - 1.8f) / 10, deck + (hh - 0.3f) / 2, hz), s.Seam);
        }
        p.Box(new Vector3(1.4f, 2.0f, 0.1f), new Vector3(hx - hw / 4, deck + 1.0f, hz + hd / 2 + 0.03f), s.Machine);   // the roll-up door
        foreach (var f in WorksFermenters(w, d, deck))
        {
            LoopFermenter(p, f.Foot, f.R, f.H, accent);
            p.Cyl(f.R + 0.45f, 0.06f, f.Foot + new Vector3(0, f.H * 0.78f, 0), s.Hazard, 20);   // the catwalk ring
            p.Cyl(f.R + 0.42f, 0.04f, f.Foot + new Vector3(0, f.H * 0.78f + 0.5f, 0), s.Hazard, 20);   // its rail
        }
        // the gas spheres on legs: hydrogen (red band) and oxygen (gold band)
        foreach (var (z, band) in new[] { (d / 2 - 4.2f, s.CoBand), (d / 2 - 2.0f, s.OxygenBand) })
        {
            var c = new Vector3(w / 2 - 1.6f, deck + 1.9f, z);
            p.Ball(1.0f, c, s.Shell);
            p.Cyl(1.01f, 0.18f, c, band, 20);
            foreach (float a in new[] { 0.6f, 2.2f, 3.8f, 5.4f })
                p.Strut(c + new Vector3(Mathf.Cos(a) * 0.85f, -0.3f, Mathf.Sin(a) * 0.85f), new Vector3(c.X + Mathf.Cos(a) * 1.05f, deck, c.Z + Mathf.Sin(a) * 1.05f), 0.06f, s.Dark);
        }
        // the pipe rack from the hall to the fermenters
        float rackY = deck + 3.1f, rx0 = hx + hw / 2, rx1 = WorksFermenters(w, d, deck)[0].Foot.X - 1.3f;
        for (float x = rx0 + 0.3f; x <= rx1; x += 1.6f)
            p.Box(new Vector3(0.12f, 3.1f, 0.12f), new Vector3(x, deck + 1.55f, hz + 0.8f), s.Dark);
        foreach (float dz in new[] { 0.55f, 0.8f, 1.05f })
            p.Cyl(0.08f, rx1 - rx0 + 1.0f, new Vector3((rx0 + rx1) / 2 + 0.3f, rackY, hz + dz), s.Steel, 8, Vector3.Right);
        // the fat reactor along the south edge and the dryer house with its stack
        float fx = -w / 2 + 1.2f + w * 0.24f, fz = d / 2 - 1.3f;
        p.Cyl(0.75f, w * 0.44f, new Vector3(fx, deck + 0.95f, fz), s.Steel, 20, Vector3.Right);
        p.Cyl(0.77f, 0.3f, new Vector3(fx + w * 0.12f, deck + 0.95f, fz), accent, 20, Vector3.Right);
        foreach (float f in new[] { -0.4f, 0f, 0.4f }) p.Box(new Vector3(0.25f, 0.4f, 1.2f), new Vector3(fx + f * w * 0.2f, deck + 0.2f, fz), s.Dark);
        float dx = w / 2 - 5.0f, dz2 = d / 2 - 1.6f;
        p.Box(new Vector3(2.6f, 2.2f, 2.2f), new Vector3(dx, deck + 1.1f, dz2), s.Shell);
        p.Box(new Vector3(2.62f, 0.12f, 2.22f), new Vector3(dx, deck + 2.2f, dz2), accent);
        p.Cyl(0.55f, 1.3f, new Vector3(dx - 0.5f, deck + 2.85f, dz2), s.Shell, 16);   // the spray tower over the house
        p.Stack(0.12f, new Vector3(dx + 0.8f, deck + 2.2f, dz2 - 0.6f), deck + 4.6f, accent);
        // the radiator bank down the west side, tilted to the sky
        for (int i = 0; i < 3; i++)
        {
            float z = -0.6f + i * 2.4f;
            p.Box(new Vector3(0.06f, 2.1f, 2.1f), new Vector3(-w / 2 + 0.9f, deck + 1.6f, z + 1.2f), s.Radiator, new Vector3(0, 0, 30));
            p.Cyl(0.06f, 1.3f, new Vector3(-w / 2 + 1.25f, deck + 0.65f, z + 1.2f), s.Dark, 6);
        }
    }

    private static ArrayMesh BakeFoodLamp(FoodForm form, float w, float d, int state)
    {
        var s = ViewStyle.AirLook;
        var p = new AirParts();
        var colour = s.Lamp[state];
        bool making = state == 1;
        void Beacon(Vector3 at, float size = 0.1f)
        {
            p.Box(new Vector3(size * 1.3f, size * 0.4f, size * 1.3f), at - new Vector3(0, size * 0.6f, 0), s.Dark);
            p.Box(new Vector3(size, size, size), at, colour);
        }
        void SightGlass(Vector3 foot, float r, float h)
        {
            // a tall window up the fermenter's south face: the broth inside, lit while it grows
            p.Box(new Vector3(r * 0.45f, h * 0.5f, 0.05f), foot + new Vector3(0, h * 0.5f, r + 0.01f), making ? FoodBrothLit : FoodBroth.Darkened(0.5f));
        }
        const float deck = 0.2f;
        switch (form)
        {
            case FoodForm.Algae:
            {
                var (sx, sw, sd, sh) = AlgaeShed(w, d);
                Beacon(new Vector3(sx + sw / 2 - 0.2f, deck + sh + 0.25f, sd / 2 - 0.2f));
                // the window band: the panels behind it, culture green, lit by their LEDs while it makes
                int panels = 9;
                float bw = sw - 0.3f;
                for (int i = 0; i < panels; i++)
                {
                    var c = making ? FoodCultureLit : FoodCulture.Darkened(0.35f);
                    p.Box(new Vector3(bw / panels - 0.05f, 0.68f, 0.04f), new Vector3(sx - bw / 2 + bw * (i + 0.5f) / panels, deck + 1.0f, sd / 2 + 0.01f), i % 2 == 0 ? c : c.Darkened(0.12f));
                }
                break;
            }
            case FoodForm.Protein:
            {
                var ferm = ProteinFermenters(w, d, deck);
                foreach (var f in ferm) SightGlass(f.Foot, f.R, f.H);
                Beacon(new Vector3(w / 2 - 1.25f + 0.6f, deck + 1.75f, -d / 2 + 0.95f + 0.4f));
                break;
            }
            default:
            {
                foreach (var f in WorksFermenters(w, d, 0.23f)) SightGlass(f.Foot, f.R, f.H);
                var (hx, hz, hw, hd, hh) = WorksHallFood(w, d);
                Beacon(new Vector3(hx + hw / 2 - 0.4f, 0.23f + hh + 0.15f, hz + hd / 2 - 0.3f), 0.18f);
                Beacon(new Vector3(WorksFermenters(w, d, 0.23f)[1].Foot.X, 0.23f + 5.0f + 1.25f + 0.55f, -d / 2 + 2.0f), 0.16f);
                break;
            }
        }
        return MeshMerge.Build(p.Parts);
    }
}
