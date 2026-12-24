using Godot;

namespace MarsColony.View.Models;

/// <summary>Food and soil (12-23): the composter. What grows in the beds is in Models.Crops.cs.</summary>
public static partial class Models
{
    static readonly Color CompostDark = new(0.075f, 0.05f, 0.035f, HullLook.Soil);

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
            p.Cyl(r + 0.05f, 0.07f, x0 + 0.33f * len, y, z, k.Dark, new Vector3(0, 0, 90), seg: 24);   // the gear ring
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
        p.Bin(w - 1.0f, 0.62f, 0.86f, 0.15f, top, d / 2 - 0.66f, ViewStyle.AirLook.Skid, CompostDark);
        foreach (var (x, r, up) in new[] { (-1.25f, 0.24f, 0.28f), (-0.7f, 0.22f, 0.19f), (0.75f, 0.24f, 0.30f), (1.3f, 0.22f, 0.20f) }) p.Heap(r, up, x, top + 0.44f, d / 2 - 0.66f, CompostDark);
    }
}
