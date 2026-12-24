using Godot;

namespace MarsColony.View.Models;

/// <summary>The depot's supply drop: a small capsule on four legs, burnt from the way down, the parachute it hangs on, and that parachute's cloth on the
/// ground beside it. Two drops land 2.5 m apart (Sim/Depot.cs), so nothing of the capsule reaches further than 1.25 m from its middle.</summary>
public static partial class Models
{
    /// <summary>open: it is down, the cargo door is a ramp and the hold is empty.</summary>
    public static Model DropCapsule(bool open) => KitModel("drop_capsule", 0, 0, 0, ViewStyle.HullBand, open ? "open" : null);
    public static Model DropCanopy() => KitModel("drop_canopy", 0, 0, 0, ViewStyle.HullBand);
    public static Model DropCloth() => KitModel("drop_cloth", 0, 0, 0, ViewStyle.HullBand);

    private const float DropFoot = 1.02f, DropNeck = 0.46f, DropFrom = 0.52f, DropTop = 1.92f;   // the cone: its radius below and above, and between which heights
    private static readonly Color DropBurnt = new(0.20f, 0.15f, 0.12f, HullLook.Matte), DropSinged = new(0.52f, 0.40f, 0.30f, HullLook.Matte), DropCord = new(0.80f, 0.77f, 0.68f, HullLook.Matte);

    private static void DropCapsuleLook(KitParts p, float w, float d, float h)
    {
        Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, band = ViewStyle.HullBand, steel = ViewStyle.Kit.Steel;
        const int sides = 12;
        float flat = Mathf.Cos(Mathf.Pi / sides), lean = Mathf.RadToDeg(Mathf.Atan2((DropFoot - DropNeck) * flat, DropTop - DropFrom));
        float R(float y) => Mathf.Lerp(DropFoot, DropNeck, (y - DropFrom) / (DropTop - DropFrom));
        Vector3 On(float yaw, float y, float proud = 0) => Radial(yaw) * (R(y) * flat + proud) + Vector3.Up * y;
        // the heat shield, burnt black, its rim, and the cone in three bands: singed, white, white
        p.Mesh(Prism(sides, false, (0.35f, 0.24f), (0.86f, 0.32f), (1.08f, 0.44f), (1.08f, 0.50f), (DropFoot, DropFrom)), Transform3D.Identity, DropBurnt);
        p.Mesh(Prism(sides, false, (DropFoot, DropFrom), (R(0.74f), 0.74f)), Transform3D.Identity, DropSinged);
        p.Mesh(Prism(sides, false, (R(0.74f), 0.74f), (R(1.48f), 1.48f), (DropNeck, DropTop), (0.30f, DropTop + 0.05f)), Transform3D.Identity, white);
        foreach (float y in new[] { 0.74f, 1.48f })
            p.Mesh(Prism(sides, false, (R(y) - 0.02f, y - 0.03f), (R(y) + 0.025f, y - 0.02f), (R(y) + 0.025f, y + 0.02f), (R(y) - 0.02f, y + 0.03f)), Transform3D.Identity, f);
        // where the fire licked up the sides: no two streaks as long
        for (int i = 0; i < sides; i++)
        {
            float yaw = i * 30f, tall = 0.20f + i * 7 % 5 * 0.11f;
            if (i == 0) continue;   // the door
            for (int j = 0; j < 3; j++)
            {
                float mine = tall * (1 - 0.32f * ((i + j) % 3)), wide = 0.13f - 0.02f * j;
                p.Mesh(Lick(wide, mine), new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(-lean), Mathf.DegToRad(yaw), 0)), On(yaw, 0.765f, 0.004f + 0.001f * j) + Radial(yaw + 90) * (j - 1) * 0.12f), (i + j) % 2 == 0 ? DropSinged : DropBurnt);
            }
        }
        // the cargo door to the south: shut on the way down, a ramp once it stands
        const float doorY = 1.10f, doorTall = 0.66f;
        p.Turned(0.62f, doorTall + 0.10f, 0.05f, On(0, doorY, 0.0f), 0, f, lean);
        if (p.Variant == "open")
        {
            p.Turned(0.50f, doorTall, 0.05f, On(0, doorY, 0.012f), 0, HullLook.Dull(new Color(0.035f, 0.035f, 0.04f)), lean);
            p.Turned(0.40f, 0.03f, 0.05f, On(0, 1.30f, 0.018f), 0, steel, lean);                 // the rail its load hung on, a strap left behind
            p.Turned(0.05f, 0.34f, 0.03f, On(4, 1.12f, 0.03f), 0, band, lean);
            Vector3 hinge = On(0, doorY - doorTall / 2, 0.02f), lip = new(0, 0.03f, 1.24f);
            foreach (float s in Sides) p.Beam(hinge + Vector3.Right * s * 0.25f, lip + Vector3.Right * s * 0.25f, 0.05f, f);
            var slope = lip - hinge;
            p.Mesh(new BoxMesh { Size = new Vector3(0.50f, 0.025f, slope.Length()) }, new Transform3D(new Basis(Vector3.Right, Mathf.Atan2(-slope.Y, slope.Z)), (hinge + lip) / 2), white.Darkened(0.12f));
        }
        else
        {
            p.Turned(0.50f, doorTall, 0.05f, On(0, doorY, 0.02f), 0, white.Darkened(0.06f), lean);
            p.Turned(0.22f, 0.04f, 0.04f, On(0, doorY - 0.08f, 0.05f), 0, band, lean);
        }
        p.LampBox(0.16f, 0.05f, 0.05f, 0, 1.55f, R(1.55f) * flat + 0.04f, ViewStyle.Command.Flood);
        // hazard plates and small fittings round the cone
        foreach (float yaw in new[] { 90f, 270f }) p.Hazard(0.44f, 0.16f, On(yaw, 1.32f, 0.02f), yaw, lean);
        foreach (float yaw in new[] { 60f, 180f, 300f })
        {
            p.Turned(0.24f, 0.24f, 0.05f, On(yaw, 1.20f, 0.015f), yaw, f, lean);
            foreach (float s in Sides) p.Turned(0.07f, 0.07f, 0.05f, On(yaw, 1.20f + s * 0.055f, 0.035f), yaw, steel, lean);   // the little engines it steers with
        }
        // the legs: out from under the rim, a brace, a flat foot
        foreach (float yaw in new[] { 45f, 135f, 225f, 315f })
        {
            Vector3 o = Radial(yaw), hip = o * 0.94f + Vector3.Up * 0.70f, ankle = o * 1.12f + Vector3.Up * 0.07f;
            p.Beam(hip, ankle, 0.09f, steel);
            p.Beam(hip.Lerp(ankle, 0.05f), hip.Lerp(ankle, 0.45f), 0.13f, f);
            p.Beam(o * 0.55f + Vector3.Up * 0.30f, hip.Lerp(ankle, 0.7f), 0.05f, f);
            p.Cyl(0.14f, 0.05f, ankle.X, 0.03f, ankle.Z, f, seg: 12);
        }
        // the top: the ring the parachute hung on, its empty tub, three lugs, a beacon
        p.Cyl(0.36f, 0.10f, 0, DropTop + 0.08f, 0, f, seg: 20);
        p.Cyl(0.27f, 0.12f, 0, DropTop + 0.09f, 0, HullLook.Dull(new Color(0.06f, 0.06f, 0.065f)), seg: 18);
        foreach (float yaw in new[] { 0f, 120f, 240f }) p.Turned(0.08f, 0.14f, 0.06f, Radial(yaw) * 0.33f + Vector3.Up * (DropTop + 0.16f), yaw, band);
        p.Lamp(0.045f, 0.30f, DropTop + 0.19f, -0.16f, ViewStyle.Command.Beacon);
    }

    /// <summary>A lick of soot: wide at its foot, bent a little, gone at its tip. It stands on its own foot, on its own +z face.</summary>
    private static ArrayMesh Lick(float wide, float tall)
    {
        const int steps = 5;
        var verts = new List<Vector3>(); var index = new List<int>();
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, half = wide / 2 * (1 - t) * (1 + 0.35f * Mathf.Sin(t * 7)), bend = 0.02f * Mathf.Sin(t * 4 + wide * 40);
            verts.Add(new Vector3(bend - half, tall * t, 0)); verts.Add(new Vector3(bend + half, tall * t, 0));
            if (i < steps) index.AddRange([2 * i, 2 * i + 2, 2 * i + 3, 2 * i, 2 * i + 3, 2 * i + 1]);
        }
        return Baked(verts, verts.Select(_ => Vector3.Back).ToList(), verts.Select(v => new Vector2(v.X, v.Y)).ToList(), verts.Select(_ => new Vector2(wide / 2, tall / 2)).ToList(), index);
    }

    private const int DropGores = 16;

    /// <summary>A round of cloth in gores of two colours. at: where it is, by the angle and how far out (0 to 1).</summary>
    private static void Gores(KitParts p, Func<float, float, Vector3> at, int rings, bool under)
    {
        for (int half = 0; half < 2; half++)
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var index = new List<int>();
            const int across = 3;
            for (int g = half; g < DropGores; g += 2)
                for (int i = 0; i < rings; i++)
                    for (int s = 0; s < across; s++)
                    {
                        float a0 = Mathf.Tau * (g + s / (float)across) / DropGores, a1 = Mathf.Tau * (g + (s + 1) / (float)across) / DropGores, t0 = i / (float)rings, t1 = (i + 1) / (float)rings;
                        int b = verts.Count;
                        foreach (var (a, t) in new[] { (a0, t0), (a1, t0), (a1, t1), (a0, t1) })
                        {
                            verts.Add(at(a, t));
                            Vector3 round = at(a + 0.02f, Mathf.Max(t, 0.02f)) - at(a - 0.02f, Mathf.Max(t, 0.02f)), outward = at(a, t + 0.02f) - at(a, Mathf.Max(0, t - 0.02f));
                            var n = outward.Cross(round).Normalized();
                            norms.Add(n.Y < 0 && !under ? -n : n);
                        }
                        index.AddRange([b, b + 2, b + 3, b, b + 1, b + 2]);
                    }
            var mesh = Baked(verts, norms, verts.Select(v => new Vector2(v.X, v.Z)).ToList(), Enumerable.Repeat(Vector2.One, verts.Count).ToList(), index);
            var c = HullLook.Dull(half == 0 ? ViewStyle.HullBand : ViewStyle.HullWhite);
            p.Mesh(mesh, Transform3D.Identity, c);
            if (under) p.Mesh(Flipped(mesh), Transform3D.Identity, c.Darkened(0.25f) with { A = c.A });
        }
    }

    /// <summary>The parachute in the air, over the capsule it carries, with its lines.</summary>
    private static void DropCanopyLook(KitParts p, float w, float d, float h)
    {
        const float rim = 13f, wide = 4.6f, high = 3.0f, vent = 0.08f;
        Gores(p, (a, t) =>
        {
            float r = vent + (1 - vent) * t, puff = 1 + 0.05f * Mathf.Abs(Mathf.Sin(a * DropGores / 2)) * t;   // each gore bellies out between its seams
            return new Vector3(Mathf.Sin(a) * wide * Mathf.Sin(r * Mathf.Pi / 2) * puff, rim + high * Mathf.Cos(r * Mathf.Pi / 2), Mathf.Cos(a) * wide * Mathf.Sin(r * Mathf.Pi / 2) * puff);
        }, 8, under: true);
        for (int g = 0; g < DropGores; g += 2)
        {
            float a = Mathf.Tau * g / DropGores;
            p.Beam(new Vector3(0, DropTop + 1.6f, 0), new Vector3(Mathf.Sin(a) * wide, rim, Mathf.Cos(a) * wide), 0.035f, DropCord);
        }
        foreach (float yaw in new[] { 0f, 120f, 240f }) p.Beam(Radial(yaw) * 0.33f + Vector3.Up * (DropTop + 0.2f), new Vector3(0, DropTop + 1.6f, 0), 0.04f, DropCord);
    }

    /// <summary>The parachute on the ground: it came down in folds, its lines run back north-east to the capsule.</summary>
    private static void DropClothLook(KitParts p, float w, float d, float h)
    {
        Gores(p, (a, t) =>
        {
            float reach = 1.75f + 0.28f * Mathf.Sin(a * 2 + 0.6f) + 0.16f * Mathf.Sin(a * 5 + 1.9f);
            float folds = Mathf.Abs(Mathf.Sin(a * 4 + 2.2f * t + 0.5f * Mathf.Sin(a * 3))), air = Mathf.Exp(-6 * (t - 0.35f) * (t - 0.35f)) * (0.5f + 0.5f * Mathf.Sin(a + 0.8f));   // a little air is still caught under one side
            float y = 0.03f + 0.30f * air + 0.17f * folds * Mathf.Sqrt(t) * (1 - 0.55f * t);
            return new Vector3(Mathf.Sin(a) * reach * t * 1.15f, y - (t > 0.99f ? 0.03f : 0), Mathf.Cos(a) * reach * t * 0.85f);
        }, 9, under: false);
        for (int i = 0; i < 6; i++)
        {
            float x = -0.5f + i * 0.36f, sway = 0.16f * Mathf.Sin(i * 2.1f);
            p.Pipe(0.014f, DropCord, new Vector3(x, 0.06f, -1.0f), new Vector3(x * 0.8f + 0.25f + sway, 0.03f, -1.7f), new Vector3(0.75f + i * 0.05f - sway, 0.03f, -2.2f), new Vector3(1.05f + i * 0.02f, 0.03f, -2.6f));
        }
    }
}
