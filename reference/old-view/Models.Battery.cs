namespace MarsColony.Game.View;

/// The battery family (asset pass 6, Ivo 2026-12-06: they stood by the solar field as plain cabinets).
public static partial class Models
{
    public enum BatteryForm { Bank, NewCells, Hall }

    /// One battery look at one footprint: its body and its charge bar in each charge and state (baked when first shown).
    public sealed class BatterySet
    {
        private ArrayMesh? _body;
        private readonly ArrayMesh?[] _bars = new ArrayMesh?[2 * (Segments + 1)];
        internal BatteryForm Form;
        internal float W, D;

        public const int Segments = MarsColony.Core.Simulation.Sim.BatteryBarSegments;

        public ArrayMesh Body => _body ??= BakeBattery(Form, W, D);

        public ArrayMesh Bar(int lit, bool stopped)
        {
            lit = Math.Clamp(lit, 0, Segments);
            int i = (stopped ? Segments + 1 : 0) + lit;
            return _bars[i] ??= BakeBatteryBar(Form, W, D, lit, stopped);
        }
    }

    private static readonly Dictionary<(BatteryForm, float, float), BatterySet> BatterySets = new();

    public static bool IsBattery(string kind) => KindLook.Model(kind) is "battery_cabinets" or "battery_hall";

    public static BatteryForm BatteryFormOf(string kind) =>
        KindLook.Model(kind) == "battery_hall" ? BatteryForm.Hall
        : KindLook.TierBand(kind) is { Length: >= 3 } ? BatteryForm.NewCells
        : BatteryForm.Bank;

    public static BatterySet Battery(string kind, float w, float d)
    {
        var form = BatteryFormOf(kind);
        if (!BatterySets.TryGetValue((form, w, d), out var set)) BatterySets[(form, w, d)] = set = new BatterySet { Form = form, W = w, D = d };
        return set;
    }

    private static Model BatteryModel(string kind, float w, float d)
    {
        var m = new Model();
        m.AddKitMesh(Battery(kind, w, d).Body, ViewStyle.KindColour(kind), body: true);
        return m;
    }

    // ---- baking ---------------------------------------------------------------------------------------------------------------------------------

    private static ArrayMesh BakeBattery(BatteryForm form, float w, float d)
    {
        var p = new SolarParts(0);   // the solar pass's unit-primitive parts list (Models.Solar.cs)
        if (form == BatteryForm.Hall) BatteryHallLook(p, w, d);
        else BatteryBankLook(p, w, d, form == BatteryForm.NewCells);
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static void HazardRun(SolarParts p, float len, int n, Vector3 at, float thick, float deep)
    {
        var s = ViewStyle.BatteryLook;
        float bw = len / n;
        for (int i = 0; i < n; i++)
            p.Box(new Vector3(bw, thick, deep), at + new Vector3(-len / 2 + bw * (i + 0.5f), 0, 0), i % 2 == 0 ? s.Hazard : s.HazardDark);
    }

    // the bank's enclosure in plan and height: west margin for the disconnect box, east margin for the thermal unit
    private const float BankWest = 0.45f, BankEast = 0.5f, BankFoot = 0.18f, BankBoxH = 1.0f, BankDeep = 0.8f;

    private static void BatteryBankLook(SolarParts p, float w, float d, bool newCells)
    {
        var s = ViewStyle.BatteryLook;
        var steel = ViewStyle.Kit.Steel;
        // the cast pad and its hazard edge (south, toward the camera)
        p.Box(new Vector3(w - 0.05f, 0.06f, d - 0.05f), new Vector3(0, 0.03f, 0), HullLook.Dull(s.Pad));
        HazardRun(p, w - 0.2f, 12, new Vector3(0, 0.065f, d / 2 - 0.13f), 0.015f, 0.14f);
        // the skid
        foreach (float z in new[] { -(d / 2 - 0.55f), d / 2 - 0.55f })
            p.Box(new Vector3(w - 0.4f, 0.12f, 0.12f), new Vector3(0, 0.12f, z), steel);
        // the insulated enclosure
        float x0 = -w / 2 + BankWest, x1 = w / 2 - BankEast, ew = x1 - x0, cx = (x0 + x1) / 2, ed = d - BankDeep, top = BankFoot + BankBoxH;
        p.Box(new Vector3(ew, BankBoxH, ed), new Vector3(cx, BankFoot + BankBoxH / 2, 0), HullLook.Dull(s.Shell));
        foreach (float x in new[] { x0, x1 })   // the corner posts
            foreach (float z in new[] { -ed / 2, ed / 2 })
                p.Box(new Vector3(0.06f, BankBoxH + 0.02f, 0.06f), new Vector3(x, BankFoot + BankBoxH / 2, z), s.Seam);
        // the two front doors, their handles, the high-voltage placard on the west door
        float doorW = ew / 2 - 0.08f, doorH = BankBoxH - 0.16f, fz = ed / 2 + 0.012f;
        for (int i = 0; i < 2; i++)
        {
            float dx = cx + (i == 0 ? -1 : 1) * (ew / 4);
            p.Box(new Vector3(doorW, doorH, 0.02f), new Vector3(dx, BankFoot + BankBoxH / 2 - 0.02f, fz), HullLook.Dull(s.Shell.Darkened(0.06f)));
            p.Box(new Vector3(0.04f, 0.18f, 0.03f), new Vector3(dx + (i == 0 ? doorW / 2 - 0.08f : -doorW / 2 + 0.08f), BankFoot + BankBoxH * 0.45f, fz + 0.02f), s.HazardDark);
        }
        var placard = new Vector3(cx - ew / 4, BankFoot + BankBoxH * 0.42f, fz + 0.015f);
        p.Box(new Vector3(0.17f, 0.17f, 0.01f), placard, s.Hazard, new Vector3(0, 0, 45));
        p.Box(new Vector3(0.05f, 0.05f, 0.012f), placard + new Vector3(0, 0, 0.002f), s.HazardDark, new Vector3(0, 0, 45));
        if (newCells)   // the upgrade's gold band across the doors
            p.Box(new Vector3(ew + 0.02f, 0.07f, ed + 0.02f), new Vector3(cx, BankFoot + 0.12f, 0), ViewStyle.Shop.Crane);
        // the charge bar's dark bezel (the lit segments are their own mesh, BakeBatteryBar)
        var (barL, barY, barZ, segW, segH) = BankBar(w, d);
        p.Box(new Vector3(segW * BatterySet.Segments + 0.24f, segH + 0.06f, 0.02f), new Vector3(barL + (segW * BatterySet.Segments + 0.1f) / 2 - 0.08f, barY, barZ - 0.012f), s.HazardDark);
        // the radiator on the roof: a plate and its fins (the new cells: taller, denser, on a coolant manifold)
        int fins = newCells ? 16 : 10;
        float finH = newCells ? 0.36f : 0.26f;
        p.Box(new Vector3(ew - 0.1f, 0.04f, ed - 0.1f), new Vector3(cx, top + 0.02f, 0), s.Fin);
        for (int i = 0; i < fins; i++)
            p.Box(new Vector3(0.025f, finH, ed - 0.22f), new Vector3(x0 + 0.12f + (ew - 0.24f) * i / (fins - 1), top + 0.04f + finH / 2, 0), s.Fin.Lightened(0.12f));
        if (newCells)
            foreach (float z in new[] { -(ed / 2 - 0.08f), ed / 2 - 0.08f })
                p.Cyl(0.035f, ew - 0.1f, new Vector3(cx, top + 0.1f, z), s.Copper, 8, Vector3.Right);
        // the thermal unit on the east end, its fan (the new cells: two)
        float ux = x1 + BankEast / 2 - 0.02f, uh = 0.78f;
        p.Box(new Vector3(BankEast - 0.1f, uh, ed - 0.2f), new Vector3(ux, BankFoot + uh / 2, 0), s.Unit);
        foreach (float fz2 in newCells ? new[] { -0.22f, 0.22f } : new[] { 0f })
        {
            float r = newCells ? 0.17f : 0.24f;
            p.Cyl(r, 0.03f, new Vector3(ux + BankEast / 2 - 0.04f, BankFoot + uh / 2, fz2), s.HazardDark, 12, Vector3.Right);
            p.Cyl(r * 0.25f, 0.04f, new Vector3(ux + BankEast / 2 - 0.03f, BankFoot + uh / 2, fz2), s.Unit, 8, Vector3.Right);
        }
        p.Box(new Vector3(0.12f, 0.06f, 0.06f), new Vector3(x1 + 0.03f, top - 0.2f, -ed / 2 + 0.2f), s.Copper);   // the coolant line into the box
        // the west end: the disconnect box (its red handle), and the high-voltage conduit in from the solar field along the ground
        float bx = x0 - BankWest / 2 + 0.02f;
        p.Box(new Vector3(BankWest - 0.12f, 0.5f, 0.38f), new Vector3(bx, 0.62f, 0.05f), s.Unit);
        p.Box(new Vector3(0.05f, 0.16f, 0.06f), new Vector3(bx - 0.02f, 0.68f, 0.27f), new Color(0.80f, 0.10f, 0.08f));
        p.Box(new Vector3(0.14f, 0.06f, 0.06f), new Vector3(x0 - 0.04f, 0.72f, 0.05f), s.HighVolt);
        foreach (float cz in newCells ? new[] { -0.05f, 0.12f } : new[] { 0.05f })
        {
            p.Cyl(0.035f, 0.32f, new Vector3(bx, 0.21f, cz), s.HighVolt, 8);
            float run = bx + w / 2;
            p.Box(new Vector3(run, 0.07f, 0.07f), new Vector3(-w / 2 + run / 2, 0.05f, cz), s.HighVolt);
        }
    }

    private static (float L, float Y, float Z, float SegW, float SegH) BankBar(float w, float d)
    {
        float x0 = -w / 2 + BankWest, x1 = w / 2 - BankEast, ew = x1 - x0, cx = (x0 + x1) / 2, ed = d - BankDeep;
        const float segW = 0.15f;
        return (cx + ew / 4 - segW * BatterySet.Segments / 2 + 0.06f, BankFoot + BankBoxH - 0.17f, ed / 2 + 0.04f, segW, 0.1f);
    }

    // the hall in plan: the inverter skid's aisle at the west end; the berm along the north and the east end
    private const float HallSkid = 1.5f, HallBerm = 0.9f, HallRoof = 2.7f;

    private static void BatteryHallLook(SolarParts p, float w, float d)
    {
        var s = ViewStyle.BatteryLook;
        var steel = ViewStyle.Shop.MarsSteel;
        p.Box(new Vector3(w - 0.05f, 0.06f, d - 0.05f), new Vector3(0, 0.03f, 0), HullLook.Dull(s.Pad));
        HazardRun(p, w - 0.3f, 24, new Vector3(0, 0.065f, d / 2 - 0.12f), 0.015f, 0.12f);
        float hx0 = -w / 2 + HallSkid, hx1 = w / 2 - 0.45f, hw = hx1 - hx0, hcx = (hx0 + hx1) / 2;
        float zN = -d / 2 + HallBerm, zS = d / 2 - 0.35f, hd = zS - zN, hcz = (zN + zS) / 2;
        // the stepped regolith berm: north along the hall, and round the east end
        for (int i = 0; i < 3; i++)
        {
            float deep = HallBerm - 0.22f * i, hgt = 0.75f * (i + 1);
            var c = HullLook.Dull(s.Berm.Darkened(0.04f * i));
            p.Box(new Vector3(hw + 0.4f, 0.75f, deep), new Vector3(hcx + 0.2f, hgt - 0.375f, -d / 2 + deep / 2 + 0.03f), c);
            p.Box(new Vector3(0.4f - 0.1f * i, 0.75f, hd - 0.2f), new Vector3(w / 2 - 0.22f + 0.05f * i, hgt - 0.375f, hcz + 0.1f), c);
        }
        // the container of Earth cells: white ends and roof, its long south side all rack doors
        float cx0 = hx0 + 0.25f, cx1 = hx1 - 0.35f, cw = cx1 - cx0, ccx = (cx0 + cx1) / 2, cd = 1.9f, ch = 2.2f, ccz = hcz + 0.15f;
        p.Box(new Vector3(cw, ch, cd), new Vector3(ccx, 0.1f + ch / 2, ccz), HullLook.Dull(s.Container));
        p.Box(new Vector3(cw + 0.06f, 0.12f, cd + 0.06f), new Vector3(ccx, 0.1f + ch, ccz), s.Seam);
        p.Box(new Vector3(cw + 0.06f, 0.12f, cd + 0.06f), new Vector3(ccx, 0.12f, ccz), s.Seam);
        int racks = Math.Max(3, (int)(cw / 0.9f));
        float rw = (cw - 0.3f) / racks, fz = ccz + cd / 2 + 0.012f;
        for (int i = 0; i < racks; i++)
        {
            float rx = cx0 + 0.15f + rw * (i + 0.5f);
            p.Box(new Vector3(rw - 0.06f, ch - 0.36f, 0.02f), new Vector3(rx, 0.1f + ch / 2, fz), s.Rack);
            for (int v = 0; v < 4; v++)   // the vent slots
                p.Box(new Vector3(rw - 0.26f, 0.035f, 0.02f), new Vector3(rx, 0.55f + v * 0.12f, fz + 0.01f), s.Seam.Darkened(0.2f));
            p.Box(new Vector3(0.035f, 0.22f, 0.03f), new Vector3(rx + rw / 2 - 0.14f, 1.1f, fz + 0.02f), s.Seam);   // the handle
        }
        // the portal frame: columns front and back, the eaves beams, the corrugated roof and its ribs
        int bays = Math.Max(2, (int)Mathf.Round(hw / 1.6f));
        for (int i = 0; i <= bays; i++)
        {
            float x = hx0 + hw * i / bays;
            p.Box(new Vector3(0.14f, HallRoof, 0.14f), new Vector3(x, HallRoof / 2, zN + 0.07f), steel);
            p.Box(new Vector3(0.14f, HallRoof, 0.14f), new Vector3(x, HallRoof / 2, zS), steel);
            for (int b = 0; b < 4; b++)   // the hazard wrap on the front column's foot
                p.Box(new Vector3(0.16f, 0.15f, 0.16f), new Vector3(x, 0.15f + b * 0.15f, zS), b % 2 == 0 ? s.Hazard : s.HazardDark);
        }
        p.Box(new Vector3(hw + 0.14f, 0.3f, 0.12f), new Vector3(hcx, HallRoof - 0.15f, zS + 0.02f), steel);   // the fascia (the charge bar hangs on it)
        p.Box(new Vector3(hw + 0.14f, 0.2f, 0.12f), new Vector3(hcx, HallRoof - 0.1f, zN + 0.07f), steel);
        p.Box(new Vector3(hw + 0.3f, 0.08f, hd + 0.4f), new Vector3(hcx, HallRoof + 0.04f, hcz), HullLook.Dull(steel.Lightened(0.12f)));
        for (int i = 0; i <= bays * 3; i++)
            p.Box(new Vector3(0.05f, 0.05f, hd + 0.4f), new Vector3(hx0 - 0.1f + (hw + 0.2f) * i / (bays * 3), HallRoof + 0.1f, hcz), steel);
        // the thermal system on the roof: two radiator banks with fans; the coolant risers from the container's roof
        foreach (float rx in new[] { hcx - hw / 4, hcx + hw / 4 })
        {
            p.Box(new Vector3(1.5f, 0.32f, hd * 0.55f), new Vector3(rx, HallRoof + 0.24f, hcz - 0.2f), s.Unit);
            p.Cyl(0.3f, 0.05f, new Vector3(rx - 0.35f, HallRoof + 0.42f, hcz - 0.2f), s.HazardDark, 14);
            p.Cyl(0.3f, 0.05f, new Vector3(rx + 0.35f, HallRoof + 0.42f, hcz - 0.2f), s.HazardDark, 14);
            for (int f = 0; f < 8; f++)   // the radiator fins south of the fans
                p.Box(new Vector3(1.4f, 0.42f, 0.025f), new Vector3(rx, HallRoof + 0.29f, hcz + hd * 0.08f + f * 0.08f), s.Fin.Lightened(0.12f));
            p.Cyl(0.05f, HallRoof - ch - 0.1f, new Vector3(rx, ch + 0.1f + (HallRoof - ch - 0.1f) / 2, ccz - 0.5f), s.Copper, 8);
            p.Cyl(0.05f, HallRoof - ch - 0.1f, new Vector3(rx + 0.2f, ch + 0.1f + (HallRoof - ch - 0.1f) / 2, ccz - 0.5f), s.Seam, 8);
        }
        // the busbars: three copper bars on standoffs along the racks' tops, into the skid
        float busY = ch + 0.02f, busZ = fz + 0.2f;
        for (int b = 0; b < 3; b++)
            p.Box(new Vector3(cx1 - (-w / 2 + 1.0f), 0.05f, 0.03f), new Vector3((cx1 + (-w / 2 + 1.0f)) / 2, busY + b * 0.09f, busZ), s.Copper);
        for (int i = 0; i <= racks; i += 2)
        {
            float x = cx0 + 0.15f + rw * i;
            p.Box(new Vector3(0.05f, 0.3f, 0.05f), new Vector3(x, busY + 0.09f, busZ - 0.04f), s.HazardDark);
            p.Box(new Vector3(0.05f, 0.05f, 0.24f), new Vector3(x, busY + 0.09f, busZ - 0.14f), s.HazardDark);
        }
        // the inverter and transformer skid at the west end, its fin pack, and the conduits in from the solar field
        float sx = -w / 2 + HallSkid / 2;
        p.Box(new Vector3(HallSkid - 0.2f, 0.12f, d - 0.6f), new Vector3(sx, 0.12f, 0), steel);
        p.Box(new Vector3(1.0f, 1.7f, 1.3f), new Vector3(sx + 0.1f, 1.03f, -0.4f), HullLook.Dull(ViewStyle.Kit.Cabinet));
        p.Box(new Vector3(1.04f, 0.1f, 1.34f), new Vector3(sx + 0.1f, 1.6f, -0.4f), s.Hazard);
        p.Box(new Vector3(0.9f, 1.0f, 0.8f), new Vector3(sx + 0.1f, 0.68f, 0.75f), s.Unit);   // the transformer
        for (int f = 0; f < 6; f++)
            p.Box(new Vector3(0.025f, 0.8f, 0.5f), new Vector3(sx - 0.38f + f * 0.08f, 0.68f, 1.34f), s.Fin.Lightened(0.12f));
        p.Box(new Vector3(0.2f, 0.2f, 0.01f), new Vector3(sx + 0.1f, 0.85f, 1.16f), s.Hazard, new Vector3(0, 0, 45));   // its placard
        foreach (float cz in new[] { -0.15f, 0.0f, 0.15f })
        {
            p.Cyl(0.04f, 0.4f, new Vector3(sx - 0.45f, 0.25f, cz - 0.4f), s.HighVolt, 8);
            p.Box(new Vector3(0.35f, 0.08f, 0.08f), new Vector3(-w / 2 + 0.17f, 0.06f, cz - 0.4f), s.HighVolt);
        }
        // the charge bar's bezel on the fascia
        var (barL, barY, barZ, segW, segH) = HallBar(w, d);
        p.Box(new Vector3(segW * BatterySet.Segments + 0.5f, segH + 0.1f, 0.02f), new Vector3(barL + (segW * BatterySet.Segments + 0.3f) / 2 - 0.16f, barY, barZ - 0.015f), s.HazardDark);
    }

    private static (float L, float Y, float Z, float SegW, float SegH) HallBar(float w, float d)
    {
        float hx0 = -w / 2 + HallSkid, hx1 = w / 2 - 0.45f, hcx = (hx0 + hx1) / 2;
        const float segW = 0.36f;
        return (hcx - segW * BatterySet.Segments / 2 + 0.2f, HallRoof - 0.15f, d / 2 - 0.35f + 0.1f, segW, 0.16f);
    }

    private static ArrayMesh BakeBatteryBar(BatteryForm form, float w, float d, int lit, bool stopped)
    {
        var s = ViewStyle.BatteryLook;
        var (l, y, z, segW, segH) = form == BatteryForm.Hall ? HallBar(w, d) : BankBar(w, d);
        var lightColour = stopped ? s.Bar[0] : lit switch { 1 => s.Bar[1], 2 => s.Bar[2], _ => s.Bar[3] };
        var parts = new List<(Mesh, Transform3D, Color)>();
        var box = UnitBox;
        float gap = segW * 0.18f;
        for (int i = 0; i < BatterySet.Segments; i++)
        {
            var at = new Vector3(l + segW * (i + 0.5f), y, z);
            var c = stopped ? s.Bar[0] : i < lit ? lightColour : lit == 0 && i == 0 ? s.Bar[1] : s.Bar[0];   // empty: the first segment red
            parts.Add((box, new Transform3D(Basis.FromScale(new Vector3(segW - gap, segH, 0.02f)), at), c));
        }
        float dot = segH * 0.9f;
        parts.Add((box, new Transform3D(Basis.FromScale(new Vector3(dot, dot, 0.02f)), new Vector3(l - segW * 0.5f, y, z)), stopped ? s.Dot[1] : s.Dot[0]));
        return MeshMerge.Build(parts);
    }
}
