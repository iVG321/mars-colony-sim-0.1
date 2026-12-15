namespace MarsColony.Game.View;

/// The pressurized rover (props pass, Ivo 2026-12-08: art/model_target_v1.png), checked against NASA's Space Exploration Vehicle / Lunar Electric
/// Rover (about 4.5 m long, 3 m tall, a pressurized cabin on a wheeled chassis with pivoting wheels, two suitports on the aft bulkhead so the crew
/// step out without an airlock) and the target's small white six-wheeler.
public static partial class Models
{
    private static readonly Color RvWhite = new(0.9f, 0.89f, 0.86f), RvPanel = new(0.82f, 0.81f, 0.78f), RvGrey = new(0.5f, 0.51f, 0.53f),
        RvDark = new(0.17f, 0.17f, 0.19f), RvTyre = new(0.26f, 0.25f, 0.24f), RvGlass = new(0.1f, 0.13f, 0.17f), RvOrange = new(0.93f, 0.48f, 0.14f),
        RvGold = new(0.8f, 0.62f, 0.25f);

    // the cabin's box: from x -2.35 (tail) to 1.75, 2.2 m wide, y 1.05 to 2.75; the nose ahead of it to x 2.45
    private const float RvTail = -2.35f, RvNose = 1.75f, RvHalfW = 0.98f, RvFloor = 1.05f, RvRoof = 2.75f;

    private static ArrayMesh RoverBody()
    {
        var p = new AirParts();
        float len = RvNose - RvTail, cx = (RvNose + RvTail) / 2, h = RvRoof - RvFloor, cy = (RvRoof + RvFloor) / 2;
        // the chassis and its rocker arms, the six wheels and their fenders
        p.Box(new Vector3(4.5f, 0.32f, 1.7f), new Vector3(-0.1f, 0.85f, 0), RvDark);
        foreach (float z in new[] { -1.0f, 1.0f })
        {
            p.Strut(new Vector3(-1.75f, 0.62f, z * 1.12f), new Vector3(0f, 0.85f, z * 0.85f), 0.07f, RvGrey);
            p.Strut(new Vector3(1.75f, 0.62f, z * 1.12f), new Vector3(0f, 0.85f, z * 0.85f), 0.07f, RvGrey);
            foreach (float x in new[] { -1.75f, 0f, 1.75f })
            {
                var hub = new Vector3(x, 0.62f, z * 1.36f);
                p.Cyl(0.62f, 0.46f, hub, RvTyre, 16, Vector3.Back);
                p.Cyl(0.5f, 0.48f, hub, RvTyre.Lightened(0.1f), 16, Vector3.Back);   // the mesh tread's inner face, a shade lighter
                for (int k = 0; k < 9; k++)   // chevron grousers round the tread
                {
                    float a = k * Mathf.Tau / 9;
                    p.Box(new Vector3(0.13f, 0.06f, 0.47f), hub + new Vector3(Mathf.Cos(a) * 0.61f, Mathf.Sin(a) * 0.61f, 0), RvDark, new Vector3(0, 0, Mathf.RadToDeg(a) + 90));
                }
                p.Cyl(0.3f, 0.1f, hub + new Vector3(0, 0, z * 0.22f), RvGrey, 12, Vector3.Back);   // the hub motor's cap
                p.Cyl(0.12f, 0.12f, hub + new Vector3(0, 0, z * 0.27f), RvDark, 8, Vector3.Back);
                p.Box(new Vector3(1.3f, 0.07f, 0.56f), new Vector3(x, 1.32f, z * 1.36f), RvWhite);    // fender
                p.Box(new Vector3(0.07f, 0.2f, 0.56f), new Vector3(x + 0.64f, 1.23f, z * 1.36f), RvWhite);
                p.Box(new Vector3(0.07f, 0.2f, 0.56f), new Vector3(x - 0.64f, 1.23f, z * 1.36f), RvWhite);
            }
        }
        // the cabin: its shell, panel seams down the sides, the orange band, and a darker skirt along the floor
        p.Box(new Vector3(len, h - 0.16f, RvHalfW * 2), new Vector3(cx, cy - 0.08f, 0), RvWhite);
        p.Box(new Vector3(len, 0.16f, RvHalfW * 2 - 0.3f), new Vector3(cx, RvRoof - 0.08f, 0), RvWhite);   // the roof, its long edges chamfered
        foreach (float z in new[] { -1f, 1f })
            p.Box(new Vector3(len, 0.22f, 0.06f), new Vector3(cx, RvRoof - 0.09f, z * (RvHalfW - 0.075f)), RvPanel, new Vector3(z * 45, 0, 0));
        p.Box(new Vector3(len + 0.02f, 0.16f, RvHalfW * 2 + 0.02f), new Vector3(cx, RvFloor + 0.08f, 0), RvGrey);
        p.Box(new Vector3(len + 0.03f, 0.24f, RvHalfW * 2 + 0.03f), new Vector3(cx, 2.05f, 0), RvOrange);
        for (float x = RvTail + 0.7f; x < RvNose - 0.3f; x += 0.7f)
            foreach (float z in new[] { -1f, 1f })
                p.Box(new Vector3(0.03f, h - 0.2f, 0.02f), new Vector3(x, cy, z * (RvHalfW + 0.01f)), RvPanel);
        // the side windows: two each side, above the band
        foreach (float z in new[] { -1f, 1f })
            foreach (float x in new[] { 0.2f, 1.05f })
                p.Box(new Vector3(0.6f, 0.36f, 0.03f), new Vector3(x, 2.43f, z * (RvHalfW + 0.015f)), RvGlass);
        // the nose: a lower bay ahead of the cabin and the sloped windscreen down to it, the bumper and winch under it
        p.Box(new Vector3(0.7f, 0.9f, RvHalfW * 2 - 0.1f), new Vector3(RvNose + 0.35f, 1.5f, 0), RvWhite);
        p.Box(new Vector3(0.72f, 0.2f, RvHalfW * 2 - 0.08f), new Vector3(RvNose + 0.35f, 2.05f, 0), RvOrange);
        p.Box(new Vector3(0.1f, 0.95f, RvHalfW * 2 - 0.2f), new Vector3(RvNose + 0.3f, 2.38f, 0), RvGlass, new Vector3(0, 0, 38));
        p.Box(new Vector3(0.95f, 0.06f, RvHalfW * 2 - 0.1f), new Vector3(RvNose + 0.15f, 2.73f, 0), RvWhite, new Vector3(0, 0, 38));   // the screen's hood
        p.Box(new Vector3(0.3f, 0.25f, 1.8f), new Vector3(RvNose + 0.8f, 1.0f, 0), RvDark);
        p.Cyl(0.12f, 0.3f, new Vector3(RvNose + 0.92f, 1.0f, 0), RvGrey, 8, Vector3.Back);
        // the tail: the two suitports (a ring, the hatch, a grab bar), the ladder, a step
        foreach (float z in new[] { -0.5f, 0.5f })
        {
            var port = new Vector3(RvTail - 0.03f, 1.95f, z);
            p.Cyl(0.36f, 0.08f, port, RvGrey, 14, Vector3.Right);
            p.Cyl(0.29f, 0.1f, port + new Vector3(-0.02f, 0, 0), RvPanel, 14, Vector3.Right);
            p.Box(new Vector3(0.05f, 0.05f, 0.4f), port + new Vector3(-0.08f, 0.45f, 0), RvDark);
        }
        p.Box(new Vector3(0.5f, 0.06f, 1.6f), new Vector3(RvTail - 0.25f, 1.1f, 0), RvGrey);
        foreach (float z in new[] { -0.95f, -0.7f })
            p.Box(new Vector3(0.04f, 1.6f, 0.04f), new Vector3(RvTail - 0.05f, 1.9f, z), RvGrey);
        for (float y = 1.3f; y < 2.7f; y += 0.3f) p.Box(new Vector3(0.04f, 0.03f, 0.29f), new Vector3(RvTail - 0.05f, y, -0.825f), RvGrey);
        // the roof: a rack with two gas tanks, the radiator panel, the light bar, the dish and the whip
        p.Box(new Vector3(2.6f, 0.06f, 1.7f), new Vector3(-0.9f, RvRoof + 0.12f, 0), RvGrey);
        foreach (float x in new[] { -2.1f, 0.3f })
            foreach (float z in new[] { -0.8f, 0.8f })
                p.Box(new Vector3(0.06f, 0.12f, 0.06f), new Vector3(x, RvRoof + 0.06f, z), RvGrey);
        foreach (float z in new[] { -0.42f, 0.42f })
        {
            p.Cyl(0.26f, 1.8f, new Vector3(-1.05f, RvRoof + 0.42f, z), RvWhite, 12, Vector3.Right);
            p.Ball(0.26f, new Vector3(-1.95f, RvRoof + 0.42f, z), RvWhite);
            p.Ball(0.26f, new Vector3(-0.15f, RvRoof + 0.42f, z), RvWhite);
            p.Cyl(0.27f, 0.1f, new Vector3(-0.6f, RvRoof + 0.42f, z), RvOrange, 12, Vector3.Right);
        }
        p.Box(new Vector3(1.0f, 0.05f, 1.6f), new Vector3(0.75f, RvRoof + 0.18f, 0), RvPanel, new Vector3(0, 0, 8));   // radiator
        for (int k = 0; k < 6; k++) p.Box(new Vector3(0.9f, 0.02f, 0.03f), new Vector3(0.75f, RvRoof + 0.215f, -0.7f + k * 0.28f), RvGrey, new Vector3(0, 0, 8));
        p.Box(new Vector3(0.12f, 0.12f, 1.4f), new Vector3(1.4f, RvRoof + 0.08f, 0), RvDark);   // the light bar's housing (its lamps are the lamp mesh)
        p.Cyl(0.035f, 0.7f, new Vector3(-2.0f, RvRoof + 0.85f, -0.8f), RvGrey, 6);
        p.Cyl(0.3f, 0.06f, new Vector3(-2.0f, RvRoof + 1.2f, -0.8f), RvWhite, 12, new Vector3(0.6f, 1, 0), top: 0.35f);   // high-gain dish
        p.Cyl(0.02f, 1.4f, new Vector3(-2.15f, RvRoof + 0.7f, 0.85f), RvDark, 4);   // UHF whip
        // gold foil on the battery box under the tail
        p.Box(new Vector3(0.8f, 0.3f, 1.1f), new Vector3(-1.4f, 0.6f, 0), RvGold);
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static ArrayMesh RoverLamps()
    {
        var p = new AirParts();
        var white = new Color(1f, 0.96f, 0.85f);
        foreach (float z in new[] { -0.75f, 0.75f })
        {
            p.Box(new Vector3(0.05f, 0.14f, 0.3f), new Vector3(RvNose + 0.71f, 1.6f, z), white);                    // headlights
            p.Box(new Vector3(0.05f, 0.1f, 0.18f), new Vector3(RvTail - 0.03f, 1.3f, z * 1.2f), new Color(1f, 0.15f, 0.1f));   // tail lights
        }
        for (int k = 0; k < 4; k++) p.Box(new Vector3(0.04f, 0.08f, 0.22f), new Vector3(1.47f, RvRoof + 0.08f, -0.5f + k * 0.33f), white);   // light bar
        return MeshMerge.Build(p.Parts);
    }
}
