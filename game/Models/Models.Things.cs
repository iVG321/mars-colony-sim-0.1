using MarsColony.Data;

namespace MarsColony.View.Models;

/// <summary>SKELETON 18b: the small things the crew make for their rooms (data/upgrades.json, those with "people"). Plain, but seen at once with the roof off: strong colours, warm lamps.</summary>
public static partial class Models
{
    static readonly Color QuiltA = new(0.72f, 0.20f, 0.12f, HullLook.Matte), QuiltB = new(0.92f, 0.70f, 0.26f, HullLook.Matte), QuiltC = new(0.16f, 0.42f, 0.46f, HullLook.Matte), ThingGlow = new(1.0f, 0.42f, 0.12f);

    /// <summary>A fat mattress on steel springs under every sleeper, a patchwork quilt over it.</summary>
    private static void FitSpringBeds(FitBuild f)
    {
        var p = f.P;
        foreach (var spot in f.Host().Places.Where(b => b.Spot == IndoorSpot.Bunk))
        {
            var b = new Fit(p.Inside, spot.At, spot.YawDeg);
            for (int k = 0; k < 6; k++) foreach (float s in Sides) b.Cyl(0.035f, 0.10f, s * 0.26f, -0.05f, -0.75f + k * 0.30f, FitSteel, seg: 8);
            b.Box(0.80f, 0.12f, 1.92f, 0, 0.05f, 0, FitPaper);
            for (int k = 0; k < 5; k++) foreach (float s in Sides)
                b.Box(0.41f, 0.035f, 0.27f, s * 0.205f, 0.125f, 0.22f - k * 0.27f, (k + (s > 0 ? 1 : 0)) % 3 == 0 ? QuiltA : (k + (s > 0 ? 1 : 0)) % 3 == 1 ? QuiltB : QuiltC);
            b.Box(0.56f, 0.12f, 0.32f, 0, 0.16f, 0.74f, FitPaper);
        }
    }

    /// <summary>The long table: over where the round one was, with benches, plates and a pot that steams.</summary>
    private static void FitLongTable(FitBuild f)
    {
        var b = new Fit(f.P.Inside, Vector3.Zero, 0);
        b.Box(2.30f, 0.06f, 1.16f, 0, 0.79f, 0, new Color(0.62f, 0.40f, 0.22f, HullLook.Matte));
        b.Box(2.34f, 0.03f, 1.20f, 0, 0.755f, 0, FitSteel);
        foreach (float x in Sides) { b.Box(0.08f, 0.74f, 0.90f, x * 0.98f, 0.37f, 0, FitSteel); }
        b.Box(2.30f, 0.008f, 0.34f, 0, 0.824f, 0, QuiltA);   // a cloth down the middle
        b.Cyl(0.17f, 0.18f, 0, 0.92f, 0, FitDark, seg: 16); b.Cyl(0.15f, 0.02f, 0, 1.01f, 0, QuiltB, seg: 16);
        foreach (float x in new[] { -0.72f, 0f, 0.72f }) foreach (float z in Sides)
        {
            b.Cyl(0.12f, 0.015f, x, 0.83f, z * 0.40f, FitPaper, seg: 14); b.Cyl(0.035f, 0.09f, x + 0.19f, 0.865f, z * 0.38f, z > 0 ? FitOrange : RoomTeal, seg: 8);
        }
        foreach (float z in Sides) { b.Box(1.9f, 0.05f, 0.26f, 0, 0.44f, z * 0.86f, FitTop); foreach (float x in Sides) b.Box(0.05f, 0.42f, 0.22f, x * 0.8f, 0.21f, z * 0.86f, FitDark); }
    }

    /// <summary>The warm rail with what is worn under a suit, over the bench of the lock.</summary>
    private static void FitSuitRack(FitBuild f)
    {
        var p = f.P; var b = new Fit(p.Inside, new Vector3(0, LockFloorY, 0), 0);
        foreach (float x in Sides) b.Cyl(0.03f, 1.55f, x * 0.62f, 0.78f, 0, FitSteel, seg: 8);
        b.Box(1.34f, 0.05f, 0.05f, 0, 1.52f, 0, FitSteel);
        for (int k = 0; k < 4; k++)
        {
            float x = -0.45f + k * 0.30f; var c = k % 2 == 0 ? RoomBlue : FitOrange;
            b.Box(0.22f, 0.46f, 0.09f, x, 1.24f, 0, c); foreach (float s in Sides) { b.Box(0.06f, 0.40f, 0.08f, x + s * 0.14f, 1.25f, 0, c.Darkened(0.12f)); b.Box(0.09f, 0.38f, 0.08f, x + s * 0.06f, 0.83f, 0, c.Darkened(0.2f)); }
        }
        b.Box(1.2f, 0.10f, 0.14f, 0, 0.56f, 0.14f, FitDark);
        p.LampBox(1.1f, 0.05f, 0.03f, 0, LockFloorY + 0.57f, 0.22f, ThingGlow);
    }

    /// <summary>A stove with a heap of stones on it, glowing, and two steps to sit on.</summary>
    private static void FitSauna(FitBuild f)
    {
        var p = f.P; var b = new Fit(p.Inside, Vector3.Zero, 0);
        b.Box(0.50f, 0.52f, 0.42f, 0, 0.30f, 0, FitDark);
        foreach (float x in Sides) foreach (float z in Sides) b.Box(0.05f, 0.08f, 0.05f, x * 0.2f, 0.03f, z * 0.16f, FitSteel);
        b.Box(0.56f, 0.04f, 0.48f, 0, 0.58f, 0, FitSteel);
        for (int k = 0; k < 11; k++) p.Inside.Add((new SphereMesh { Radius = 0.09f, Height = 0.14f, RadialSegments = 7, Rings = 4 }, new Transform3D(Basis.Identity, new Vector3(-0.17f + k % 4 * 0.115f, 0.66f + k / 8 * 0.08f, -0.13f + k / 4 % 3 * 0.13f)), UpBrickB));
        p.LampBox(0.34f, 0.20f, 0.02f, 0, 0.30f, 0.22f, ThingGlow); p.LampBox(0.34f, 0.20f, 0.02f, 0, 0.30f, -0.22f, ThingGlow);
        b.Cyl(0.05f, 1.5f, 0.18f, 1.35f, 0.14f, FitSteel, seg: 10);
        b.Cyl(0.11f, 0.16f, -0.42f, 0.08f, 0.02f, FitTop, 0.12f, 12); b.Box(0.02f, 0.3f, 0.02f, -0.40f, 0.26f, 0.02f, FitTop, roll: 20);   // the bucket
    }

    /// <summary>Table football, on top of the round table.</summary>
    private static void FitTableFootball(FitBuild f)
    {
        var b = new Fit(f.P.Inside, new Vector3(0, 0.76f, 0), 0);
        b.Box(1.44f, 0.06f, 0.84f, 0, 0.05f, 0, FitDark);
        b.Box(1.34f, 0.02f, 0.72f, 0, 0.09f, 0, new Color(0.18f, 0.48f, 0.24f, HullLook.Matte));
        b.Box(0.02f, 0.006f, 0.72f, 0, 0.103f, 0, FitPaper); b.Cyl(0.11f, 0.006f, 0, 0.102f, 0, FitPaper, seg: 16);
        foreach (float z in Sides) b.Box(1.44f, 0.20f, 0.05f, 0, 0.15f, z * 0.40f, new Color(0.62f, 0.40f, 0.22f, HullLook.Matte));
        foreach (float x in Sides) b.Box(0.05f, 0.20f, 0.84f, x * 0.70f, 0.15f, 0, new Color(0.62f, 0.40f, 0.22f, HullLook.Matte));
        for (int k = 0; k < 6; k++)
        {
            float x = -0.55f + k * 0.22f; bool red = k % 2 == 0;
            b.Cyl(0.014f, 1.30f, x, 0.24f, red ? 0.10f : -0.10f, FitSteel, seg: 6, pitch: 90);
            b.Cyl(0.03f, 0.14f, x, 0.24f, red ? 0.76f : -0.76f, FitDark, seg: 8, pitch: 90);
            for (int m = 0; m < 3; m++) b.Box(0.05f, 0.14f, 0.06f, x, 0.19f, -0.22f + m * 0.22f, red ? QuiltA : RoomBlue);
        }
        b.Cyl(0.025f, 0.05f, 0.1f, 0.13f, 0.06f, FitPaper, seg: 8);
    }
}
