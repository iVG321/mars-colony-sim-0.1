using Godot;

namespace MarsColony.View.Models;

/// <summary>
/// The food ladder's looks (12-21 food port), copied across from the old game's food pass (reference/old-view/Models.Food.cs, asset pass 9,
/// Ivo 2026-12-07: one proper model per building, tier by tier): the greenhouse and grow bay as regolith-bermed vaults with sun collectors on the
/// ridge, the farm hall as a low regolith-covered barrel vault with collector glazing along its crown (beds, luminaires and the tending gantry
/// inside, shown in a cutaway), and the algae tanks, protein plant and food works as skids. Baked once per look and footprint; the old game's
/// lit and crop state meshes are left out (the culture panels and sight glasses are baked in their making colours).
/// </summary>
public static partial class Models
{
    public enum GreenForm { Module, Vault, Hall }

    private static readonly Color FoodCultureLit = new(0.30f, 0.95f, 0.45f), FoodBrothLit = new(1.0f, 0.86f, 0.45f);

    /// <summary>The greenhouse form of a header model name.</summary>
    private static GreenForm GreenFormOf(string? look) => look switch
    {
        "farm_hall" => GreenForm.Hall,
        "greenhouse" or "grow_bay" => GreenForm.Vault,
        _ => GreenForm.Module,
    };

    /// <summary>A greenhouse's height (m) for its form: the vault's crown, the hall's low vault (old view.height).</summary>
    public static float GreenHeight(string model) => GreenFormOf(model) == GreenForm.Hall ? 4.6f : 2.8f;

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
        var form = GreenFormOf(p.Variant);   // the header model name, passed as the look's variant (Models.For)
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
                p.Box(b.L - 0.02f, 0.06f, b.D - 0.02f, b.X, y + b.Y + 0.69f, b.Z, k.Dark);   // under the next tray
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
            float rail = 2.7f, across = Mathf.Min(w, d) * 0.30f;   // where the vault is high enough for it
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
                // (the grow module draws its own roof kit: Models.Build.cs GrowModule)
                break;
            case GreenForm.Vault:
                BermVault(p, w, d, h);
                CutOpen(p, new CutSpec(w / 2, d / 2, 0.05f, KitWallM + 0.08f, h + 0.7f, Mathf.Min(w, d) / 2, CutShape.Barrel) { AlongZ = d > w, Into = 0.18f, IntoTop = 0.35f, LowWalls = true, Soil = true, AllWhole = true, Deck = new Color(0.46f, 0.52f, 0.46f) },
                    (on, _) => GreenDress(on, w, d, ends: true));
                break;
            default:
                LowVault(p, w, d, h);
                CutOpen(p, new CutSpec(w / 2, d / 2, 0.05f, KitWallM + 0.08f, h, -HallVault(w, d, h).Radius, CutShape.Barrel) { AlongZ = d > w, Into = 0.18f, IntoTop = 0.35f, LowWalls = true, Soil = true, AllWhole = true, Deck = new Color(0.46f, 0.52f, 0.46f) },
                    (on, _) => GreenDress(on, w, d, ends: true));
                break;
        }
        p.Layer = KitParts.Layers.Body;
    }

    private static float LuminaireY(GreenForm form, float w, float d, Bed b)
    {
        float edge = Mathf.Min(GreenRoofY(form, w, d, form == GreenForm.Hall ? 4.6f : 2.8f, b.X - b.L / 2, b.Z), GreenRoofY(form, w, d, form == GreenForm.Hall ? 4.6f : 2.8f, b.X + b.L / 2, b.Z));
        return Mathf.Clamp(Mathf.Min(b.Y + 1.0f, edge - 0.35f), b.Y + 0.55f, 2.4f);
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
        var regolith = HullLook.Earthy(k.Brick.Darkened(0.08f));
        p.Roof.Add((Extrude(berm, bermN, length - 0.12f, 0f), new Transform3D(turn, Vector3.Zero), regolith));
        // the bagged-regolith courses: a faint step every ~1.2 m along the mound, so it reads as built, not a hill
        int courses = Math.Max(2, (int)(length / 1.2f));
        for (int i = 1; i < courses; i++)
            p.Roof.Add((Extrude(berm, bermN, 0.08f, 0.03f), new Transform3D(turn, turn * new Vector3(-length / 2 + length * i / courses, 0, 0)), HullLook.Dull(k.Brick.Darkened(0.16f))));
        // the portal arch round each end, white, proud of the mound
        foreach (float end in new[] { -1f, 1f })
            p.Roof.Add((Extrude(berm, bermN, 0.3f, 0.12f), new Transform3D(turn, turn * new Vector3(end * (length / 2 - 0.15f), 0, 0)), ViewStyle.HullWhite));
        foreach (float side in new[] { -1f, 1f })
            p.RoofLit.Add((new BoxMesh { Size = new Vector3(length + 0.1f, 0.14f, 0.3f) }, new Transform3D(turn, turn * new Vector3(0, y0 + 0.07f, side * (span / 2 + 0.03f))), p.Accent));
        float reach = h + 0.7f - y0;
        GreenTrim(p, length, span, a => y0 + reach * Mathf.Sqrt(Mathf.Max(0, 1 - 4 * a * a / (span * span))), w >= d);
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
        p.Roof.Add((Extrude(vault, vaultN, v.Length - 0.12f, 0f), new Transform3D(v.Turn, Vector3.Zero), HullLook.Earthy(k.Brick.Darkened(0.08f))));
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
        GreenTrim(p, v.Length, v.Span, a => h - v.Radius + Mathf.Sqrt(Mathf.Max(0, v.Radius * v.Radius - a * a)), w >= d);
        var keep = p.Layer;
        p.Layer = KitParts.Layers.Roof;
        foreach (var foot in GreenCollectors(GreenForm.Hall, w, d, h)) Collector(p, foot);
        p.Layer = keep;
    }
}
