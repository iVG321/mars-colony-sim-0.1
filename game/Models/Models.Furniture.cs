namespace MarsColony.View.Models;

/// <summary>
/// What stands in the rooms, close up: chairs, tables laid for people, the galley, work desks with live screens, lockers, plants. Everything is
/// built from thin panels and small fittings, never one big block, and is baked into its room's one interior mesh. A piece stands on its own
/// foot at the origin and looks along +z; Fit puts it in the room.
/// </summary>
public static partial class Models
{
    private static readonly Color FitShell = new(0.80f, 0.79f, 0.76f, HullLook.Matte), FitDark = new(0.17f, 0.18f, 0.20f, HullLook.Matte), FitGrey = new(0.42f, 0.43f, 0.45f), FitSteel = new(0.66f, 0.67f, 0.68f),
        FitTop = new(0.70f, 0.62f, 0.50f, HullLook.Matte), FitCushion = new(0.16f, 0.31f, 0.35f, HullLook.Matte), FitOrange = new(0.86f, 0.40f, 0.12f), FitRed = new(0.70f, 0.10f, 0.08f),
        FitMug = new(0.86f, 0.84f, 0.80f, HullLook.Matte), FitFood = new(0.72f, 0.45f, 0.16f, HullLook.Matte), FitLeaf = new(0.20f, 0.42f, 0.15f, HullLook.Matte), FitLeafPale = new(0.36f, 0.55f, 0.22f, HullLook.Matte),
        FitBag = new(0.30f, 0.31f, 0.24f, HullLook.Matte), FitSoil = new(0.16f, 0.11f, 0.08f, HullLook.Matte), FitMat = new(0.23f, 0.24f, 0.26f, HullLook.Matte), FitPaper = new(0.90f, 0.89f, 0.84f, HullLook.Matte);
    /// <summary>A display that is on: parts.gdshader draws what it shows.</summary>
    private static readonly Color FitScreen = new(0.55f, 0.90f, 1.00f, HullLook.Screen);

    /// <summary>One piece of furniture being built, in its own frame.</summary>
    private readonly struct Fit(List<(Mesh, Transform3D, Color)> parts, Vector3 foot, float yawDeg)
    {
        readonly Transform3D _at = new(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), foot);

        public void Box(float sx, float sy, float sz, float x, float y, float z, Color c, float pitch = 0, float yaw = 0, float roll = 0)
        {
            var at = _at * new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(yaw), Mathf.DegToRad(roll))), new Vector3(x, y, z));
            if (c.A == HullLook.Screen) c.R = 0.2f + 0.7f * Mathf.PosMod(at.Origin.X * 1.37f + at.Origin.Z * 2.91f, 1);   // its own number: no two show the same (parts.gdshader)
            parts.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, at, c));
        }

        public void Cyl(float r, float h, float x, float y, float z, Color c, float topR = -1, int seg = 12, float pitch = 0, float roll = 0) =>
            parts.Add((new CylinderMesh { TopRadius = topR < 0 ? r : topR, BottomRadius = r, Height = h, RadialSegments = seg, Rings = 1 }, _at * new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), 0, Mathf.DegToRad(roll))), new Vector3(x, y, z)), c));

        public Fit On(float x, float y, float z, float yaw = 0) => new(parts, _at * new Vector3(x, y, z), Mathf.RadToDeg(_at.Basis.GetEuler().Y) + yaw);
    }

    // ---- seats ---------------------------------------------------------------------------------------------------------------------------------

    /// <summary>A chair: a moulded shell with a cushion, on a post and a cross foot. The seat's top is 0.47 m up (crew.gdshader sits people on it).</summary>
    private static void Chair(List<(Mesh, Transform3D, Color)> parts, Vector3 seat, float yawDeg)
    {
        var f = new Fit(parts, seat, yawDeg);
        f.Box(0.44f, 0.035f, 0.42f, 0, 0.425f, 0.01f, FitDark);
        f.Box(0.38f, 0.04f, 0.37f, 0, 0.455f, 0.02f, FitCushion);
        f.Box(0.42f, 0.30f, 0.03f, 0, 0.72f, -0.235f, FitDark, pitch: -9);
        f.Box(0.36f, 0.24f, 0.03f, 0, 0.72f, -0.212f, FitCushion, pitch: -9);
        foreach (float s in Sides)
        {
            f.Box(0.03f, 0.20f, 0.03f, 0.13f * s, 0.51f, -0.212f, FitSteel, pitch: -9);
            f.Box(0.03f, 0.03f, 0.24f, 0.235f * s, 0.64f, -0.02f, FitDark);           // the arm rest
            f.Box(0.025f, 0.20f, 0.03f, 0.235f * s, 0.535f, 0.02f, FitSteel);
        }
        f.Cyl(0.03f, 0.36f, 0, 0.24f, 0, FitSteel, seg: 8);
        f.Box(0.50f, 0.035f, 0.06f, 0, 0.045f, 0, FitGrey, yaw: 45);
        f.Box(0.50f, 0.035f, 0.06f, 0, 0.045f, 0, FitGrey, yaw: -45);
    }

    private static void Stool(List<(Mesh, Transform3D, Color)> parts, Vector3 seat)
    {
        var f = new Fit(parts, seat, 0);
        f.Cyl(0.19f, 0.05f, 0, 0.45f, 0, FitCushion, seg: 16);
        f.Cyl(0.20f, 0.02f, 0, 0.42f, 0, FitDark, seg: 16);
        f.Cyl(0.03f, 0.38f, 0, 0.22f, 0, FitSteel, seg: 8);
        f.Cyl(0.20f, 0.03f, 0, 0.02f, 0, FitGrey, 0.17f, 14);
        f.Cyl(0.13f, 0.02f, 0, 0.17f, 0, FitGrey, seg: 12);   // the foot ring
    }

    // ---- tables --------------------------------------------------------------------------------------------------------------------------------

    private static void Mug(Fit f, float x, float y, float z, Color c)
    {
        f.Cyl(0.038f, 0.09f, x, y + 0.045f, z, c, seg: 10);
        f.Cyl(0.031f, 0.004f, x, y + 0.091f, z, FitSoil, seg: 10);
        f.Box(0.012f, 0.05f, 0.03f, x, y + 0.048f, z + 0.048f, c);
    }

    private static void Tray(Fit at)
    {
        at.Box(0.34f, 0.014f, 0.24f, 0, 0.007f, 0, FitGrey);
        at.Cyl(0.075f, 0.018f, -0.06f, 0.022f, 0, FitMug, 0.09f, 14);
        at.Cyl(0.060f, 0.018f, -0.06f, 0.034f, 0, FitFood, 0.03f, 10);
        at.Box(0.06f, 0.03f, 0.05f, 0.07f, 0.03f, 0.04f, FitLeafPale);
        at.Box(0.012f, 0.006f, 0.15f, 0.12f, 0.018f, -0.01f, FitSteel);
    }

    /// <summary>What is left lying on a table top, by the table's own number, so no two are laid the same.</summary>
    private static void Laid(Fit f, float y, float reach, int own)
    {
        Color[] mugs = [FitMug, FitOrange, FitCushion];
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.DegToRad(45 + 90 * i), r = reach * 0.62f, x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
            switch ((own + i * 3) % 5)
            {
                case 0: Tray(f.On(x, y, z, 45 + 90 * i)); break;
                case 1: Mug(f, x, y, z, mugs[(own + i) % 3]); break;
                case 2:   // a tablet, still on
                    var t = f.On(x, y, z, 30 + 90 * i);
                    t.Box(0.24f, 0.012f, 0.17f, 0, 0.006f, 0, FitDark);
                    t.Box(0.21f, 0.004f, 0.14f, 0, 0.013f, 0, FitScreen);
                    break;
                case 3: Mug(f, x, y, z, mugs[(own + i + 1) % 3]); f.Box(0.15f, 0.006f, 0.21f, x * 0.6f, y + 0.003f, z * 0.6f, FitPaper, yaw: 20 + 60 * i); break;
            }
        }
        f.Cyl(0.05f, 0.06f, 0, y + 0.03f, 0, FitShell, 0.06f, 12);   // a small pot in the middle
        for (int i = 0; i < 5; i++) f.Box(0.02f, 0.13f, 0.05f, Mathf.Sin(i * 1.26f) * 0.035f, y + 0.12f, Mathf.Cos(i * 1.26f) * 0.035f, i % 2 == 0 ? FitLeaf : FitLeafPale, pitch: 24, yaw: i * 72);
    }

    private static void RoundTable(List<(Mesh, Transform3D, Color)> parts, Vector3 at, float radiusM)
    {
        var f = new Fit(parts, at, 0);
        f.Cyl(radiusM, 0.03f, 0, 0.735f, 0, FitTop, seg: 28);
        f.Cyl(radiusM + 0.012f, 0.022f, 0, 0.712f, 0, FitDark, seg: 28);
        f.Cyl(0.055f, 0.66f, 0, 0.37f, 0, FitSteel, seg: 12);
        f.Cyl(radiusM * 0.62f, 0.03f, 0, 0.02f, 0, FitGrey, radiusM * 0.55f, 20);
        f.Cyl(0.12f, 0.05f, 0, 0.055f, 0, FitGrey, 0.06f, 12);
        f.Cyl(radiusM + 0.95f, 0.010f, 0, 0.004f, 0, FitMat.Lightened(0.22f), seg: 36);   // the mat under it all, a light line near its rim
        f.Cyl(radiusM + 0.88f, 0.012f, 0, 0.004f, 0, FitMat, seg: 36);
        Laid(f, 0.75f, radiusM, (int)Mathf.Abs(Mathf.Round(at.X * 3 + at.Z * 5)));
    }

    /// <summary>A long table along x: planked top, trestles, places laid down both sides.</summary>
    private static void LongTable(Fit f, float len, float deep, int own)
    {
        f.Box(len, 0.03f, deep, 0, 0.745f, 0, FitTop);
        f.Box(len - 0.04f, 0.025f, deep - 0.04f, 0, 0.718f, 0, FitDark);
        int legs = Math.Max(2, (int)Mathf.Round(len / 1.8f) + 1);
        for (int i = 0; i < legs; i++)
        {
            float x = -len / 2 + 0.25f + (len - 0.5f) * i / (legs - 1);
            f.Box(0.05f, 0.68f, 0.05f, x, 0.36f, 0, FitSteel);
            f.Box(0.06f, 0.035f, deep * 0.8f, x, 0.02f, 0, FitGrey);
            f.Box(0.05f, 0.035f, deep * 0.7f, x, 0.69f, 0, FitGrey);
        }
        int places = Math.Max(1, (int)(len / 0.7f));
        for (int i = 0; i < places; i++)
        {
            float x = -len / 2 + len * (i + 0.5f) / places;
            foreach (float s in Sides)
                switch ((own + i * 2 + (s > 0 ? 1 : 0)) % 4)
                {
                    case 0: Tray(f.On(x, 0.76f, s * deep * 0.27f, s > 0 ? 0 : 180)); break;
                    case 1: Mug(f, x + 0.1f, 0.76f, s * deep * 0.25f, i % 2 == 0 ? FitMug : FitOrange); break;
                }
        }
    }

    private static void Bench(Fit f, float len)
    {
        f.Box(len, 0.04f, 0.28f, 0, 0.45f, 0, FitCushion);
        f.Box(len, 0.03f, 0.30f, 0, 0.415f, 0, FitDark);
        foreach (float s in Sides) { f.Box(0.05f, 0.40f, 0.24f, s * (len / 2 - 0.2f), 0.2f, 0, FitGrey); f.Box(0.08f, 0.02f, 0.30f, s * (len / 2 - 0.2f), 0.01f, 0, FitGrey); }
    }

    // ---- against a wall (the back at z = 0, the front at +z) -----------------------------------------------------------------------------------

    /// <summary>A run of cupboards under a worktop: a dark plinth, doors with gaps and handles.</summary>
    private static void Cupboards(Fit f, float len, float deep, float high, Color door)
    {
        f.Box(len, 0.09f, deep - 0.07f, 0, 0.045f, deep / 2 - 0.035f, FitDark);
        f.Box(len, high - 0.13f, deep - 0.03f, 0, 0.09f + (high - 0.13f) / 2, deep / 2 - 0.015f, FitGrey);
        f.Box(len + 0.03f, 0.04f, deep + 0.03f, 0, high - 0.02f, deep / 2 + 0.005f, FitTop);
        int doors = Math.Max(1, (int)Mathf.Round(len / 0.5f));
        float dw = len / doors;
        for (int i = 0; i < doors; i++)
        {
            float x = -len / 2 + dw * (i + 0.5f), h = high - 0.16f;
            if (i % 3 == 1)   // a stack of drawers between the doors
                for (int k = 0; k < 3; k++)
                {
                    float y = 0.10f + h * (k + 0.5f) / 3;
                    f.Box(dw - 0.02f, h / 3 - 0.015f, 0.02f, x, y, deep - 0.02f, door);
                    f.Box(dw * 0.45f, 0.018f, 0.02f, x, y + h / 6 - 0.045f, deep + 0.002f, FitDark);
                }
            else
            {
                f.Box(dw - 0.02f, h - 0.01f, 0.02f, x, 0.10f + h / 2, deep - 0.02f, door);
                f.Box(0.018f, 0.16f, 0.02f, x + (i % 2 == 0 ? 1 : -1) * (dw / 2 - 0.05f), 0.10f + h * 0.72f, deep + 0.002f, FitDark);
            }
        }
    }

    /// <summary>The galley: cupboards, a sink, the water dispenser, an oven, the coffee, and what somebody left out.</summary>
    private static void GalleyRun(Fit f, float len)
    {
        const float top = 0.90f, deep = 0.60f;
        Cupboards(f, len, deep, top, FitShell);
        float x = -len / 2;
        // the water dispenser, its tank showing the level
        f.Box(0.30f, 0.05f, 0.34f, x + 0.24f, top + 0.025f, 0.22f, FitDark);
        f.Box(0.28f, 0.50f, 0.16f, x + 0.24f, top + 0.29f, 0.13f, FitShell);
        f.Cyl(0.10f, 0.26f, x + 0.24f, top + 0.67f, 0.14f, new Color(0.30f, 0.52f, 0.62f, HullLook.Glass), seg: 14);
        f.Cyl(0.105f, 0.03f, x + 0.24f, top + 0.81f, 0.14f, FitDark, seg: 14);
        f.Box(0.05f, 0.04f, 0.08f, x + 0.24f, top + 0.33f, 0.24f, FitSteel);
        f.Box(0.10f, 0.05f, 0.01f, x + 0.24f, top + 0.46f, 0.212f, FitScreen);
        Mug(f, x + 0.24f, top + 0.05f, 0.28f, FitOrange);
        // the sink and its tap
        float sx = x + 0.72f;
        if (sx + 0.25f < len / 2)
        {
            f.Box(0.42f, 0.012f, 0.36f, sx, top + 0.004f, 0.32f, FitSteel);
            f.Box(0.36f, 0.006f, 0.30f, sx, top + 0.012f, 0.32f, FitDark);
            f.Cyl(0.014f, 0.26f, sx, top + 0.13f, 0.10f, FitSteel, seg: 8);
            f.Cyl(0.012f, 0.16f, sx, top + 0.26f, 0.18f, FitSteel, seg: 8, pitch: 90);
        }
        // the oven box
        float ox = len / 2 - 0.30f;
        if (ox - 0.28f > sx + 0.2f)
        {
            f.Box(0.50f, 0.32f, 0.38f, ox, top + 0.17f, 0.22f, FitGrey);
            f.Box(0.34f, 0.23f, 0.015f, ox - 0.06f, top + 0.17f, 0.415f, new Color(0.10f, 0.09f, 0.09f, HullLook.Glass));
            f.Box(0.09f, 0.10f, 0.012f, ox + 0.185f, top + 0.24f, 0.413f, FitScreen);
            f.Cyl(0.022f, 0.02f, ox + 0.185f, top + 0.11f, 0.415f, FitOrange, seg: 10, pitch: 90);
            f.Box(0.30f, 0.05f, 0.24f, ox - 0.02f, top + 0.36f, 0.20f, FitShell);   // boxes of rations on top
            f.Box(0.16f, 0.08f, 0.20f, ox - 0.06f, top + 0.42f, 0.20f, FitOrange, yaw: 12);
        }
        // on the worktop between: a board, a stack of bowls
        float mx = (sx + ox) / 2;
        if (ox - sx > 0.75f)
        {
            f.Box(0.30f, 0.018f, 0.20f, mx, top + 0.01f, 0.34f, FitTop.Darkened(0.25f), yaw: 8);
            for (int i = 0; i < 3; i++) f.Cyl(0.032f, 0.05f, mx - 0.07f + i * 0.07f, top + 0.045f, 0.33f + (i % 2) * 0.04f, new Color(0.75f, 0.16f, 0.09f, HullLook.Matte), 0.026f, 8);
            for (int i = 0; i < 4; i++) f.Cyl(0.05f, 0.03f, mx - 0.02f, top + 0.02f + i * 0.022f, 0.12f, FitMug, 0.075f, 12);
        }
    }

    /// <summary>The command desk: a sloped board of switches under a row of screens on one rail, and the chair rolled up to it.</summary>
    private static void CommandDesk(Fit f, float len)
    {
        const float deep = 0.58f, top = 0.76f;
        f.Box(len, 0.035f, deep, 0, top, deep / 2, FitDark);
        foreach (float s in Sides)
        {
            f.Box(0.04f, top - 0.02f, deep - 0.08f, s * (len / 2 - 0.04f), top / 2, deep / 2, FitGrey);
            f.Box(0.36f, 0.52f, deep - 0.14f, s * (len / 2 - 0.25f), 0.36f, deep / 2 - 0.03f, FitShell);          // a cabinet at each end, its two drawers
            foreach (float y in new[] { 0.24f, 0.48f }) { f.Box(0.33f, 0.22f, 0.015f, s * (len / 2 - 0.25f), y, deep - 0.095f, FitGrey); f.Box(0.12f, 0.016f, 0.02f, s * (len / 2 - 0.25f), y + 0.075f, deep - 0.082f, FitDark); }
        }
        f.Box(len - 0.10f, 0.50f, 0.02f, 0, 0.45f, 0.03f, FitGrey);                     // the modesty panel, cables behind it
        f.Box(len - 0.06f, 0.03f, 0.22f, 0, top + 0.055f, 0.20f, FitGrey, pitch: 24);   // the sloped board
        Color[] keys = [FitShell, FitOrange, FitScreen, FitShell, FitRed, FitShell, FitLeafPale];
        int across = (int)(len / 0.09f) - 1;
        for (int i = 0; i < across; i++)
            for (int j = 0; j < 2; j++)
                if ((i * 7 + j * 3) % 5 != 0) f.Box(0.045f, 0.014f, 0.035f, -len / 2 + 0.10f + i * 0.09f, top + 0.095f - j * 0.032f, 0.165f + j * 0.075f, keys[(i * 5 + j * 2) % keys.Length], pitch: 24);
        // the screens, turned a little toward the chair
        f.Cyl(0.018f, len - 0.2f, 0, top + 0.42f, 0.05f, FitSteel, seg: 8, roll: 90);
        foreach (float s in Sides) f.Cyl(0.018f, 0.44f, s * len * 0.3f, top + 0.21f, 0.05f, FitSteel, seg: 8);
        int n = Math.Max(2, (int)Mathf.Round(len / 0.72f));
        float sw = (len - 0.05f) / n;
        for (int i = 0; i < n; i++)
        {
            float x = -len / 2 + 0.025f + sw * (i + 0.5f), yaw = -x / len * 34;
            var m = f.On(x, top + 0.44f, 0.09f + Mathf.Abs(x) * 0.10f, yaw);
            m.Box(sw - 0.03f, 0.40f, 0.035f, 0, 0, 0, FitDark, pitch: -4);
            m.Box(sw - 0.07f, 0.35f, 0.006f, 0, 0.002f, 0.021f, FitScreen, pitch: -4);
        }
        f.Box(0.40f, 0.014f, 0.13f, -0.05f, top + 0.024f, 0.45f, FitGrey);              // keyboard, headset, a mug
        f.Box(0.37f, 0.006f, 0.10f, -0.05f, top + 0.033f, 0.45f, FitShell);
        Mug(f, len / 2 - 0.20f, top + 0.018f, 0.44f, FitMug);
        f.Box(0.15f, 0.006f, 0.21f, -len / 2 + 0.22f, top + 0.021f, 0.42f, FitPaper, yaw: 14);
    }

    /// <summary>A desk for one: a panel top on two frames, a screen on its arm.</summary>
    private static void WorkDesk(Fit f, float len)
    {
        const float top = 0.74f;
        f.Box(len, 0.035f, 0.60f, 0, top, 0.30f, FitTop);
        foreach (float s in Sides) { f.Box(0.04f, top, 0.04f, s * (len / 2 - 0.05f), top / 2, 0.06f, FitSteel); f.Box(0.04f, top, 0.04f, s * (len / 2 - 0.05f), top / 2, 0.54f, FitSteel); f.Box(0.04f, 0.04f, 0.5f, s * (len / 2 - 0.05f), 0.10f, 0.30f, FitSteel); }
        f.Box(0.34f, 0.42f, 0.46f, len / 2 - 0.26f, 0.50f, 0.30f, FitShell);
        foreach (float y in new[] { 0.40f, 0.60f }) f.Box(0.12f, 0.016f, 0.02f, len / 2 - 0.26f, y + 0.05f, 0.535f, FitDark);
        f.Cyl(0.015f, 0.34f, 0, top + 0.17f, 0.08f, FitSteel, seg: 8);
        f.Cyl(0.08f, 0.015f, 0, top + 0.025f, 0.08f, FitDark, seg: 12);
        f.Box(0.62f, 0.38f, 0.03f, 0, top + 0.36f, 0.11f, FitDark, pitch: -5);
        f.Box(0.58f, 0.34f, 0.006f, 0, top + 0.362f, 0.128f, FitScreen, pitch: -5);
        f.Box(0.38f, 0.014f, 0.12f, 0, top + 0.024f, 0.42f, FitGrey);
        f.Box(0.35f, 0.006f, 0.095f, 0, top + 0.033f, 0.42f, FitShell);
    }

    /// <summary>A pair of lockers: vented doors, a number plate, a bag thrown on top.</summary>
    private static void Lockers(Fit f, float len, float high, Color plate)
    {
        const float deep = 0.45f;
        f.Box(len, 0.08f, deep - 0.05f, 0, 0.04f, deep / 2 - 0.02f, FitDark);
        f.Box(len, high - 0.08f, deep - 0.03f, 0, 0.08f + (high - 0.08f) / 2, deep / 2 - 0.015f, FitGrey);
        int n = Math.Max(1, (int)Mathf.Round(len / 0.32f));
        float dw = len / n;
        for (int i = 0; i < n; i++)
        {
            float x = -len / 2 + dw * (i + 0.5f);
            f.Box(dw - 0.015f, high - 0.13f, 0.018f, x, 0.10f + (high - 0.13f) / 2, deep - 0.02f, FitShell);
            for (int k = 0; k < 3; k++) f.Box(dw * 0.5f, 0.012f, 0.012f, x, high - 0.16f - k * 0.035f, deep - 0.008f, FitDark);
            f.Box(dw * 0.4f, 0.06f, 0.008f, x, high - 0.34f, deep - 0.008f, plate);
            f.Box(0.016f, 0.13f, 0.02f, x + dw / 2 - 0.05f, high * 0.52f, deep - 0.004f, FitDark);
        }
        // a kit bag slung on top
        float bag = Mathf.Min(0.40f, len - 0.10f);
        f.Cyl(0.095f, bag, 0, high + 0.09f, deep / 2, FitBag, seg: 10, roll: 90);
        foreach (float s in Sides) { f.Cyl(0.095f, 0.05f, s * (bag / 2 + 0.024f), high + 0.09f, deep / 2, FitBag, 0.05f, 10, roll: -90 * s); f.Cyl(0.099f, 0.025f, s * bag * 0.28f, high + 0.09f, deep / 2, FitDark, seg: 10, roll: 90); }
    }

    /// <summary>A planter with something growing in it.</summary>
    private static void Planter(Fit f, float size, float high)
    {
        f.Cyl(size * 0.36f, 0.34f, 0, 0.17f, 0, FitShell, size * 0.46f, 14);
        f.Cyl(size * 0.43f, 0.02f, 0, 0.335f, 0, FitSoil, seg: 14);
        for (int i = 0; i < 14; i++)
        {
            float a = i * 137.5f, reach = 0.25f + 0.75f * (i % 5) / 5f, l = high * (0.55f + 0.45f * ((i * 3) % 7) / 7f), tilt = 12 + 34 * reach;
            var leaf = f.On(0, 0.33f, 0, a);
            leaf.Box(size * 0.17f, l, 0.012f, 0, l / 2 * Mathf.Cos(Mathf.DegToRad(tilt)), l / 2 * Mathf.Sin(Mathf.DegToRad(tilt)), i % 3 == 0 ? FitLeafPale : FitLeaf, pitch: tilt);
        }
    }

    /// <summary>What hangs low on a wall: pipes along its foot, a fire extinguisher, a first aid box.</summary>
    private static void WallRun(Fit f, float len, bool kit)
    {
        f.Cyl(0.030f, len, 0, 0.16f, 0.05f, FitSteel, seg: 8, roll: 90);
        f.Cyl(0.020f, len, 0, 0.25f, 0.04f, FitOrange, seg: 8, roll: 90);
        for (float x = -len / 2 + 0.2f; x < len / 2; x += 0.9f) f.Box(0.04f, 0.18f, 0.09f, x, 0.20f, 0.045f, FitDark);
        if (!kit) return;
        f.Cyl(0.065f, 0.36f, -len / 2 + 0.30f, 0.62f, 0.11f, FitRed, seg: 12);
        f.Cyl(0.030f, 0.08f, -len / 2 + 0.30f, 0.84f, 0.11f, FitDark, seg: 8);
        f.Box(0.26f, 0.24f, 0.11f, -len / 2 + 0.66f, 0.68f, 0.06f, FitPaper);
        f.Box(0.13f, 0.035f, 0.006f, -len / 2 + 0.66f, 0.68f, 0.118f, FitRed);
        f.Box(0.035f, 0.13f, 0.006f, -len / 2 + 0.66f, 0.68f, 0.118f, FitRed);
    }

    // ---- beds ----------------------------------------------------------------------------------------------------------------------------------

    /// <summary>A made bed lying along z, its head at +z, the mattress top at y: base, mattress, a blanket with a turned down edge, a pillow.</summary>
    private static void MadeBed(Fit f, float wide, float len, float y, int own)
    {
        Color[] blankets = [new(0.62f, 0.30f, 0.14f, HullLook.Matte), new(0.16f, 0.30f, 0.38f, HullLook.Matte), new(0.30f, 0.36f, 0.24f, HullLook.Matte), new(0.42f, 0.40f, 0.38f, HullLook.Matte)];
        var c = blankets[Math.Abs(own) % blankets.Length];
        f.Box(wide, 0.05f, len, 0, y - 0.155f, 0, FitGrey);
        f.Box(wide - 0.05f, 0.13f, len - 0.05f, 0, y - 0.065f, 0, FitPaper);
        f.Box(wide - 0.02f, 0.10f, len * 0.62f, 0, y - 0.035f, -len * 0.17f, c);
        f.Box(wide - 0.015f, 0.025f, 0.16f, 0, y + 0.017f, len * 0.13f, FitPaper.Darkened(0.06f));
        f.Box(wide * 0.66f, 0.09f, 0.30f, 0, y + 0.035f, len / 2 - 0.22f, FitPaper, pitch: -7);
    }

    private static void DoubleBunk(List<(Mesh, Transform3D, Color)> parts, Vector3 foot, float yawDeg)
    {
        var f = new Fit(parts, foot, yawDeg);
        int own = (int)Mathf.Round(foot.X * 3 + foot.Z * 7);
        MadeBed(f, 0.90f, 2.0f, BunkLowM, own);
        MadeBed(f, 0.90f, 2.0f, BunkHighM, own + 1);
        foreach (float x in Sides)
        {
            foreach (float z in Sides) f.Box(0.05f, BunkHighM + 0.32f, 0.05f, x * 0.45f, (BunkHighM + 0.32f) / 2, z * 0.99f, FitGrey);
            f.Box(0.03f, 0.05f, 1.25f, x * 0.45f, BunkHighM + 0.20f, 0.33f, FitSteel);   // the upper bunk's rail
        }
        f.Box(0.86f, 0.30f, 0.02f, 0, BunkHighM + 0.12f, 1.0f, FitShell);                // head boards
        f.Box(0.86f, 0.34f, 0.02f, 0, BunkLowM + 0.14f, 1.0f, FitShell);
        for (int i = 0; i < 4; i++) f.Box(0.30f, 0.03f, 0.03f, 0.26f, 0.35f + i * 0.30f, -1.02f, FitSteel);   // the ladder at the foot
        f.Box(0.03f, 1.3f, 0.03f, 0.12f, 0.80f, -1.02f, FitSteel);
        f.Box(0.70f, 0.20f, 0.70f, 0, 0.11f, -0.45f, FitDark);                          // a kit bag drawer under it
        f.Box(0.10f, 0.02f, 0.02f, 0.36f, 0.12f, -0.45f, FitSteel);
        f.Box(0.10f, 0.05f, 0.05f, 0.30f, BunkLowM + 0.36f, 0.95f, FitOrange);          // the reading lamp
    }
}
