namespace MarsColony.View.Models;

/// The solar family (asset pass 5, Ivo 2026-12-06: the most common shape on a big colony's map).
public static partial class Models
{
    public enum SolarForm { Earth, Regolith, Block }

    /// One solar look at one footprint: its body at each dust level (baked when first shown) and its LED in each state.
    public sealed class SolarSet
    {
        private readonly ArrayMesh?[] _bodies = new ArrayMesh?[4];
        private readonly ArrayMesh?[] _leds = new ArrayMesh?[4];
        internal SolarForm Form;
        internal float W, D;

        public ArrayMesh Body(int dust) => _bodies[dust = Math.Clamp(dust, 0, 3)] ??= BakeSolar(Form, W, D, dust);

        public ArrayMesh Led(int state) => _leds[state = Math.Clamp(state, 0, 3)] ??= BakeSolarLed(Form, W, D, state);
    }

    private static readonly Dictionary<(SolarForm, float, float), SolarSet> SolarSets = new();

    public static SolarSet Solar(float w, float d, SolarForm form = SolarForm.Earth)
    {
        if (!SolarSets.TryGetValue((form, w, d), out var set)) SolarSets[(form, w, d)] = set = new SolarSet { Form = form, W = w, D = d };
        return set;
    }

    public static int SolarDustLevel(int permille)
    {
        var steps = ViewStyle.SolarDustSteps;
        int level = 0;
        while (level < steps.Length && permille < steps[level] * 1000f) level++;
        return level;
    }

    /// <summary>The one leaning sheet of a tile or a framed panel, in the building's own place: the middles of its low and its high edge, and half its width. Null: a kind that is not one sheet.</summary>
    public static (Vector3 Low, Vector3 High, float Half)? SheetOf(string model, float w, float d)
    {
        if (model is not ("solar_tile" or "regolith_panel")) return null;
        const float Edge = 0.3f;
        var at = Solar(w, d, model == "solar_tile" ? SolarForm.Earth : SolarForm.Regolith).Body(0).GetFaces();
        float z0 = at.Min(p => p.Z), z1 = at.Max(p => p.Z), half = at.Max(p => Mathf.Abs(p.X));
        return (new Vector3(0, at.Where(p => p.Z > z1 - Edge).Max(p => p.Y), z1), new Vector3(0, at.Where(p => p.Z < z0 + Edge).Max(p => p.Y), z0), half);
    }

    private static Model SolarModel(float w, float d, SolarForm form = SolarForm.Earth)
    {
        var m = new Model();
        m.AddKitMesh(Solar(w, d, form).Body(0), ViewStyle.SolarBlue, body: true);
        return m;
    }

    // ---- baking ---------------------------------------------------------------------------------------------------------------------------------

    private static readonly BoxMesh UnitBox = new() { Size = Vector3.One };
    private static readonly Dictionary<int, CylinderMesh> UnitCyls = new();

    /// The parts of one solar body before the bake: unit primitives scaled by their transforms, so nothing makes a mesh per part.
    private sealed class SolarParts(int dust)
    {
        public readonly List<(Mesh, Transform3D, Color)> Parts = new();
        public readonly int Dust = dust;
        private uint _seed = 12345;

        public void Box(Vector3 size, Vector3 at, Color c, Vector3 rotDeg = default) =>
            Parts.Add((UnitBox, new Transform3D(Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)) * Basis.FromScale(size), at), c));

        public void Box(Vector3 size, Transform3D at, Color c) => Parts.Add((UnitBox, at * new Transform3D(Basis.FromScale(size), Vector3.Zero), c));

        public void Cyl(float r, float h, Vector3 at, Color c, int seg = 6, Vector3? up = null)
        {
            if (!UnitCyls.TryGetValue(seg, out var mesh)) UnitCyls[seg] = mesh = new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 1f, RadialSegments = seg, Rings = 1 };
            var basis = up is { } u && !u.Normalized().IsEqualApprox(Vector3.Up) ? new Basis(new Quaternion(Vector3.Up, u.Normalized())) : Basis.Identity;
            Parts.Add((mesh, new Transform3D(basis * Basis.FromScale(new Vector3(r, h, r)), at), c));
        }

        public void Strut(Vector3 a, Vector3 b, float r, Color c) => Cyl(r, a.DistanceTo(b), (a + b) / 2, c, 4, b - a);

        public float Jitter()
        {
            _seed = _seed * 1664525u + 1013904223u;
            return (_seed >> 8) / 16777216f;
        }

        public Color Cell(Color clean, float low)
        {
            float amount = ViewStyle.SolarDustTint[Dust] * (0.65f + 0.55f * low + 0.3f * (Jitter() - 0.5f));
            var c = clean.Lerp(ViewStyle.SolarDust, Mathf.Clamp(amount, 0f, 0.85f));
            return amount > 0.36f ? HullLook.Dull(c) : HullLook.Glazed(c);
        }
    }

    private static Transform3D SolarTable(SolarParts p, float cx, float cz, float across, float slope, float tiltDeg, float lowY, int nx, int nz,
        float gap, float frameW, float frameH, Color glass, Color back, Color frame)
    {
        var table = TableFrame(cx, cz, slope, tiltDeg, lowY);
        // in the table's frame: x across, -z up the slope (north), +y off the glass
        p.Box(new Vector3(across, 0.03f, slope), table, back);
        float inW = across - 2 * frameW, inL = slope - 2 * frameW;
        float cw = (inW - gap * (nx - 1)) / nx, cl = (inL - gap * (nz - 1)) / nz;
        for (int j = 0; j < nz; j++)
        {
            float z = -inL / 2 + cl / 2 + j * (cl + gap);
            float low = (z + inL / 2) / inL;   // 0 at the top (north), 1 at the low edge
            for (int i = 0; i < nx; i++)
            {
                float x = -inW / 2 + cw / 2 + i * (cw + gap);
                p.Box(new Vector3(cw, 0.02f, cl), table * new Transform3D(Basis.Identity, new Vector3(x, 0.02f, z)), p.Cell(glass, low));
            }
        }
        // the frame: two rails up the slope, the low and high rails across
        foreach (float x in new[] { -across / 2 + frameW / 2, across / 2 - frameW / 2 })
            p.Box(new Vector3(frameW, frameH, slope), table * new Transform3D(Basis.Identity, new Vector3(x, frameH / 2 - 0.01f, 0)), frame);
        foreach (float z in new[] { -slope / 2 + frameW / 2, slope / 2 - frameW / 2 })
            p.Box(new Vector3(across, frameH, frameW), table * new Transform3D(Basis.Identity, new Vector3(0, frameH / 2 - 0.01f, z)), frame);
        return table;
    }

    private static Vector3 Under(Transform3D table, float x, float u) => table * new Vector3(x, -0.03f, -u);

    private static ArrayMesh BakeSolar(SolarForm form, float w, float d, int dust)
    {
        var p = new SolarParts(dust);
        switch (form)
        {
            case SolarForm.Earth: EarthTile(p, w, d); break;
            case SolarForm.Regolith: RegolithPanel(p, w, d); break;
            default: ArrayBlock(p, w, d); break;
        }
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static (float Across, float Slope) PanelSize(float w, float d, float tiltDeg)
    {
        float slope = Mathf.Min(4.9f, (d - 0.3f) / Mathf.Cos(Mathf.DegToRad(tiltDeg)));
        return (w - 0.1f, slope);
    }

    private static void EarthTile(SolarParts p, float w, float d)
    {
        var s = ViewStyle.SolarLook;
        const float tilt = 25f, low = 0.5f;
        var (across, slope) = PanelSize(w, d, tilt);
        int nx = Math.Max(2, (int)Mathf.Round(across / 0.42f)), nz = Math.Max(3, (int)Mathf.Round(slope / 0.42f));
        var f = ViewStyle.HullFrame;
        var table = SolarTable(p, 0, 0, across, slope, tilt, low, nx, nz, 0.02f, 0.05f, 0.05f, s.EarthCell, s.EarthBack, s.Alu);
        void On(float x, float u, float y, float sx, float sy, float sz, Color c) => p.Box(new Vector3(sx, sy, sz), table * new Transform3D(Basis.Identity, new Vector3(x, y, -u)), c);
        // modules bolted side by side: a rail between them, a clamp at every joint
        int rows = Math.Max(2, (int)Mathf.Round(slope / 1.6f));
        for (int i = 1; i < rows; i++)
        {
            float u = -slope / 2 + slope * i / rows;
            On(0, u, 0.022f, across, 0.045f, 0.07f, s.Alu);
            foreach (float x in Sides) On(x * (across / 2 - 0.03f), u, 0.03f, 0.10f, 0.06f, 0.14f, f);
        }
        foreach (float x in Sides) foreach (float e in Sides) On(x * (across / 2 - 0.04f), e * (slope / 2 - 0.04f), 0.02f, 0.13f, 0.08f, 0.13f, f);   // corner castings
        On(-across / 2 + 0.16f, -slope / 2 - 0.012f, 0.01f, 0.18f, 0.05f, 0.02f, ViewStyle.HullBand);
        // the frame under it: two rafters, a cross tube, an A-frame a side on a ground beam, feet with their pegs
        float hi = slope / 2 - 0.35f;
        foreach (float x in Sides)
        {
            float px = x * (across / 2 - 0.20f);
            On(px, 0, -0.07f, 0.08f, 0.10f, slope - 0.2f, f);
            Vector3 a = Under(table, px, -hi) - new Vector3(0, 0.08f, 0), b = Under(table, px, hi) - new Vector3(0, 0.08f, 0);
            Beam(new Vector3(px, 0.08f, a.Z), a, 0.09f);
            Beam(new Vector3(px, 0.08f, b.Z), b, 0.09f);
            Beam(new Vector3(px, 0.10f, a.Z + (b.Z - a.Z) * 0.45f), b.Lerp(a, 0.32f), 0.06f);
            p.Box(new Vector3(0.10f, 0.08f, a.Z - b.Z + 0.3f), new Vector3(px, 0.05f, (a.Z + b.Z) / 2), f);
            foreach (float z in new[] { a.Z, b.Z })
            {
                p.Box(new Vector3(0.30f, 0.03f, 0.30f), new Vector3(px, 0.015f, z), s.Alu.Darkened(0.3f));
                foreach (float k in Sides) p.Cyl(0.018f, 0.09f, new Vector3(px + k * 0.11f, 0.05f, z + 0.1f), s.Box);
            }
        }
        var back = Under(table, 0, hi) - new Vector3(0, 0.10f, 0);
        Beam(new Vector3(-across / 2 + 0.2f, back.Y, back.Z), new Vector3(across / 2 - 0.2f, back.Y, back.Z), 0.07f);
        Beam(new Vector3(-across / 2 + 0.2f, 0.12f, back.Z), new Vector3(across / 2 - 0.2f, back.Y - 0.1f, back.Z), 0.04f);
        void Beam(Vector3 from, Vector3 to, float thick)
        {
            var dir = to - from;
            p.Box(new Vector3(thick, dir.Length(), thick), new Transform3D(new Basis(new Quaternion(Vector3.Up, dir.Normalized())), (from + to) / 2), f);
        }
        // the power box on the east leg: a white case with a dark lid and an orange tag, its conduit down and away north along the ground
        var jb = EarthJunction(w, d);
        p.Box(new Vector3(0.20f, 0.30f, 0.16f), jb, ViewStyle.HullWhite);
        p.Box(new Vector3(0.22f, 0.04f, 0.18f), jb + new Vector3(0, 0.16f, 0), f);
        p.Box(new Vector3(0.08f, 0.06f, 0.01f), jb + new Vector3(0, 0.04f, 0.082f), ViewStyle.HullBand);
        p.Cyl(0.022f, jb.Y, new Vector3(jb.X, jb.Y / 2, jb.Z), s.Cable);
        p.Box(new Vector3(0.05f, 0.04f, jb.Z + d / 2 - 0.05f), new Vector3(jb.X, 0.02f, (jb.Z - d / 2 + 0.05f) / 2), s.Cable);
    }

    private static void RegolithPanel(SolarParts p, float w, float d)
    {
        var s = ViewStyle.SolarLook;
        const float tilt = 25f, low = 0.55f;
        var (across, slope) = PanelSize(w, d, tilt);
        int nz = Math.Max(2, (int)Mathf.Round(slope / 1.0f));
        // the cast pad under it all, a shade off the plain
        p.Box(new Vector3(w - 0.05f, 0.06f, d - 0.05f), new Vector3(0, 0.03f, 0), HullLook.Dull(s.Pad.Lerp(s.Sinter, 0.5f)));
        var table = SolarTable(p, 0, 0, across, slope, tilt, low, 2, nz, 0.1f, 0.13f, 0.09f, s.MarsCell, HullLook.Dull(s.Sinter.Darkened(0.2f)), HullLook.Dull(s.Sinter));
        // cast regolith supports: a sill under the low edge, two square piers under the high edge
        float u = slope / 2 - 0.3f;
        var sill = Under(table, 0, -u);
        p.Box(new Vector3(across * 0.86f, sill.Y, 0.32f), new Vector3(0, sill.Y / 2, sill.Z), HullLook.Dull(s.Sinter.Darkened(0.08f)));
        foreach (float x in new[] { -across / 2 + 0.3f, across / 2 - 0.3f })
        {
            var top = Under(table, x, u);
            p.Box(new Vector3(0.34f, top.Y, 0.34f), new Vector3(x, top.Y / 2, top.Z), HullLook.Dull(s.Sinter.Lightened(0.05f)));
        }
        // the junction box at the east end of the sill, its cable away north
        var jb = RegolithJunction(w, d);
        p.Box(new Vector3(0.14f, 0.2f, 0.12f), jb, s.Box);
        p.Box(new Vector3(0.03f, 0.03f, jb.Z + d / 2 - 0.05f), new Vector3(jb.X + 0.09f, 0.075f, (jb.Z - d / 2 + 0.05f) / 2), s.Cable);
    }

    private static void ArrayBlock(SolarParts p, float w, float d)
    {
        var s = ViewStyle.SolarLook;
        const float tilt = 25f, slope = 2.4f, low = 0.45f, module = 2.0f;
        float rise = slope * Mathf.Sin(Mathf.DegToRad(tilt)), run = slope * Mathf.Cos(Mathf.DegToRad(tilt));
        // the graded pad
        p.Box(new Vector3(w - 0.1f, 0.05f, d - 0.1f), new Vector3(0, 0.025f, 0), HullLook.Dull(s.Pad));
        const int rows = 6;
        float rowX0 = -w / 2 + 3.2f, rowX1 = w / 2 - 1.4f, runW = rowX1 - rowX0, cxRow = (rowX0 + rowX1) / 2;
        float pitch = (d - 1.2f) / rows;
        int modules = Math.Max(1, (int)(runW / (module + 0.08f)));
        float mw = runW / modules;
        var steel = ViewStyle.Shop.MarsSteel;
        for (int r = 0; r < rows; r++)
        {
            float zc = -d / 2 + 0.6f + pitch * (r + 0.4f);   // the row's plan centre, its walkway south of it
            // the modules: regolith glass in Mars-steel frames
            Transform3D table = default;
            for (int m = 0; m < modules; m++)
                table = SolarTable(p, rowX0 + mw * (m + 0.5f), zc, mw - 0.08f, slope, tilt, low, 2, 4, 0.05f, 0.07f, 0.05f, s.MarsCell, s.Backing, s.MarsFrame);
            // the table: piles in pairs (short south, tall north) every few metres, a rafter up the slope on each pair, two purlins along the row
            int bays = Math.Max(2, (int)(runW / 3.2f));
            for (int k = 0; k <= bays; k++)
            {
                float x = rowX0 + 0.2f + (runW - 0.4f) * k / bays;
                var south = Under(table, 0, -slope / 2 + 0.3f) with { X = x };
                var north = Under(table, 0, slope / 2 - 0.3f) with { X = x };
                p.Box(new Vector3(0.1f, south.Y, 0.1f), new Vector3(x, south.Y / 2, south.Z), steel);
                p.Box(new Vector3(0.1f, north.Y, 0.1f), new Vector3(x, north.Y / 2, north.Z), steel);
                p.Box(new Vector3(0.08f, 0.1f, slope - 0.2f), table * new Transform3D(Basis.Identity, new Vector3(x - table.Origin.X, -0.09f, 0)), steel);
            }
            foreach (float u in new[] { -slope / 2 + 0.3f, slope / 2 - 0.3f })
                p.Box(new Vector3(runW, 0.08f, 0.08f), table * new Transform3D(Basis.Identity, new Vector3(cxRow - table.Origin.X, -0.12f, -u)), steel);
            // the cleaning robot docked on the east end of the row, riding its top rail
            p.Box(new Vector3(0.5f, 0.22f, slope + 0.1f), table * new Transform3D(Basis.Identity, new Vector3(mw / 2 + 0.25f, 0.12f, 0)), s.Robot);
            p.Box(new Vector3(0.52f, 0.06f, 0.3f), table * new Transform3D(Basis.Identity, new Vector3(mw / 2 + 0.25f, 0.25f, -slope / 2 + 0.1f)), s.Box);
            // the grated walkway south of the row, for the crew and the cleaning runs
            float zWalk = zc + run / 2 + (pitch - run) / 2;
            p.Box(new Vector3(runW, 0.06f, Mathf.Max(0.6f, pitch - run - 0.5f)), new Vector3(cxRow, 0.08f, zWalk), s.Grate);
            // the row's cable tray: off the west end of the table, down to the ground and into the west aisle
            var drop = new Vector3(rowX0 - 0.3f, 0, zc);
            p.Box(new Vector3(0.12f, low + rise / 2, 0.12f), drop with { Y = (low + rise / 2) / 2 }, s.Tray);
            p.Box(new Vector3(0.6f, 0.1f, 0.15f), new Vector3(rowX0 - 0.6f, 0.06f, zc), s.Tray);
        }
        // the west aisle: the trunk tray along the rows' ends, a combiner box for each two rows, the inverter cabinet (with the LED) by the middle
        float aisleX = -w / 2 + 1.6f;
        p.Box(new Vector3(0.3f, 0.1f, d - 2f), new Vector3(aisleX + 0.6f, 0.06f, 0), s.Tray);
        for (int c = 0; c < rows / 2; c++)
        {
            float z = -d / 2 + 0.6f + pitch * (2 * c + 0.9f);
            p.Box(new Vector3(0.5f, 0.8f, 0.4f), new Vector3(aisleX + 0.6f, 0.45f, z), s.Box);
            p.Box(new Vector3(0.52f, 0.06f, 0.42f), new Vector3(aisleX + 0.6f, 0.86f, z), s.Cabinet);
        }
        p.Box(new Vector3(1.4f, 1.7f, 2.4f), new Vector3(aisleX - 0.4f, 0.85f, 0.6f), s.Cabinet);
        p.Box(new Vector3(1.44f, 0.12f, 2.44f), new Vector3(aisleX - 0.4f, 1.4f, 0.6f), ViewStyle.Kit.Brick);
        p.Box(new Vector3(1.0f, 0.15f, 1.6f), new Vector3(aisleX - 0.4f, 1.78f, 0.6f), ViewStyle.Kit.Steel);   // its radiator fins on the roof
    }

    private static Transform3D TableFrame(float cx, float cz, float slope, float tiltDeg, float lowY)
    {
        float tilt = Mathf.DegToRad(tiltDeg);
        return new Transform3D(Basis.FromEuler(new Vector3(tilt, 0, 0)), new Vector3(cx, lowY + slope / 2 * Mathf.Sin(tilt), cz));
    }

    private static Vector3 EarthJunction(float w, float d)
    {
        var (across, slope) = PanelSize(w, d, 25f);
        return Under(TableFrame(0, 0, slope, 25f, 0.5f), across / 2 - 0.18f, -(slope / 2 - 0.35f)) + new Vector3(0.08f, -0.25f, 0);
    }

    private static Vector3 RegolithJunction(float w, float d)
    {
        var (across, slope) = PanelSize(w, d, 25f);
        var sill = Under(TableFrame(0, 0, slope, 25f, 0.55f), 0, -(slope / 2 - 0.3f));
        return new Vector3(across / 2 - 0.1f, sill.Y + 0.1f, sill.Z + 0.22f);
    }

    private static Vector3 SolarLedAt(SolarForm form, float w, float d) => form switch
    {
        SolarForm.Earth => EarthJunction(w, d) + new Vector3(0, -0.06f, 0.085f),
        SolarForm.Regolith => RegolithJunction(w, d) + new Vector3(0, 0.05f, 0.07f),
        _ => new Vector3(-w / 2 + 1.2f, 1.2f, 1.82f),
    };

    private static ArrayMesh BakeSolarLed(SolarForm form, float w, float d, int state)
    {
        var c = ViewStyle.SolarLook.Led[state];
        float r = form is SolarForm.Earth or SolarForm.Regolith ? 0.045f : 0.09f;
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            (new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 8, Rings = 4 }, new Transform3D(Basis.Identity, SolarLedAt(form, w, d)), c),
        };
        return MeshMerge.Build(parts);
    }
}
