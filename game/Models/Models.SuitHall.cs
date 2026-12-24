namespace MarsColony.View.Models;

/// <summary>
/// The suit hall (Ivo 12-24: "Something for the progression list - bigger suitports"): a room of Mars steel on a plinth of sintered brick, its whole
/// outer wall one row of suitports. The rings, the hanging suits and the grating before them are the view's (LockLayer), as at every airlock.
/// </summary>
public static partial class Models
{
    /// <summary>How far apart the ports of a bank are, on a wall so wide: LockLayer hangs the suits by it, the models leave room for them by it.</summary>
    public static float PortStep(int ports, float wallM) => ports > 1 ? Mathf.Min(0.7f, 2 * Mathf.Max(0.3f, wallM / 2 - 0.4f) / (ports - 1)) : 0;

    private static void SuitHall(KitParts p, float w, float d, float h)
    {
        int ports = int.Parse(p.Variant ?? "12", System.Globalization.CultureInfo.InvariantCulture);
        float step = PortStep(ports, d);
        p.SuitHallRoom(w, d, ports, step);
        p.SuitHallHull(w, d, h, ports, step);
        p.Layer = KitParts.Layers.Body;
    }

    private sealed partial class KitParts
    {
        const float PortWallTop = 2.06f, PortAxisY = 1.40f;   // LockLayer.PortY
        static readonly Color Undersuit = new(0.30f, 0.42f, 0.56f, HullLook.Matte), Bench = new(0.58f, 0.40f, 0.26f, HullLook.Matte), Locker = new(0.80f, 0.79f, 0.75f);

        /// <summary>What stays when the roof is off: the port wall, the low walls, and what stands between them.</summary>
        public void SuitHallRoom(float w, float d, int ports, float step)
        {
            var k = ViewStyle.Kit; var lk = ViewStyle.Lock; Color f = ViewStyle.HullFrame;
            const float t = KitWallT;
            Layer = Layers.Inside;
            Box(w - 2 * t + 0.03f, KitFloorM, d - 2 * t + 0.03f, 0, KitFloorM / 2, 0, FloorOf(Accent));
            Layer = Layers.Body;
            OwnDoor = true;
            Face(w, -d / 2 + t / 2, alongX: true, doorAllowed: false);
            Face(w, d / 2 - t / 2, alongX: true, doorAllowed: false);
            Face(d - 2 * t, w / 2 - t / 2, alongX: false);   // the way to the room it docks on
            // the port wall: one plate as high as a suit, a channel between every two ports, a dark band at their feet
            float px = -w / 2 + t / 2;
            Box(t, PortWallTop - 0.10f, d - 0.10f, px, 0.10f + (PortWallTop - 0.10f) / 2, 0, ViewStyle.CrewWall(Accent));
            Box(t + 0.06f, 0.16f, d - 0.04f, px, 0.08f, 0, f);
            Box(t + 0.05f, 0.09f, d - 0.04f, px, PortWallTop + 0.03f, 0, f);
            foreach (float s in Sides) Box(t + 0.08f, PortWallTop, 0.14f, px, PortWallTop / 2, s * (d / 2 - 0.07f), f);
            for (int i = 0; i <= ports; i++)
            {
                float z = (i - ports / 2f) * step;
                Box(0.06f, PortWallTop - 0.25f, 0.045f, -w / 2 - 0.03f, 0.16f + (PortWallTop - 0.25f) / 2, z, k.Steel);
                if (i < ports) Box(0.02f, 0.10f, step - 0.12f, -w / 2 - 0.012f, 0.72f, z + step / 2, i % 2 == 0 ? lk.Band : Accent);
            }

            Layer = Layers.Inside;
            float inner = -w / 2 + t, y = KitFloorM;
            for (int i = 0; i < ports; i++)
            {
                float z = (i - (ports - 1) / 2f) * step;
                // the hatch a suit is climbed into through its back: a dark rim, a white lid with its wheel, a bar to swing in by, a step up to it
                var side = new Vector3(0, 0, -90);
                Cyl(0.30f, 0.05f, inner + 0.02f, PortAxisY, z, f, side, seg: 18);
                Cyl(0.24f, 0.05f, inner + 0.045f, PortAxisY, z, ViewStyle.HullWhite, side, seg: 18);
                Cyl(0.085f, 0.04f, inner + 0.08f, PortAxisY, z, lk.Band, side, seg: 12);
                Box(0.03f, 0.04f, 0.24f, inner + 0.10f, PortAxisY, z, k.Steel);
                Box(0.05f, 0.05f, step - 0.20f, inner + 0.10f, 1.86f, z, lk.Hazard);
                Box(0.34f, 0.04f, step - 0.14f, inner + 0.20f, y + 0.26f, z, k.Steel);
                foreach (float s in Sides) Box(0.30f, 0.26f, 0.03f, inner + 0.19f, y + 0.13f, z + s * (step / 2 - 0.10f), f);
            }
            // lockers along both end walls, an undersuit on every other hook, helmets on top
            float lx0 = -w / 2 + 1.15f, run = w - 1.15f - 0.45f; int n = (int)(run / 0.48f);
            foreach (float s in Sides)
                for (int i = 0; i < n; i++)
                {
                    float x = lx0 + (i + 0.5f) * run / n, z = s * (d / 2 - t - 0.24f), wide = run / n - 0.03f, front = z - s * 0.21f;
                    if (i % 3 == 1)   // an open one: a rail, what hangs on it, boots under it
                    {
                        Box(wide, 0.05f, 0.40f, x, 1.62f, z, Locker); Box(wide, 0.06f, 0.40f, x, y + 0.03f, z, f);
                        foreach (float e in Sides) Box(0.03f, 1.56f, 0.40f, x + e * wide / 2, y + 0.78f, z, Locker);
                        Box(wide * 0.62f, 0.72f, 0.14f, x, 1.12f, z, i % 2 == 0 ? Undersuit : ViewStyle.HullBand.Darkened(0.1f));
                        foreach (float e in Sides) { Box(0.12f, 0.56f, 0.12f, x + e * 0.08f, 0.52f, z, Undersuit); Box(0.10f, 0.13f, 0.24f, x + e * 0.09f, y + 0.12f, z - s * 0.04f, f); }
                    }
                    else
                    {
                        Box(wide, 1.60f, 0.42f, x, y + 0.80f, z, Locker);
                        Box(0.03f, 0.22f, 0.03f, x + wide * 0.32f, 0.98f, front - s * 0.02f, f);
                        Box(wide * 0.5f, 0.03f, 0.02f, x, 1.44f, front - s * 0.005f, f);
                        Box(wide * 0.36f, 0.09f, 0.015f, x - wide * 0.1f, 1.28f, front - s * 0.005f, i % 2 == 0 ? lk.Band : Accent);
                    }
                    if ((i + (s > 0 ? 1 : 0)) % 2 == 0) { Ball(0.16f, x, 1.80f, z, lk.Suit); Ball(0.13f, x, 1.80f, z - s * 0.06f, HullLook.Glazed(lk.Visor)); }
                }
            // two benches along the way in, room to walk between them and to wait in front of the ports
            foreach (float s in Sides)
            {
                float z = s * (0.75f + 1.05f);
                Box(0.42f, 0.06f, 2.1f, 0.55f, y + 0.44f, z, Bench);
                foreach (float e in Sides) Box(0.34f, 0.42f, 0.07f, 0.55f, y + 0.21f, z + e * 0.85f, f);
                Box(0.05f, 0.04f, 1.6f, 0.55f, y + 0.14f, z, k.Steel);
                Ball(0.15f, 0.55f, y + 0.61f, z + s * 0.7f, lk.Suit);
                Box(0.30f, 0.10f, 0.24f, 0.55f, y + 0.52f, z - s * 0.45f, Undersuit);
            }
            // by the door: a suit on its stand for the one who mends it, the bottles that fill them all, a board of who is out
            Suit(new Vector3(w / 2 - 0.75f, y + 0.05f, -1.65f), -90f, helmetOn: true);
            Box(0.5f, 0.05f, 0.5f, w / 2 - 0.75f, y + 0.02f, -1.65f, k.Steel); Box(0.06f, 1.5f, 0.06f, w / 2 - 0.42f, y + 0.75f, -1.65f, k.Steel);
            Box(0.10f, 0.06f, 1.5f, w / 2 - 0.45f, 0.95f, 1.75f, k.Steel);
            for (int i = 0; i < 5; i++)
            {
                float z = 1.15f + i * 0.30f;
                Cyl(0.115f, 1.25f, w / 2 - 0.33f, y + 0.63f, z, i < 3 ? ViewStyle.HullWhite : lk.Band, seg: 14);
                Cyl(0.05f, 0.14f, w / 2 - 0.33f, y + 1.32f, z, k.Steel, seg: 8);
            }
            Box(0.05f, 0.60f, 0.90f, w / 2 - t - 0.04f, 1.55f, -2.75f, f);
            for (int i = 0; i < ports; i++) Box(0.02f, 0.10f, 0.10f, w / 2 - t - 0.075f, 1.68f - i / 6 * 0.22f, -2.75f + (i % 6 - 2.5f) * 0.14f, i % 5 == 0 ? ViewStyle.HullBand : Accent.Lightened(0.2f));
            Floor = (new Vector3(-0.9f, y, 0f), 0.6f);
        }

        /// <summary>The shut hull: sheets of Mars steel bolted between ribs that go right over it, courses of brick up to the knee, a brow with a number over every port.</summary>
        public void SuitHallHull(float w, float d, float h, int ports, float step)
        {
            var k = ViewStyle.Kit; Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite;
            const float cut = 0.24f, brow = 0.42f;
            var walls = CabinHull(w, d, h, cut, brow);   // south, east, north, west
            float knee = h - brow, lie = brow * 0.95f;
            // the ribs, one between every four ports and one near each end: up the wall, over the brow, across the roof
            float hw = w / 2 + 0.02f, hd = d / 2 + 0.02f;
            for (int i = 0; i <= ports; i += 4)
            {
                float z = (i - ports / 2f) * step;
                foreach (float s in Sides)
                {
                    if (s > 0) Box(0.10f, knee - 0.9f, 0.16f, s * hw, 0.9f + (knee - 0.9f) / 2, z, f);
                    Beam(new Vector3(s * (hw + 0.01f), knee - 0.02f, z), new Vector3(s * (hw - lie), h + 0.01f, z), 0.13f, f);
                    Box(0.22f, 0.10f, 0.26f, s * (hw - lie - 0.05f), h + 0.03f, z, ViewStyle.HullBand);
                }
                Box(2 * (hw - lie), 0.09f, 0.14f, 0, h + 0.02f, z, f);
            }
            // brick, laid in courses against the three walls that have no ports, a gap left for the door
            Color brick = HullLook.Dull(ViewStyle.Hab.Print), light = HullLook.Dull(ViewStyle.Hab.Print.Lightened(0.09f));
            for (int c = 0; c < 6; c++)
            {
                float y = 0.075f + c * 0.15f, thick = 0.20f - c * 0.012f; var colour = c % 2 == 0 ? brick : light;
                foreach (int side in new[] { 0, 2 })
                {
                    float len = w - 0.10f; int n = 9; float unit = len / n, shift = c % 2 == 0 ? 0 : unit / 2;
                    for (int i = 0; i < n + (c % 2 == 0 ? 0 : 1); i++)
                    {
                        float a = Mathf.Max(-len / 2, -len / 2 + i * unit - shift), b = Mathf.Min(len / 2, -len / 2 + (i + 1) * unit - shift);
                        walls[side].Box(b - a - 0.02f, 0.135f, thick, (a + b) / 2, y, thick / 2 + 0.03f, (i * 7 + c * 3) % 5 == 0 ? colour.Darkened(0.08f) : colour);
                    }
                }
                foreach (float s in Sides) walls[1].Box(d / 2 - 1.1f, 0.135f, thick * 0.6f, s * (d / 4 + 0.5f), y, thick * 0.3f + 0.03f, colour);
            }
            // windows onto the yard from both ends, over the lockers
            foreach (int side in new[] { 0, 2 }) foreach (float x in new[] { -1.35f, 0f, 1.35f }) walls[side].Glass(0.80f, 0.42f, x, 2.12f);
            // the port wall: a gutter of light along its top, and each port's number on the brow, where it is read from above
            var front = walls[3];
            front.Box(d - 0.30f, 0.12f, 0.34f, 0, knee - 0.02f, 0.14f, white);
            front.Box(d - 0.34f, 0.05f, 0.05f, 0, knee - 0.02f, 0.325f, ViewStyle.Lock.Band);
            front.Glow(d - 0.9f, 0.035f, 0, knee - 0.10f, 0.20f);
            var slope = new Vector3(0, brow, -lie).Normalized(); var outward = new Vector3(0, lie, brow).Normalized();
            float leanDeg = -Mathf.RadToDeg(Mathf.Atan2(lie, brow));
            for (int i = 0; i < ports; i++)
            {
                float x = (i - (ports - 1) / 2f) * step;
                Vector3 mid = new Vector3(x, knee, -0.0f) + slope * 0.28f;
                Plate(front, mid + outward * 0.012f, step - 0.16f, 0.36f, leanDeg, ViewStyle.Lock.Band.Darkened(0.35f));
                Digits(front, mid + outward * 0.032f, slope, i + 1, 0.24f, leanDeg, white);
            }
            // on the roof: light for the benches, the pumps and what they breathe out through, a flood over the grating
            foreach (float z in new[] { -2 * step, 2 * step }) Skylight(0.35f, h + 0.01f, z, 1.5f, 1.1f);
            foreach (float s in Sides) AirUnit(-1.0f, h + 0.01f, s * 4 * step, 0.95f);
            AirUnit(1.35f, h + 0.01f, 0, 0.72f);
            Pipe(0.06f, k.Steel, new Vector3(-1.75f, h + 0.02f, -5.2f * step), new Vector3(-1.75f, h + 0.16f, -5.2f * step), new Vector3(-1.75f, h + 0.16f, 5.2f * step), new Vector3(-1.75f, h + 0.02f, 5.2f * step));
            for (int i = 0; i < 5; i++) Box(0.10f, 0.14f, 0.09f, -1.75f, h + 0.08f, (i - 2) * 2.2f * step, f);
            Cyl(0.11f, 0.62f, 1.9f, h + 0.31f, 3.6f * step, k.Steel, seg: 12); Cyl(0.16f, 0.07f, 1.9f, h + 0.64f, 3.6f * step, f, seg: 12);
            Vent(1.9f, h + 0.68f, 3.6f * step, 0.1f);
            foreach (float s in Sides)
            {
                Box(0.07f, 0.55f, 0.07f, -hw + lie + 0.12f, h + 0.27f, s * 2 * step, f);
                Box(0.16f, 0.15f, 0.34f, -hw + lie + 0.05f, h + 0.56f, s * 2 * step, f);
                LampBox(0.03f, 0.10f, 0.28f, -hw + lie - 0.04f, h + 0.55f, s * 2 * step, ViewStyle.Hab.Porch, new Vector3(0, 0, 25));
            }
        }

        static void Plate(Wall on, Vector3 at, float wide, float high, float leanDeg, Color c) => on.Box(wide, high, 0.02f, at.X, at.Y, at.Z, c, leanDeg: -leanDeg);

        // which of the seven strokes each figure has: top, upper left, upper right, middle, lower left, lower right, foot
        static readonly string[] Strokes = { "1110111", "0010010", "1011101", "1011011", "0111010", "1101011", "1101111", "1010010", "1111111", "1111011" };

        /// <summary>A number painted on a slope of a wall, seven strokes a figure.</summary>
        static void Digits(Wall on, Vector3 mid, Vector3 up, int number, float high, float leanDeg, Color c)
        {
            string text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float wide = high * 0.52f, thick = high * 0.15f, gap = high * 0.20f;
            for (int k = 0; k < text.Length; k++)
            {
                float x0 = mid.X + (k - (text.Length - 1) / 2f) * (wide + gap);
                string on_ = Strokes[text[k] - '0'];
                void Bar(int stroke, float dx, float dy, bool upright)
                {
                    if (on_[stroke] == '0') return;
                    var at = mid + up * dy;
                    on.Box(upright ? thick : wide, upright ? high / 2 + thick / 2 : thick, 0.012f, x0 + dx, at.Y, at.Z, c, leanDeg: -leanDeg);
                }
                float e = (wide - thick) / 2, r = (high - thick) / 2;
                Bar(0, 0, r, false); Bar(1, -e, r / 2, true); Bar(2, e, r / 2, true); Bar(3, 0, 0, false); Bar(4, -e, -r / 2, true); Bar(5, e, -r / 2, true); Bar(6, 0, -r, false);
            }
        }
    }
}
