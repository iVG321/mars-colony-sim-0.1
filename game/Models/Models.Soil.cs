using Godot;

namespace MarsColony.View.Models;

/// <summary>Food and soil (12-23): the composter, and the beds of a greenhouse as they change: the soil's top and the crop on it, each one mesh a look
/// and size, coloured and grown by SoilLayer.</summary>
public static partial class Models
{
    static readonly Color CompostDark = new(0.075f, 0.05f, 0.035f, HullLook.Soil);
    private static readonly Dictionary<string, (Mesh Soil, Mesh Crop, float Y)> SoilBedMeshes = new();

    /// <summary>A greenhouse's beds in its own space: the soil's top, and its crop with the stems' feet at 0 (scale it up from there), both to stand at Y.</summary>
    public static (Mesh Soil, Mesh Crop, float Y) SoilBeds(string model, float w, float d)
    {
        string key = $"{model}|{w}|{d}";
        if (SoilBedMeshes.TryGetValue(key, out var made)) return made;
        var beds = GreenBeds(GreenFormOf(model), w, d);
        var soil = new List<(Mesh, Transform3D, Color)>(); var crop = new List<(Mesh, Transform3D, Color)>();
        var rng = new RandomNumberGenerator { Seed = 7 };
        var leaf = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 6, Rings = 3 };
        var clod = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 5, Rings = 2 };
        foreach (var b in beds)
        {
            soil.Add((new BoxMesh { Size = new Vector3(b.L - 0.06f, 0.05f, b.D - 0.06f) }, new Transform3D(Basis.Identity, new Vector3(b.X, 0.01f, b.Z)), Colors.White));
            // two ridges along the bed with clods on them, a plant every 45 cm on each
            foreach (float z in new[] { -b.D * 0.24f, b.D * 0.24f })
            {
                soil.Add((new CylinderMesh { TopRadius = 0.11f, BottomRadius = 0.11f, Height = b.L - 0.12f, RadialSegments = 8, Rings = 1 },
                    new Transform3D(new Basis(Vector3.Forward, Mathf.Pi / 2).Scaled(new Vector3(1, 0.6f, 1)), new Vector3(b.X, 0.03f, b.Z + z)), Colors.White));
                int n = Math.Max(1, (int)((b.L - 0.3f) / 0.45f));
                for (int i = 0; i < n; i++)
                {
                    float x = b.X - b.L / 2 + 0.15f + (i + 0.5f) * (b.L - 0.3f) / n + rng.RandfRange(-0.06f, 0.06f);
                    float s = rng.RandfRange(0.04f, 0.09f), shade = rng.RandfRange(0.75f, 1.2f);
                    soil.Add((clod, new Transform3D(Basis.FromScale(new Vector3(s * 1.4f, s, s)), new Vector3(x + 0.2f, 0.09f, b.Z + z + rng.RandfRange(-0.08f, 0.08f))), new Color(shade, shade, shade)));
                    float tall = rng.RandfRange(0.30f, 0.48f), g = rng.RandfRange(0.8f, 1.15f), turn = rng.RandfRange(0, Mathf.Tau);
                    crop.Add((new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.02f, Height = tall, RadialSegments = 4, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(x, tall / 2, b.Z + z)), new Color(0.7f, 0.8f, 0.6f)));
                    for (int k = 0; k < 5; k++)
                    {
                        float a = turn + k * Mathf.Tau / 5, up = tall * (0.45f + 0.13f * k);
                        var tilt = new Basis(Vector3.Up, -a) * new Basis(Vector3.Forward, -0.5f) * Basis.FromScale(new Vector3(0.24f, 0.035f, 0.14f));
                        crop.Add((leaf, new Transform3D(tilt, new Vector3(x + Mathf.Cos(a) * 0.10f, up, b.Z + z + Mathf.Sin(a) * 0.10f)), new Color(g, g, g * 0.9f)));
                    }
                }
            }
        }
        return SoilBedMeshes[key] = (MeshMerge.Build(soil), MeshMerge.Build(crop), KitFloorM + beds[0].Y + 0.02f);
    }

    /// <summary>The composter: two insulated drums on rollers with their drive between them, a hopper that feeds them, a blower with its carbon filter,
    /// and the heap in its bin along the south side.</summary>
    private static void Composter(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        float top = p.Bed(w, d), north = -d / 2 + 0.95f;
        float len = w - 1.7f, x0 = 0.25f;
        foreach (float z in new[] { north, north + 1.35f })
        {
            const float r = 0.56f;
            float y = top + 0.22f + r;
            p.Cyl(r, len, x0, y, z, ViewStyle.HullWhite, new Vector3(0, 0, 90), seg: 24);
            foreach (float a in new[] { -0.5f, -0.17f, 0.17f, 0.5f }) p.Cyl(r + 0.035f, 0.09f, x0 + a * (len - 0.12f), y, z, f, new Vector3(0, 0, 90), seg: 24);
            p.Cyl(r + 0.05f, 0.07f, x0 + 0.33f * len, y, z, k.Steel, new Vector3(0, 0, 90), seg: 24);   // the gear ring
            p.Cyl(r * 0.45f, 0.10f, x0 + len / 2 + 0.05f, y, z, CompostDark, new Vector3(0, 0, 90), seg: 16);   // the open mouth it falls out of
            foreach (float a in new[] { -0.36f, 0.36f })
                foreach (float s in Sides)
                {
                    p.Cyl(0.11f, 0.16f, x0 + a * len, top + 0.13f, z + s * 0.36f, k.Dark, new Vector3(0, 0, 90), seg: 12);
                    p.Box(0.24f, 0.10f, 0.12f, x0 + a * len, top + 0.05f, z + s * 0.36f, f);
                }
        }
        // the drive between them, the feed hopper at the west end, the blower and its filter
        p.Case(0.6f, 0.42f, 0.36f, x0 + 0.33f * len, top, north + 0.67f, ViewStyle.Shop.Crane);
        float hx = -w / 2 + 0.62f;
        p.Funnel(0.48f, 0.55f, 1.05f, hx, top, north + 0.2f, ViewStyle.HullWhite, WorksSoil);
        p.Pipe(0.09f, k.Steel, new Vector3(hx, top + 1.0f, north + 0.2f), new Vector3(hx, top + 0.78f, north + 0.5f), new Vector3(x0 - len / 2, top + 0.78f, north + 0.5f));
        p.Case(0.62f, 0.75f, 0.6f, hx, top, north + 1.45f, ViewStyle.HullWhite);
        p.Louvres(0.4f, 6, hx, top + 0.2f, north + 1.76f);
        p.Pipe(0.07f, k.Steel, new Vector3(hx, top + 0.75f, north + 1.35f), new Vector3(hx, top + 1.55f, north + 1.35f), new Vector3(x0, top + 1.55f, north + 0.68f), new Vector3(x0, top + 1.2f, north + 0.68f));
        p.Cyl(0.13f, 0.5f, hx, top + 1.7f, north + 1.35f, k.Dark, seg: 14);
        // the heap, as the drums tipped it
        p.Bin(w - 1.0f, 0.62f, 0.95f, 0.15f, top, d / 2 - 0.72f, ViewStyle.AirLook.Skid, CompostDark);
        foreach (var (x, r, up) in new[] { (-1.25f, 0.42f, 0.34f), (-0.6f, 0.36f, 0.22f), (0.95f, 0.43f, 0.38f), (1.55f, 0.34f, 0.20f) }) p.Heap(r, up, x, top + 0.44f, d / 2 - 0.72f, CompostDark);
    }
}
