namespace MarsColony.Game.View;

/// Night lighting pass, fold-in (2026-12-08): the base's CO2 scrubber as a rack in the colony base's cutaway, against the south wall west of the door,
/// beside the west locker.
public static partial class Models
{
    private const float CdraW = 1.0f, CdraH = 1.9f, CdraD = 0.62f;

    private static Vector3 CdraRack(float w, float d) => new(-w / 2 + KitWallT + 0.6f + CdraW / 2 + 0.05f, KitFloorM, d / 2 - KitWallT - CdraD / 2 - 0.02f);

    private static void CdraRackLook(KitParts p, float w, float d)
    {
        var k = ViewStyle.Kit;
        var s = ViewStyle.AirLook;
        var r = CdraRack(w, d);
        float front = r.Z - CdraD / 2;   // the rack's open face looks north, into the room
        // the frame: two posts, a back panel, a top and a foot; open in front so the beds show
        p.Box(CdraW, CdraH, 0.04f, r.X, r.Y + CdraH / 2, r.Z + CdraD / 2 - 0.02f, WaterRack);
        foreach (float f in new[] { -1f, 1f }) p.Box(0.05f, CdraH, CdraD, r.X + f * (CdraW / 2 - 0.025f), r.Y + CdraH / 2, r.Z, WaterRack.Darkened(0.08f));
        p.Box(CdraW, 0.08f, CdraD, r.X, r.Y + 0.04f, r.Z, k.Dark);
        p.Box(CdraW + 0.02f, 0.06f, CdraD + 0.02f, r.X, r.Y + CdraH - 0.03f, r.Z, p.Accent);
        // the four beds standing in two pairs: desiccant (silver) outside, CO2 sorbent (gold heater foil) inside
        float bedY = r.Y + 0.15f + 0.45f, bedZ = r.Z - 0.04f;
        foreach (var (x, gold) in new[] { (-0.36f, false), (-0.13f, true), (0.13f, true), (0.36f, false) })
        {
            p.Cyl(0.095f, 0.9f, r.X + x, bedY, bedZ, gold ? s.Gold : s.Shell, seg: 14);
            p.Cyl(0.1f, 0.05f, r.X + x, bedY + 0.45f, bedZ, s.Steel, seg: 14);   // the bed's head flange
            p.Cyl(0.1f, 0.05f, r.X + x, bedY - 0.45f, bedZ, s.Steel, seg: 14);
        }
        // the selector valves between the beds' heads, and the manifold across them
        p.Box(CdraW - 0.16f, 0.06f, 0.08f, r.X, bedY + 0.55f, bedZ, s.Steel);
        foreach (float x in new[] { -0.25f, 0f, 0.25f }) p.Cyl(0.05f, 0.1f, r.X + x, bedY + 0.62f, bedZ, k.Dark, seg: 10);
        // the blower and its precooler on the top shelf, the duct back into the cabin through the top
        p.Box(CdraW - 0.1f, 0.04f, CdraD - 0.06f, r.X, r.Y + 1.3f, r.Z, k.Steel);
        p.Cyl(0.16f, 0.22f, r.X - 0.22f, r.Y + 1.48f, r.Z - 0.02f, s.Machine, new Vector3(90, 0, 0), seg: 16);   // the blower drum, axis toward the room
        p.Box(0.36f, 0.3f, 0.36f, r.X + 0.2f, r.Y + 1.47f, r.Z, s.Filter);   // the precooler with its fins
        for (int i = 0; i < 4; i++) p.Box(0.37f, 0.015f, 0.01f, r.X + 0.2f, r.Y + 1.36f + 0.07f * i, front + 0.12f, k.Dark);
        p.Cyl(0.08f, 0.3f, r.X - 0.22f, r.Y + CdraH - 0.05f, r.Z + 0.05f, s.Steel, seg: 12);   // the duct up through the rack's top
        // the air-save pump at the foot, and the controller panel on the right post
        p.Box(0.3f, 0.18f, 0.3f, r.X + 0.28f, r.Y + 0.17f, r.Z + 0.05f, s.Machine);
        p.Box(0.02f, 0.3f, 0.2f, r.X + CdraW / 2 - 0.05f, r.Y + 1.0f, front + 0.12f, k.Dark);
    }

    private static readonly Dictionary<(float, float), ArrayMesh?[]> CdraLamps = new();

    public static ArrayMesh CdraLamp(float w, float d, int state, bool halfCycle)
    {
        state = Math.Clamp(state, 0, 5);
        if (!CdraLamps.TryGetValue((w, d), out var set)) CdraLamps[(w, d)] = set = new ArrayMesh?[12];
        int i = state * 2 + (halfCycle ? 1 : 0);
        return set[i] ??= BakeCdraLamp(w, d, state % 3, state >= 3, halfCycle);
    }

    private static ArrayMesh BakeCdraLamp(float w, float d, int lamp, bool amine, bool halfCycle)
    {
        var s = ViewStyle.AirLook;
        var p = new AirParts();
        var r = CdraRack(w, d);
        float front = r.Z - CdraD / 2;
        p.Box(new Vector3(0.1f, 0.05f, 0.02f), new Vector3(r.X + CdraW / 2 - 0.05f, r.Y + 1.2f, front + 0.1f), s.Lamp[lamp]);
        if (lamp == 1)   // the baking sorbent bed's heater glows through its foil, one of the pair at a time
            p.Box(new Vector3(0.12f, 0.6f, 0.02f), new Vector3(r.X + (halfCycle ? 0.13f : -0.13f), r.Y + 0.6f, front + 0.17f), s.HotGlow);
        if (amine)   // the amine refit: a gold band across the rack's head
            p.Box(new Vector3(CdraW - 0.1f, 0.06f, 0.02f), new Vector3(r.X, r.Y + CdraH - 0.12f, front + 0.02f), s.Gold);
        return MeshMerge.Build(p.Parts);
    }
}
