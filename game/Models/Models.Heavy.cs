using Godot;

namespace MarsColony.View.Models;

/// <summary>The big plants a town runs on: the steelworks and the buffer gas plant. Built from the same bolted steel and white sheet as the small ones
/// (Models.Works.cs), at a size that shows from across the map.</summary>
public static partial class Models
{
    /// <summary>The steelworks: regolith up a covered conveyor to the shaft furnace's head, the furnace in its braced tower, the arc furnace under an open casting
    /// hall with a crane, glowing slabs on the bed, two stacks, the hydrogen loop's bottles behind, the slag conveyor out over its heap.</summary>
    private static void SteelworksLook(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        var s = ViewStyle.Shop;
        p.Box(w - 0.3f, 0.16f, d - 0.3f, 0, 0.08f, 0, IndBrick.Darkened(0.12f));
        const float g = 0.16f;

        // the shaft furnace in its tower
        float fx = -w / 2 + 3.4f, fz = -d / 2 + 2.3f;
        for (int i = 0; i < 3; i++) p.Box(3.1f - i * 0.2f, 0.2f, 3.1f - i * 0.2f, fx, g + 0.1f + i * 0.2f, fz, IndRefractory.Darkened(0.06f * i));
        float foot = g + 0.6f;
        p.Cyl(1.25f, 1.1f, fx, foot + 0.55f, fz, k.Steel.Darkened(0.3f), topR: 1.12f, seg: 28);
        p.Cyl(1.12f, 2.6f, fx, foot + 2.4f, fz, ViewStyle.HullWhite, topR: 0.98f, seg: 28);
        p.Cyl(0.98f, 0.9f, fx, foot + 4.15f, fz, k.Steel.Darkened(0.2f), topR: 0.45f, seg: 28);
        p.Cyl(0.45f, 0.8f, fx, foot + 5.0f, fz, f, seg: 20);
        foreach (float y in new[] { 1.12f, 2.0f, 2.9f, 3.68f }) p.Cyl(1.16f - y * 0.03f, 0.12f, fx, foot + y, fz, f, seg: 28);
        p.Cyl(1.11f, 0.2f, fx, foot + 2.45f, fz, p.Accent, seg: 28);
        const float half = 1.55f, tower = 6.3f;
        foreach (float a in Sides)
            foreach (float b in Sides) p.Box(0.16f, tower, 0.16f, fx + a * half, g + tower / 2, fz + b * half, s.MarsSteel);
        foreach (float y in new[] { 2.3f, 4.3f, tower })
        {
            foreach (float b in Sides)
            {
                p.Box(2 * half + 0.16f, 0.13f, 0.13f, fx, g + y, fz + b * half, s.MarsSteel);
                p.Box(0.13f, 0.13f, 2 * half + 0.16f, fx + b * half, g + y, fz, s.MarsSteel);
            }
        }
        foreach (float y in new[] { 0.1f, 2.4f })   // the bracing, on the two sides that show
        {
            p.Beam(new Vector3(fx - half, g + y, fz + half), new Vector3(fx + half, g + y + 1.9f, fz + half), 0.07f, f);
            p.Beam(new Vector3(fx - half, g + y, fz - half), new Vector3(fx - half, g + y + 1.9f, fz + half), 0.07f, f);
        }
        foreach (float b in Sides) p.Box(2 * half + 0.7f, 0.06f, 0.42f, fx, g + 4.36f, fz + b * (half + 0.12f), k.Steel.Darkened(0.2f));   // the charging landing
        foreach (float y in new[] { 0.5f, 0.95f }) p.Box(2 * half + 0.7f, 0.045f, 0.045f, fx, g + 4.36f + y, fz + half + 0.3f, p.Accent);
        for (int i = 0; i <= 5; i++) p.Box(0.045f, 0.95f, 0.045f, fx - half - 0.3f + i * (2 * half + 0.6f) / 5, g + 4.84f, fz + half + 0.3f, p.Accent);

        // the feed: a bunker at the west edge front, a covered conveyor up to the furnace's head
        float bx = -w / 2 + 1.35f, bz = d / 2 - 1.5f;
        p.Bin(1.9f, 1.0f, 1.9f, bx, g + 0.35f, bz, k.Steel.Darkened(0.15f), WorksSoil);
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.12f, 0.4f, 0.12f, bx + a * 0.8f, g + 0.2f, bz + b * 0.8f, f);
        p.Heap(0.85f, 0.6f, bx, g + 1.15f, bz, WorksSoil);
        Vector3 from = new(bx + 0.4f, g + 0.55f, bz - 0.7f), to = new(fx - 0.1f, foot + 5.45f, fz + 0.15f);
        p.Beam(from, to, 0.42f, k.Cabinet.Darkened(0.1f));
        p.Beam(from + new Vector3(0, -0.3f, 0), to + new Vector3(0, -0.3f, 0), 0.10f, f);
        var mid = from.Lerp(to, 0.45f);
        foreach (float a in Sides) p.Beam(new Vector3(mid.X + a * 0.5f, g, mid.Z), mid + new Vector3(a * 0.12f, -0.2f, 0), 0.09f, f);
        p.Box(0.95f, 0.7f, 0.95f, fx, foot + 5.6f, fz + 0.1f, k.Cabinet);

        // the casting hall: five frames, a saw-tooth of sheet over the back half so the hot floor shows
        float hx0 = -w / 2 + 5.7f, hx1 = w / 2 - 0.5f, hz0 = -d / 2 + 0.6f, hz1 = d / 2 - 1.6f, top = 4.3f, span = hx1 - hx0;
        for (int i = 0; i < 4; i++)
        {
            float x = hx0 + span * i / 3f;
            foreach (float z in new[] { hz0, hz1 }) p.Box(0.2f, top, 0.2f, x, g + top / 2, z, s.MarsSteel);
            p.Box(0.16f, 0.24f, hz1 - hz0, x, g + top, (hz0 + hz1) / 2, s.MarsSteel);
        }
        foreach (float z in new[] { hz0, hz1 }) p.Box(span + 0.2f, 0.26f, 0.2f, (hx0 + hx1) / 2, g + top - 0.3f, z, s.MarsSteel);
        p.Box(span, top - 1.0f, 0.08f, (hx0 + hx1) / 2, g + (top - 1.0f) / 2, hz0, IndBrick.Darkened(0.05f));
        for (int i = 0; i < 3; i++)
        {
            float x = hx0 + span * (i + 0.5f) / 3f;
            p.Box(span / 3f * 1.06f, 0.08f, (hz1 - hz0) * 0.55f, x, g + top + 0.5f, hz0 + (hz1 - hz0) * 0.27f, s.MarsSteel.Lightened(0.12f), new Vector3(0, 0, 20));
            p.Box(0.05f, 0.62f, (hz1 - hz0) * 0.53f, x + span / 6f * 0.94f, g + top + 0.45f, hz0 + (hz1 - hz0) * 0.27f, k.Dark);
        }
        float cx = hx0 + span * 0.62f;   // the crane and its ladle
        p.Box(0.3f, 0.3f, hz1 - hz0 - 0.2f, cx, g + top - 0.62f, (hz0 + hz1) / 2, s.Crane);
        p.Box(0.6f, 0.4f, 0.6f, cx, g + top - 0.95f, 0.5f, s.Crane.Darkened(0.2f));
        foreach (float a in Sides) p.Box(0.04f, 0.9f, 0.04f, cx + a * 0.28f, g + top - 1.55f, 0.5f, k.Dark);
        p.Cyl(0.42f, 0.7f, cx, g + top - 2.3f, 0.5f, k.Steel.Darkened(0.35f), topR: 0.5f, seg: 20);
        p.Cyl(0.51f, 0.08f, cx, g + top - 1.98f, 0.5f, f, seg: 20);
        p.LampBox(0.5f, 0.03f, 0.5f, cx, g + top - 1.93f, 0.5f, IndHot);

        // the arc furnace: a squat bowl, three electrodes, its glow
        float ax = hx0 + 1.15f, az = -0.9f;
        p.Cyl(1.0f, 0.9f, ax, g + 0.65f, az, k.Steel.Darkened(0.25f), topR: 1.1f, seg: 28);
        p.Cyl(1.12f, 0.12f, ax, g + 1.12f, az, f, seg: 28);
        p.Cyl(1.05f, 0.3f, ax, g + 1.32f, az, k.Pale, topR: 0.6f, seg: 28);
        for (int i = 0; i < 3; i++)
        {
            float a = Mathf.Tau * i / 3;
            p.Cyl(0.09f, 1.7f, ax + Mathf.Cos(a) * 0.3f, g + 2.2f, az + Mathf.Sin(a) * 0.3f, k.Dark, seg: 12);
            p.LampBox(0.16f, 0.05f, 0.16f, ax + Mathf.Cos(a) * 0.3f, g + 1.5f, az + Mathf.Sin(a) * 0.3f, IndHot);
        }
        p.Box(0.16f, 0.16f, 1.4f, ax, g + 3.0f, az - 0.4f, WorksCopper);
        p.LampBox(0.5f, 0.3f, 0.05f, ax, g + 0.7f, az + 1.06f, IndHot);
        p.Pipe(0.2f, k.Steel, new Vector3(fx + 1.1f, foot + 0.4f, fz), new Vector3(ax - 0.2f, foot + 0.4f, fz), new Vector3(ax - 0.2f, g + 1.35f, az - 0.7f));

        // the casting bed: slabs moving out of the caster, the hottest first; the stacked cold ones at the end
        float cz = hz1 - 1.1f;
        p.Box(span - 0.8f, 0.3f, 1.0f, (hx0 + hx1) / 2, g + 0.15f, cz, f);
        for (int i = 0; i < 12; i++) p.Cyl(0.07f, 0.96f, hx0 + 0.6f + i * (span - 1.2f) / 11f, g + 0.34f, cz, k.Steel, new Vector3(90, 0, 0), seg: 8);
        for (int i = 0; i < 3; i++)
            p.LampBox(1.0f, 0.12f, 0.6f, hx0 + 1.0f + i * 1.35f, g + 0.47f, cz, IndHot.Darkened(0.05f + 0.28f * i));
        for (int y = 0; y < 3; y++)
            for (int i = 0; i < 2; i++) p.Box(1.1f, 0.12f, 0.6f, hx1 - 0.75f, g + 0.36f + y * 0.15f, hz0 + 0.8f + i * 0.75f, s.MarsSteel.Lightened(0.03f * (y + i)));

        // two stacks behind
        foreach (float x in new[] { fx + 1.95f, fx + 2.75f })
        {
            p.Cyl(0.24f, 8.0f, x, g + 4.0f, -d / 2 + 0.45f, k.Dark, topR: 0.18f, seg: 14);
            foreach (float y in new[] { 7.0f, 7.5f }) p.Cyl(0.25f, 0.16f, x, g + y, -d / 2 + 0.45f, p.Accent, seg: 14);
            p.Vent(x, g + 8.1f, -d / 2 + 0.45f, 0.2f);
        }
        // the hydrogen loop's bottles along the west side, the oxygen tank by them
        for (int i = 0; i < 3; i++) p.Tank(0.36f, 2.1f, -w / 2 + 0.75f, g, -d / 2 + 0.8f + i * 0.95f, ViewStyle.HullWhite, i == 2 ? p.Accent : ViewStyle.Shop.Bottles[0]);

        // the slag: a short conveyor over its heap in the front corner
        p.Heap(1.15f, 0.95f, w / 2 - 1.5f, 0.05f, d / 2 - 0.95f + 0.0f, WorksSlag);
        p.Beam(new Vector3(hx0 + 1.4f, g + 0.35f, d / 2 - 0.6f), new Vector3(w / 2 - 1.7f, g + 1.75f, d / 2 - 0.9f), 0.26f, k.Cabinet.Darkened(0.25f));
        p.Beam(new Vector3(w / 2 - 2.6f, g, d / 2 - 0.75f), new Vector3(w / 2 - 2.6f, g + 1.35f, d / 2 - 0.8f), 0.09f, f);

        // floodlights, and the red one on the tower
        foreach (float x in new[] { hx0, hx1 }) p.LampBox(0.34f, 0.12f, 0.16f, x, g + top - 0.1f, hz1 + 0.16f, ViewStyle.Command.Flood, new Vector3(25, 0, 0));
        p.Lamp(0.09f, fx + half, g + tower + 0.15f, fz + half, ViewStyle.Command.Beacon);
    }

    /// <summary>The buffer gas plant: a compressor hall with intake towers along its back, the cold tower beside it in its frame, four white spheres on legs in
    /// front, a wing of radiator fins, the pipe bridge that joins them.</summary>
    private static void GasPlantLook(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var f = ViewStyle.HullFrame;
        var s = ViewStyle.Shop;
        p.Box(w - 0.3f, 0.16f, d - 0.3f, 0, 0.08f, 0, IndBrick.Darkened(0.12f));
        const float g = 0.16f;

        // the compressor hall: long, low, a round-shouldered roof, louvres and four big intakes on it
        float hw = w - 5.2f, hd = 3.6f, hx = -w / 2 + 0.5f + hw / 2, hz = -d / 2 + 0.5f + hd / 2, hh = 2.7f;
        p.Case(hw, hh, hd, hx, g, hz, ViewStyle.HullWhite, 0.14f);
        p.Box(hw - 0.2f, 0.22f, hd + 0.02f, hx, g + hh - 0.5f, hz, p.Accent);
        p.Box(hw - 0.4f, 0.35f, hd - 0.9f, hx, g + hh + 0.17f, hz, k.Steel.Darkened(0.15f));
        for (int i = 0; i < 4; i++)
        {
            float x = hx - hw / 2 + hw * (i + 0.5f) / 4;
            p.Box(1.25f, 1.5f, 1.25f, x, g + hh + 1.05f, hz - 0.5f, k.Pale);   // the intake tower: filter cells under a hood
            for (int y = 0; y < 5; y++) p.Box(1.28f, 0.05f, 1.28f, x, g + hh + 0.6f + y * 0.2f, hz - 0.5f, k.Dark);
            p.Box(1.45f, 0.14f, 1.45f, x, g + hh + 1.87f, hz - 0.5f, f);
            p.Box(1.0f, 1.7f, 0.06f, x, g + 0.95f, hz + hd / 2 + 0.01f, k.Dark);   // a bay: the machine behind it shows
            p.Cyl(0.5f, 0.14f, x, g + 1.05f, hz + hd / 2 + 0.05f, k.Steel, new Vector3(90, 0, 0), seg: 22);
            p.Cyl(0.18f, 0.2f, x, g + 1.05f, hz + hd / 2 + 0.08f, p.Accent, new Vector3(90, 0, 0), seg: 14);
            p.LampBox(0.5f, 0.08f, 0.1f, x, g + 2.0f, hz + hd / 2 + 0.08f, ViewStyle.Command.Flood);
        }

        // the cold tower: two frosted columns in a braced frame with landings
        float tx = w / 2 - 2.6f, tz = -d / 2 + 2.2f;
        const float th = 7.6f, half = 1.45f;
        foreach (float a in Sides) p.Tank(0.62f, 6.8f - (a > 0 ? 0.9f : 0), tx + a * 0.68f, g + 0.2f, tz, new Color(0.86f, 0.92f, 0.96f), p.Accent);
        foreach (float a in Sides)
            foreach (float b in Sides) p.Box(0.15f, th, 0.15f, tx + a * half, g + th / 2, tz + b * half, s.MarsSteel);
        foreach (float y in new[] { 2.5f, 5.0f, th })
        {
            foreach (float b in Sides)
            {
                p.Box(2 * half, 0.12f, 0.12f, tx, g + y, tz + b * half, s.MarsSteel);
                p.Box(0.12f, 0.12f, 2 * half, tx + b * half, g + y, tz, s.MarsSteel);
            }
            if (y >= th) continue;
            p.Box(2 * half, 0.05f, 0.5f, tx, g + y + 0.05f, tz + half + 0.2f, k.Steel.Darkened(0.2f));
            foreach (float r in new[] { 0.5f, 0.95f }) p.Box(2 * half, 0.045f, 0.045f, tx, g + y + r, tz + half + 0.43f, p.Accent);
        }
        foreach (float y in new[] { 0.1f, 2.6f, 5.1f }) p.Beam(new Vector3(tx - half, g + y, tz + half), new Vector3(tx + half, g + y + 2.3f, tz + half), 0.07f, f);
        p.Vent(tx, g + 7.4f, tz, 0.3f);
        p.Lamp(0.09f, tx + half, g + th + 0.15f, tz + half, ViewStyle.Command.Beacon);

        // the spheres on their legs
        const float r0 = 1.45f;
        float sz = d / 2 - 2.0f;
        for (int i = 0; i < 4; i++)
        {
            float x = -w / 2 + 2.0f + i * 3.05f, y = g + r0 + 0.65f;
            p.Ball(r0, x, y, sz, ViewStyle.HullWhite);
            p.Cyl(r0 * 1.012f, 0.16f, x, y, sz, p.Accent, seg: 32);
            for (int leg = 0; leg < 6; leg++)
            {
                float a = Mathf.Tau * (leg + 0.5f) / 6;
                Vector3 up = new(x + Mathf.Cos(a) * r0 * 0.97f, y - 0.05f, sz + Mathf.Sin(a) * r0 * 0.97f);
                p.Beam(new Vector3(up.X, g, up.Z), up, 0.11f, f);
            }
            p.Cyl(0.28f, 0.14f, x, y + r0 + 0.02f, sz, f, seg: 14);
            p.Pipe(0.08f, k.Steel, new Vector3(x, y + r0 + 0.05f, sz), new Vector3(x, y + r0 + 0.35f, sz), new Vector3(x, y + r0 + 0.35f, 0.15f), new Vector3(x, g + 3.0f, 0.15f));
        }
        // the pipe bridge between the hall and the spheres
        float bz = 0.15f, b0 = -w / 2 + 0.9f, b1 = tx + 0.4f;
        for (int i = 0; i < 5; i++)
        {
            float x = Mathf.Lerp(b0, b1, i / 4f);
            foreach (float a in Sides) p.Box(0.11f, 3.0f, 0.11f, x, g + 1.5f, bz + a * 0.42f, f);
            p.Box(0.11f, 0.11f, 0.95f, x, g + 2.85f, bz, f);
        }
        foreach (var (z, c) in new[] { (-0.28f, WorksCopper), (0f, ViewStyle.HullWhite), (0.28f, k.Steel) }) p.Cyl(0.11f, b1 - b0, (b0 + b1) / 2, g + 3.02f, bz + z, c, new Vector3(0, 0, 90), seg: 12);
        p.Pipe(0.13f, ViewStyle.HullWhite, new Vector3(tx - 0.68f, g + 3.02f, bz), new Vector3(tx - 0.68f, g + 3.02f, tz + half - 0.3f), new Vector3(tx - 0.68f, g + 3.02f, tz + 0.55f));

        // the radiator wing on the east side
        for (int i = 0; i < 5; i++) p.Box(0.05f, 1.7f, 3.0f, w / 2 - 1.45f + i * 0.27f, g + 1.15f, sz - 0.1f, k.Pale);
        foreach (float b in Sides) p.Box(1.3f, 0.1f, 0.1f, w / 2 - 0.9f, g + 0.25f, sz - 0.1f + b * 1.3f, f);
    }
}
