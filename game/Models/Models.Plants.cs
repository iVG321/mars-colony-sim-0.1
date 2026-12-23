using Godot;

namespace MarsColony.View.Models;

/// <summary>The big plants out in the open (the model pass, 12-23): water works, air plant, oxygen works, gas works, protein plant, food works. They keep the old
/// models' plans and take the paintings' pieces (docs/art-target: water_recovery.png, sabatier.png, oxygen_plant.png): a slab floor, bolted sheds, columns with
/// caged ladders and railed decks, strapped vessels on saddles.</summary>
public static partial class Models
{
    private sealed partial class KitParts
    {
        /// <summary>A floor of fired slabs in a steel edge, hazard plates at its front corners. Gives back its height.</summary>
        public float Slabs(float w, float d)
        {
            const float top = 0.16f;
            Box(w - 0.1f, top - 0.02f, d - 0.1f, 0, (top - 0.02f) / 2, 0, ViewStyle.HullFrame);
            int nx = Math.Max(3, (int)(w / 1.15f)), nz = Math.Max(3, (int)(d / 1.15f)); float sx = (w - 0.3f) / nx, sz = (d - 0.3f) / nz;
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) Box(sx - 0.03f, 0.05f, sz - 0.03f, (i - (nx - 1) / 2f) * sx, top - 0.025f, (j - (nz - 1) / 2f) * sz, SinterSlab.Darkened(0.05f * ((i * 3 + j * 5) % 4)));
            foreach (float e in Sides) Hazard(1.0f, 0.11f, new Vector3(e * (w / 2 - 0.65f), 0.075f, d / 2 - 0.045f));
            return top;
        }

        /// <summary>A bolted shed or tower: a dark foot, white sheets with cut corners and brow, the category's stripe, orange clips. Gives back a way to its walls:
        /// which way the wall looks, and how far along it.</summary>
        public Func<float, float, Wall> Shed(float x, float z, float y, float w, float d, float h, float brow = 0.22f, int rings = 0)
        {
            Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand;
            float hw = w / 2, hd = d / 2, knee = h - brow; const float cut = 0.20f;
            var to = new Transform3D(Basis.Identity, new Vector3(x, y, z));
            Mesh(CutBox((hw + 0.05f, hd + 0.05f, cut, 0f), (hw + 0.05f, hd + 0.05f, cut, 0.16f), (hw, hd, cut, 0.20f)), to, f);
            Mesh(CutBox((hw, hd, cut, 0.16f), (hw, hd, cut, knee), (hw - brow, hd - brow, cut * 0.8f, h)), to, white);
            Mesh(CutBox((hw + 0.018f, hd + 0.018f, cut, knee - 0.26f), (hw + 0.018f, hd + 0.018f, cut, knee - 0.12f), (hw - 0.02f, hd - 0.02f, cut, knee - 0.10f)), to, Accent);
            Mesh(CutBox((hw + 0.022f, hd + 0.022f, cut, knee - 0.05f), (hw + 0.022f, hd + 0.022f, cut, knee + 0.01f), (hw - 0.03f, hd - 0.03f, cut, knee + 0.03f)), to, white.Darkened(0.35f));
            for (int i = 1; i <= rings; i++) { float up = 0.2f + (knee - 0.45f) * i / (rings + 1); Mesh(CutBox((hw + 0.035f, hd + 0.035f, cut, up - 0.045f), (hw + 0.035f, hd + 0.035f, cut, up + 0.045f), (hw - 0.02f, hd - 0.02f, cut, up + 0.05f)), to, f); }
            foreach (float a in Sides)
                foreach (float b in Sides)
                {
                    float yaw = Mathf.RadToDeg(Mathf.Atan2(a, b)); Vector3 o = Radial(yaw), at = new(x + a * (hw - cut / 2), y, z + b * (hd - cut / 2));
                    Turned(cut * 1.1f, 0.40f, 0.09f, at + o * 0.02f + Vector3.Up * 0.34f, yaw, white.Darkened(0.14f)); Turned(cut * 0.8f, 0.15f, 0.12f, at + o * 0.02f + Vector3.Up * 0.27f, yaw, clip);
                    Turned(cut * 0.8f, 0.24f, 0.07f, at + o * 0.02f + Vector3.Up * (knee - 0.45f), yaw, clip); Box(0.10f, 0.12f, 0.10f, x + a * (hw - brow - 0.12f), y + h + 0.05f, z + b * (hd - brow - 0.12f), f);
                }
            Wall On(float yaw, float shift) => new(this, yaw, Mathf.Abs(Mathf.Sin(Mathf.DegToRad(yaw))) > 0.5f ? hw : hd, new Vector3(x, y, z) + Radial(yaw + 90) * shift);
            for (int i = 0; i < 4; i++)   // the sheets' standing seams
            {
                float len = (i % 2 == 0 ? w : d) - 2 * cut; int n = Math.Max(1, (int)(len / 1.05f)); var wall = On(i * 90, 0);
                for (int k = 0; k <= n; k++) wall.Box(0.055f, knee - 0.55f, 0.04f, len * (k / (float)n - 0.5f) * 0.985f, 0.2f + (knee - 0.55f) / 2, 0.0f, white.Darkened(0.16f));
            }
            return On;
        }

        /// <summary>A standing column or tank: a bolted skirt, flanges with clips, the band, a manway, a caged ladder on the side it is turned to, and a railed deck
        /// where one is asked for (0: none).</summary>
        public void Column(float x, float z, float y, float r, float h, Color band, float ladderYaw, float deckAt = 0, Color? hull = null, float manYaw = 20)
        {
            Color white = hull ?? ViewStyle.HullWhite, f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, clip = ViewStyle.HullBand, rail = ViewStyle.Shop.Crane;
            Vector3 c = new(x, y, z);
            Cyl(r * 1.16f, 0.07f, x, y + 0.035f, z, steel, seg: 28); Cyl(r * 1.05f, 0.34f, x, y + 0.2f, z, f, seg: 28);
            for (int i = 0; i < 8; i++) Turned(0.07f, 0.24f, 0.10f, c + Radial(i * 45 + 22) * r * 1.08f + Vector3.Up * 0.16f, i * 45 + 22, f);
            Cyl(r, h, x, y + 0.36f + h / 2, z, white, seg: 32);
            Mesh(TankBall, new Transform3D(Basis.FromScale(new Vector3(r, r * 0.6f, r)), c + Vector3.Up * (0.36f + h)), white);
            float foot = y + 0.36f, top = foot + h; int joints = Math.Max(2, (int)(h / 1.15f));
            for (int i = 0; i <= joints; i++)
            {
                float up = foot + 0.05f + (h - 0.06f) * i / joints;
                Cyl(r + 0.035f, 0.06f, x, up, z, f, seg: 32);
                for (int k = 0; k < 4; k++) Turned(0.11f, 0.13f, 0.06f, new Vector3(x, up, z) + Radial(ladderYaw + 45 + k * 90) * (r + 0.03f), ladderYaw + 45 + k * 90, clip);
            }
            float mark = foot + h * (joints - 0.5f) / joints; Cyl(r + 0.012f, Mathf.Min(0.26f, h * 0.10f), x, mark, z, band, seg: 32);
            // the crown: a collar, a nozzle, two small valves
            Cyl(r * 0.36f, 0.07f, x, top + r * 0.58f, z, f, seg: 18); Cyl(r * 0.28f, 0.12f, x, top + r * 0.60f + 0.06f, z, white, seg: 18); Cyl(r * 0.13f, 0.20f, x, top + r * 0.60f + 0.18f, z, steel, seg: 12);
            foreach (float s in Sides) { Vector3 v = c + Radial(ladderYaw + s * 60) * r * 0.58f; Cyl(0.035f, 0.22f, v.X, top + r * 0.52f, v.Z, steel, seg: 8); Cyl(0.06f, 0.03f, v.X, top + r * 0.52f + 0.12f, v.Z, clip, seg: 10); }
            // the manway
            var man = new Wall(this, manYaw, r, c); float mr = Mathf.Min(0.26f, r * 0.36f), my = 0.36f + h * 0.5f / joints + 0.05f;
            man.Disc(mr, 0.12f, 0, my, 0.02f, f, 18); man.Disc(mr * 0.8f, 0.16f, 0, my, 0.03f, white.Darkened(0.06f), 18); man.Box(mr * 1.1f, 0.04f, 0.04f, 0, my, 0.125f, f);
            // the ladder, its hoops above head height
            var side = new Wall(this, ladderYaw, r + 0.14f, c); float climb = deckAt > 0 ? deckAt + 0.5f : h + 0.36f;
            foreach (float s in Sides) side.Box(0.035f, climb, 0.035f, s * 0.17f, climb / 2, 0, rail);
            for (float up = 0.25f; up < climb; up += 0.27f) side.Box(0.33f, 0.025f, 0.025f, 0, up, 0, steel);
            for (float up = 1.5f; up < climb - 0.1f; up += 0.55f) { foreach (float s in Sides) side.Box(0.025f, 0.04f, 0.30f, s * 0.21f, up, 0.15f, rail); side.Box(0.44f, 0.04f, 0.025f, 0, up, 0.30f, rail); }
            for (float up = 0.6f; up < climb; up += 0.9f) side.Box(0.34f, 0.04f, 0.15f, 0, up, -0.07f, f);
            if (climb > 2.2f) side.Box(0.03f, climb - 1.5f, 0.02f, 0, 1.5f + (climb - 1.5f) / 2, 0.31f, rail);
            if (deckAt <= 0) return;
            float dr = r + 0.46f; const int posts = 14;
            Cyl(dr, 0.05f, x, y + deckAt, z, steel.Darkened(0.3f), seg: 28); Cyl(dr + 0.02f, 0.09f, x, y + deckAt - 0.05f, z, f, seg: 28);
            for (int i = 0; i < posts; i++)
            {
                float a = i * 360f / posts, b = a + 360f / posts; Vector3 pa = c + Radial(a) * (dr - 0.03f) + Vector3.Up * deckAt, pb = c + Radial(b) * (dr - 0.03f) + Vector3.Up * deckAt;
                Beam(pa, pa + Vector3.Up * 0.62f, 0.035f, rail); Beam(pa + Vector3.Up * 0.62f, pb + Vector3.Up * 0.62f, 0.04f, rail); Beam(pa + Vector3.Up * 0.34f, pb + Vector3.Up * 0.34f, 0.025f, rail);
                if (i % 2 == 0) Beam(c + Radial(a) * r + Vector3.Up * (deckAt - 0.5f), pa - Vector3.Up * 0.05f, 0.05f, f);
            }
        }

        /// <summary>A lying vessel on saddles (docs/art-target/sabatier.png), its length along x: dished ends with a bolted hatch, straps with clips, a band, a coil
        /// wound round its middle where one is asked for. y is its axis, foot what its saddles stand on.</summary>
        public void Vessel(float len, float r, float x, float y, float z, float foot, Color band, bool coil = false, Color? hull = null)
        {
            Color white = hull ?? ViewStyle.HullWhite, f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, clip = ViewStyle.HullBand; Vector3 lie = new(0, 0, 90);
            Cyl(r, len, x, y, z, white, lie, seg: 28);
            foreach (float s in Sides)
            {
                float e = x + s * len / 2; Mesh(TankBall, new Transform3D(Basis.FromScale(new Vector3(r * 0.42f, r * 0.985f, r * 0.985f)), new Vector3(e, y, z)), white);
                Cyl(r * 1.05f, 0.09f, e, y, z, f, lie, seg: 28); Cyl(r * 0.44f, 0.08f, e + s * r * 0.38f, y, z, f, lie, seg: 18); Cyl(r * 0.36f, 0.12f, e + s * r * 0.40f, y, z, white.Darkened(0.08f), lie, seg: 18);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.Pi / 4 + 0.2f; Box(0.06f, 0.06f, 0.06f, e + s * 0.06f, y + Mathf.Sin(a) * r * 0.98f, z + Mathf.Cos(a) * r * 0.98f, clip); }
                float sx = x + s * len * 0.32f;   // the saddle and its strap
                Box(0.16f, y - foot - r * 0.45f, r * 1.5f, sx, foot + (y - foot - r * 0.45f) / 2, z, f); Box(0.30f, 0.05f, r * 1.8f, sx, foot + 0.025f, z, steel); Cyl(r + 0.02f, 0.09f, sx, y, z, f, lie, seg: 28);
                foreach (float t in Sides) Box(0.11f, 0.13f, 0.07f, sx, y + 0.05f, z + t * (r + 0.02f), clip);
            }
            if (coil) for (int i = 0, n = (int)(len * 0.42f / 0.085f); i < n; i++) Cyl(r + 0.045f, 0.05f, x + (i - (n - 1) / 2f) * 0.085f, y, z, steel.Darkened(i % 2 * 0.15f), lie, seg: 28);
            else for (int i = -1; i <= 1; i += 2) Cyl(r + 0.008f, 0.03f, x + i * len * 0.12f, y, z, white.Darkened(0.3f), lie, seg: 28);
            Cyl(r + 0.014f, Mathf.Min(0.2f, len * 0.09f), x + len * 0.42f, y, z, band, lie, seg: 28);
            // the line along its back on standoffs
            Pipe(0.035f, steel, new Vector3(x - len * 0.42f, y + r * 0.9f, z), new Vector3(x - len * 0.42f, y + r + 0.14f, z), new Vector3(x + len * 0.42f, y + r + 0.14f, z), new Vector3(x + len * 0.42f, y + r * 0.9f, z));
            Cyl(r * 0.24f, 0.12f, x - len * 0.2f, y + r + 0.02f, z, f, seg: 14); Cyl(r * 0.18f, 0.16f, x - len * 0.2f, y + r + 0.04f, z, white, seg: 14);
        }

        /// <summary>An intake fan in a wall that looks south (docs/art-target/oxygen_plant.png): a deep ring, dark mouth, blades that turn while the plant runs, a guard.</summary>
        public void BigFan(float x, float y, float z, float r)
        {
            Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel; Vector3 face = new(90, 0, 0);
            Cyl(r * 1.16f, 0.16f, x, y, z + 0.05f, f, face, seg: 32); Cyl(r * 1.02f, 0.02f, x, y, z + 0.135f, WorksBlack, face, seg: 32);
            foreach (float a in Sides) foreach (float b in Sides) Box(0.16f, 0.16f, 0.06f, x + a * r * 1.0f, y + b * r * 1.0f, z + 0.03f, ViewStyle.HullBand);
            Vector3 hub = new(x, y, z + 0.17f);
            Moving("fan", hub, () =>
            {
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.Tau / 9; Vector3 o = new(Mathf.Sin(a), Mathf.Cos(a), 0);
                Mesh(new BoxMesh { Size = new Vector3(r * 0.34f, r * 0.78f, 0.02f) }, new Transform3D(new Basis(Vector3.Back, -a) * new Basis(Vector3.Up, 0.45f), o * r * 0.55f), steel.Darkened(0.12f));
            }
            Cyl(r * 0.20f, 0.08f, 0, 0, 0.02f, f, face, seg: 16);
            });
            for (int i = 1; i <= 3; i++)   // the guard: rings of short bars, four spokes
                for (int k = 0; k < 20; k++)
                {
                    float a = k * Mathf.Tau / 20, q = r * i / 3.05f; Box(q * Mathf.Tau / 20 * 1.05f, 0.022f, 0.022f, x + Mathf.Sin(a) * q, y + Mathf.Cos(a) * q, z + 0.29f, f, new Vector3(0, 0, -Mathf.RadToDeg(a)));
                }
            for (int k = 0; k < 4; k++) Box(0.03f, r * 2.1f, 0.03f, x, y, z + 0.28f, f, new Vector3(0, 0, k * 45));
            for (int k = 0; k < 8; k++) { float a = k * Mathf.Tau / 8; Box(0.05f, 0.05f, 0.18f, x + Mathf.Sin(a) * r * 1.07f, y + Mathf.Cos(a) * r * 1.07f, z + 0.20f, f); }
        }

        /// <summary>A rack of upright filter flasks along x in its frame, one header over them.</summary>
        public void FlaskRow(int n, float x0, float step, float z, float y, float r, float h, Color band)
        {
            Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, steel = ViewStyle.Kit.Steel; float len = (n - 1) * step, cx = x0 + len / 2;
            Box(len + 2 * r + 0.24f, 0.09f, 2 * r + 0.24f, cx, y + 0.045f, z, f);
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * step; Cyl(r * 1.05f, 0.12f, x, y + 0.14f, z, f, seg: 18); Cyl(r, h, x, y + 0.14f + h / 2, z, white, seg: 22);
                Mesh(TankBall, new Transform3D(Basis.FromScale(new Vector3(r, r * 0.7f, r)), new Vector3(x, y + 0.14f + h, z)), white);
                Cyl(r + 0.012f, 0.13f, x, y + 0.14f + h * 0.74f, z, band, seg: 22); foreach (float t in new[] { 0.28f, 0.58f }) Cyl(r + 0.018f, 0.045f, x, y + 0.14f + h * t, z, f, seg: 22);
                Cyl(0.045f, 0.22f, x, y + 0.2f + h + r * 0.7f, z, steel, seg: 8); Cyl(0.075f, 0.03f, x, y + 0.22f + h + r * 0.7f, z, ViewStyle.HullBand, seg: 10); Box(0.12f, 0.10f, 0.03f, x, y + 0.14f + h * 0.43f, z + r + 0.01f, ViewStyle.HullBand);
            }
            float up = y + 0.32f + h + r * 0.7f;
            Pipe(0.05f, steel, new Vector3(x0 - r - 0.06f, y + 0.3f, z), new Vector3(x0 - r - 0.06f, up, z), new Vector3(x0 + len + r + 0.06f, up, z), new Vector3(x0 + len + r + 0.06f, y + 0.3f, z));
            foreach (float t in new[] { 0.28f, 0.58f }) Box(len + 2 * r + 0.1f, 0.05f, 0.04f, cx, y + 0.14f + h * t, z - r - 0.02f, f);
        }
    }

    /// <summary>The water works (docs/art-target/water_recovery.png): the shed with two stills on its roof, a rack of filter flasks along the front, the blue coil
    /// that turns steam back to water, the clean tank.</summary>
    private static void WaterWorks(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, blue = WaterBlue, clip = ViewStyle.HullBand;
        float y = p.Slabs(w, d), sw = w * 0.5f, sd = d * 0.54f, sx = -w / 2 + 0.35f + sw / 2, sz = -d / 2 + 0.35f + sd / 2; const float high = 2.15f;
        var wall = p.Shed(sx, sz, y, sw, sd, high);
        p.RollerDoor(wall(0, -sw * 0.22f), 1.05f, 1.45f); var south = wall(0, sw * 0.24f); south.Glass(1.0f, 0.42f, 0, 1.28f); south.Grille(0.9f, 0.34f, 0, 0.62f);
        foreach (float s in Sides) wall(270, s * 0.6f).Glass(0.6f, 0.42f, 0, 1.28f); wall(180, 0).Grille(1.4f, 0.5f, 0, 1.0f);
        foreach (float s in Sides) p.Vessel(1.35f, 0.40f, sx + s * sw * 0.235f, y + high + 0.62f, sz - 0.25f, y + high, blue, coil: s > 0);
        p.AirUnit(sx + sw * 0.32f, y + high, sz + sd * 0.27f, 0.6f); p.Skylight(sx - sw * 0.05f, y + high, sz + sd * 0.27f, 0.9f, 0.5f); p.Cowl(sx - sw * 0.38f, y + high, sz + sd * 0.27f, 0.09f, 0.6f); p.Vent(sx - sw * 0.38f, y + high + 0.75f, sz + sd * 0.27f, 0.09f);
        // the filter flasks
        p.FlaskRow(5, -w / 2 + 0.75f, 0.68f, d / 2 - 0.58f, y, 0.23f, 1.15f, blue);
        // the condenser: a coil in its frame, cold blue tubes, headers either end
        float cx = w / 2 - 2.75f, cz = -d / 2 + 1.05f, cw = 1.25f, cd = 1.0f, ch = 1.75f;
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.09f, ch + 0.2f, 0.09f, cx + a * cw / 2, y + (ch + 0.2f) / 2, cz + b * cd / 2, f);
        foreach (float up in new[] { 0.16f, ch + 0.15f }) { foreach (float b in Sides) p.Box(cw, 0.09f, 0.09f, cx, y + up, cz + b * cd / 2, f); foreach (float a in Sides) p.Box(0.09f, 0.09f, cd, cx + a * cw / 2, y + up, cz, f); }
        for (int i = 0; i < 9; i++)
        {
            float up = y + 0.34f + i * 0.17f;
            foreach (float b in Sides) p.Cyl(0.055f, cw - 0.22f, cx, up, cz + b * (cd / 2 - 0.12f), blue.Darkened(i % 2 * 0.12f), new Vector3(0, 0, 90), seg: 10); foreach (float a in Sides) p.Cyl(0.055f, cd - 0.24f, cx + a * (cw / 2 - 0.11f), up, cz, blue.Darkened(i % 2 * 0.12f), new Vector3(90, 0, 0), seg: 10);
        }
        foreach (float a in Sides) p.Box(0.05f, ch - 0.1f, 0.10f, cx + a * cw * 0.2f, y + ch / 2 + 0.1f, cz + cd / 2 - 0.04f, steel); foreach (float a in Sides) p.Box(0.12f, 0.14f, 0.12f, cx + a * cw / 2, y + 0.9f, cz + cd / 2, clip);
        // the clean tank, a radiator behind it
        float tx = w / 2 - 1.1f, tz = d / 2 - 1.15f; p.Column(tx, tz, y, 0.78f, 2.2f, blue, 90, manYaw: -30); p.Radiator(new Vector3(w / 2 - 0.95f, y, -d / 2 + 0.6f), 0, 1.4f, 1.3f);
        // the lines: shed to coil, coil to tank, flasks to tank
        p.Pipe(0.065f, steel, new Vector3(sx + sw * 0.40f, y + high + 0.62f, sz - 0.25f), new Vector3(cx, y + high + 0.62f, sz - 0.25f), new Vector3(cx, y + ch + 0.1f, cz));
        p.Pipe(0.055f, blue, new Vector3(cx + cw / 2, y + 0.42f, cz + 0.2f), new Vector3(tx - 0.3f, y + 0.42f, cz + 0.2f), new Vector3(tx - 0.3f, y + 0.42f, tz - 0.6f));
        p.Pipe(0.05f, steel, new Vector3(-w / 2 + 0.75f + 4 * 0.68f + 0.3f, y + 0.5f, d / 2 - 0.58f), new Vector3(tx - 0.7f, y + 0.5f, d / 2 - 0.58f)); p.Cyl(0.09f, 0.03f, tx - 1.25f, y + 0.60f, d / 2 - 0.58f, clip, seg: 12);
        p.LightMast(-w / 2 + 0.24f, d / 2 - 0.22f, 2.9f, 0, 0);
    }

    /// <summary>The air plant: the blower house with its big fan, two absorbers and the taller stripper with caged ladders and decks, the exchanger pack between them,
    /// the amine vessel, the vent.</summary>
    private static void AirPlant(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, clip = ViewStyle.HullBand, white = ViewStyle.HullWhite, hot = ViewStyle.AirLook.Brick;
        float y = p.Slabs(w, d), sw = w * 0.40f, sd = d * 0.74f, sx = -w / 2 + 0.72f + sw / 2; const float sz = -0.1f, high = 2.35f; float front = sz + sd / 2;
        var wall = p.Shed(sx, sz, y, sw, sd, high);
        p.BigFan(sx - 0.45f, y + 1.12f, front, 0.72f); wall(0, sw * 0.31f).Glass(0.55f, 0.42f, 0, 1.42f); wall(0, sw * 0.31f).Grille(0.6f, 0.42f, 0, 0.66f);
        foreach (float s in new[] { -1f, 0, 1f }) p.AirUnit(sx, y + high, sz + s * sd * 0.29f, 0.95f);
        foreach (float s in Sides) p.Cyl(0.05f, 0.5f, sx + sw * 0.36f, y + high + 0.25f, sz + s * 0.7f, steel, seg: 8);
        // the ducts that carry the base's air, out of the west wall and down
        foreach (float s in Sides)
        {
            float z = sz + s * sd * 0.24f, dx = -w / 2 + 0.38f;
            p.Box(0.52f, 0.52f, 0.52f, dx + 0.12f, y + 1.55f, z, white.Darkened(0.05f)); p.Box(0.46f, 1.5f, 0.50f, dx, y + 0.78f, z, white.Darkened(0.05f)); for (int i = 0; i < 4; i++) p.Box(0.52f, 0.06f, 0.56f, dx, y + 0.12f + i * 0.42f, z, f);
            p.Box(0.03f, 0.2f, 0.2f, dx - 0.24f, y + 0.98f, z, clip);
        }
        // the columns
        float r = 0.56f, x1 = w / 2 - r - 0.62f, x0 = x1 - 2 * r - 0.62f, back = -d / 2 + r + 0.72f, sz2 = d / 2 - r - 0.75f; const float tall = 3.9f, deck = 2.95f;
        p.Column(x0, back, y, r, tall, p.Accent, 180, deck, manYaw: 0); p.Column(x1, back, y, r, tall, p.Accent, 90, deck, manYaw: 0);
        p.Column(x1 - 0.05f, sz2, y, r * 0.86f, 4.6f, hot, 90, 3.7f, white.Darkened(0.05f));
        p.Box(0.5f, 0.06f, 0.6f, (x0 + x1) / 2, y + deck, back, steel.Darkened(0.3f));
        // over the stripper its condenser drum and the vent that lets the waste out
        float cy = y + 0.36f + 4.6f + 0.9f; p.Vessel(1.0f, 0.26f, x1 - 0.05f, cy, sz2, cy - 0.42f, hot);
        p.Cowl(x1 - 0.62f, cy + 0.15f, sz2, 0.075f, 0.7f); p.Vent(x1 - 0.62f, cy + 1.0f, sz2, 0.09f);
        // the reboiler at its foot, a line of heat in it
        float bx = x1 - 1.15f; p.Case(0.72f, 0.72f, 0.62f, bx, y, sz2, white.Darkened(0.1f), 0.06f); p.LampBox(0.42f, 0.06f, 0.02f, bx, y + 0.42f, sz2 + 0.315f, ViewStyle.AirLook.HotGlow); p.Pipe(0.06f, steel, new Vector3(bx, y + 0.7f, sz2), new Vector3(bx, y + 0.95f, sz2), new Vector3(x1 - 0.4f, y + 0.95f, sz2));
        // the exchanger: a pack of plates between two thick ends, tie rods, four lines
        float ex = (x0 + x1) / 2 - 0.25f, ez = 0.12f;
        for (int i = 0; i < 12; i++) p.Box(0.055f, 0.86f, 0.56f, ex - 0.48f + i * 0.087f, y + 0.62f, ez, i % 2 == 0 ? steel : steel.Darkened(0.28f));
        foreach (float s in Sides) { p.Box(0.09f, 1.08f, 0.70f, ex + s * 0.60f, y + 0.60f, ez, p.Accent.Darkened(0.2f)); p.Box(0.24f, 0.08f, 0.8f, ex + s * 0.60f, y + 0.04f, ez, f); foreach (float t in Sides) p.Cyl(0.028f, 1.4f, ex, y + 0.62f + s * 0.38f, ez + t * 0.31f, f, new Vector3(0, 0, 90), seg: 8); }
        p.Pipe(0.055f, steel, new Vector3(ex - 0.62f, y + 0.9f, ez), new Vector3(x0 - 0.1f, y + 0.9f, ez), new Vector3(x0 - 0.1f, y + 0.9f, back + r)); p.Pipe(0.055f, hot, new Vector3(ex + 0.62f, y + 0.9f, ez), new Vector3(x1, y + 0.9f, ez), new Vector3(x1, y + 0.9f, sz2 - 0.45f)); p.Pipe(0.055f, steel, new Vector3(ex + 0.62f, y + 0.4f, ez), new Vector3(x1 + 0.1f, y + 0.4f, ez), new Vector3(x1 + 0.1f, y + 0.4f, back + r));
        // the air headers, from the house to both absorbers
        p.Pipe(0.13f, white.Darkened(0.06f), new Vector3(sx + sw / 2, y + 1.75f, back + 0.15f), new Vector3(x0 - r + 0.05f, y + 1.75f, back + 0.15f)); p.Pipe(0.10f, white.Darkened(0.06f), new Vector3(x0 + r - 0.05f, y + 1.75f, back), new Vector3(x1 - r + 0.05f, y + 1.75f, back));
        // the amine, lying along the front
        p.Vessel(1.35f, 0.36f, sx + sw / 2 + 1.05f, y + 0.62f, d / 2 - 0.62f, y, p.Accent);
        p.LightMast(-w / 2 + 0.24f, d / 2 - 0.24f, 3.3f, 0, 0);
    }

    /// <summary>The oxygen works (docs/art-target/oxygen_plant.png, many times over): the cell hall with two rows of foil hot boxes glowing on its roof, the intake
    /// house with its big fan and filter tower, two oxygen balls, the radiators.</summary>
    private static void OxygenWorks(KitParts p, float w, float d, float h)
    {
        var a = ViewStyle.AirLook; Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float y = p.Slabs(w, d), sw = w * 0.60f, sd = d * 0.50f, sx = -w / 2 + 0.4f + sw / 2, sz = -d / 2 + 0.4f + sd / 2; const float high = 1.95f; float roof = y + high;
        var wall = p.Shed(sx, sz, y, sw, sd, high);
        for (int i = 0; i < 3; i++) wall(0, -sw * 0.02f + i * sw * 0.2f).Glass(0.85f, 0.36f, 0, 1.18f); for (int i = 0; i < 3; i++) wall(0, -sw * 0.02f + i * sw * 0.2f).Grille(0.8f, 0.30f, 0, 0.58f);
        wall(270, 0).Grille(1.5f, 0.6f, 0, 0.9f); wall(180, 0).Bars(2.2f, 0.16f, 0, 0.4f, 0.03f); foreach (float s in Sides) wall(180, s * sw * 0.3f).Grille(1.1f, 0.5f, 0, 1.0f);
        // the hot boxes: foil over each stack, dark straps, a slit where it glows, the exhaust collar
        const int n = 5;
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < n; i++)
            {
                float x = sx + (i - (n - 1) / 2f) * (sw - 1.5f) / (n - 1), z = sz + (row - 0.5f) * sd * 0.44f, bd = sd * 0.30f;
                p.Box(0.92f, 0.10f, bd + 0.14f, x, roof + 0.05f, z, f); p.Box(0.76f, 0.52f, bd, x, roof + 0.36f, z, a.Gold); p.Box(0.80f, 0.07f, bd + 0.04f, x, roof + 0.62f, z, white);
                foreach (float s in Sides) { p.Box(0.05f, 0.54f, bd + 0.03f, x + s * 0.24f, roof + 0.36f, z, a.GoldDark); p.Box(0.09f, 0.10f, 0.03f, x + s * 0.24f, roof + 0.50f, z + bd / 2 + 0.02f, clip); }
                p.LampBox(0.34f, 0.05f, 0.02f, x, roof + 0.34f, z + bd / 2 + 0.012f, a.HotGlow); p.Cyl(0.17f, 0.10f, x, roof + 0.70f, z, f, seg: 16);
                p.Lamps.Add((new CylinderMesh { TopRadius = 0.075f, BottomRadius = 0.075f, Height = 0.26f, RadialSegments = 10, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(x, roof + 0.86f, z)), a.HotGlow));
                foreach (float s in Sides) { p.Cyl(0.015f, 0.30f, x + s * 0.11f, roof + 0.87f, z, f, seg: 6); p.Cyl(0.015f, 0.30f, x, roof + 0.87f, z + s * 0.11f, f, seg: 6); } p.Cyl(0.13f, 0.05f, x, roof + 1.03f, z, f, seg: 16);
                p.Pipe(0.035f, steel, new Vector3(x + 0.2f, roof + 0.3f, z), new Vector3(x + 0.2f, roof + 0.3f, sz));
            }
        p.Pipe(0.09f, steel, new Vector3(sx - sw / 2 + 0.45f, roof + 0.3f, sz), new Vector3(sx + sw / 2 + 0.25f, roof + 0.3f, sz), new Vector3(sx + sw / 2 + 0.25f, y + 0.55f, sz));
        // the carbon monoxide stack
        float cx = sx - sw / 2 + 0.42f, cz = sz - sd / 2 + 0.42f; p.Cyl(0.13f, 3.1f, cx, roof + 1.55f, cz, steel, seg: 16); for (int i = 0; i < 3; i++) p.Cyl(0.16f, 0.06f, cx, roof + 0.5f + i, cz, f, seg: 16); p.Cyl(0.14f, 0.24f, cx, roof + 2.75f, cz, a.CoBand, seg: 16);
        p.Cyl(0.24f, 0.10f, cx, roof + 3.15f, cz, f, topR: 0.1f, seg: 16); p.Vent(cx, roof + 3.3f, cz, 0.14f); foreach (float s in Sides) p.Beam(new Vector3(cx, roof + 2.2f, cz), new Vector3(cx + 0.9f, roof, cz + (s > 0 ? 0.6f : 0.05f)), 0.025f, f);
        // the intake house, its fan, the filter tower out of its roof
        float ix = -w / 2 + 1.55f, iz = d / 2 - 1.32f, iw = 2.3f, id = 1.65f; var house = p.Shed(ix, iz, y, iw, id, 1.75f);
        p.BigFan(ix + 0.35f, y + 0.84f, iz + id / 2, 0.55f); house(270, 0).Grille(0.9f, 0.5f, 0, 0.8f);
        float tx = ix - 0.52f, tall = 2.2f; var tower = p.Shed(tx, iz - 0.1f, y + 1.72f, 0.86f, 0.86f, tall, 0.12f, rings: 1); foreach (float yaw in new[] { 0f, 90, 180, 270 }) { tower(yaw, 0).Grille(0.52f, 0.44f, 0, 0.55f); tower(yaw, 0).Grille(0.52f, 0.44f, 0, 1.2f); }
        p.Box(1.12f, 0.07f, 1.12f, tx, y + 1.72f + tall + 0.26f, iz - 0.1f, white); foreach (float s in Sides) foreach (float t in Sides) p.Box(0.06f, 0.26f, 0.06f, tx + s * 0.34f, y + 1.72f + tall + 0.12f, iz - 0.1f + t * 0.34f, f);
        p.Pipe(0.11f, white.Darkened(0.06f), new Vector3(ix + 0.75f, y + 1.7f, iz - 0.35f), new Vector3(ix + 0.75f, y + 2.0f, iz - 0.35f), new Vector3(ix + 0.75f, y + 2.0f, sz + sd / 2 - 0.3f), new Vector3(ix + 0.75f, roof - 0.05f, sz + sd / 2 - 0.3f));
        // the oxygen, in two balls; the radiators along the front
        float r = 1.02f, bx = w / 2 - r * 1.3f - 0.25f, mid = y + r + 0.95f;
        foreach (float s in Sides) { float z = s * (r + 0.42f) - 0.35f; p.BallTank(r, bx, mid, z, y, a.OxygenBand); p.Pipe(0.06f, steel, new Vector3(bx, mid - r + 0.05f, z), new Vector3(bx, y + 0.42f, z), new Vector3(sx + sw / 2 + 0.25f, y + 0.42f, z), new Vector3(sx + sw / 2 + 0.25f, y + 0.42f, sz)); }
        for (int i = 0; i < 2; i++) p.Radiator(new Vector3(-w / 2 + 4.25f + i * 2.25f, y, d / 2 - 0.55f), 0, 2.0f, 1.15f);
        p.AirUnit(-w / 2 + 3.5f, y, d / 2 - 1.65f, 0.7f); p.LightMast(-w / 2 + 0.24f, d / 2 - 0.2f, 3.4f, 0, 0);
    }

    /// <summary>The gas works: the intake tower and its louvres, two strapped compressor trains, the tall cold box with its cold heads, the membrane rack, a ball each
    /// of nitrogen and argon, the vent.</summary>
    private static void GasWorks(KitParts p, float w, float d, float h)
    {
        var a = ViewStyle.AirLook; Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float y = p.Slabs(w, d);
        // the intake tower
        float tx = -w / 2 + 1.0f, tz = -d / 2 + 1.0f, tw = 1.2f; const float tall = 5.0f; var tower = p.Shed(tx, tz, y, tw, tw, tall, 0.14f, rings: 4);
        foreach (float yaw in new[] { 0f, 90, 180, 270 }) for (int i = 1; i < 5; i++) tower(yaw, 0).Grille(0.80f, 0.58f, 0, 0.12f + i * 0.92f);
        float top = y + tall; foreach (float s in Sides) foreach (float t in Sides) p.Box(0.08f, 0.34f, 0.08f, tx + s * 0.45f, top + 0.12f, tz + t * 0.45f, f);
        p.Mesh(CutBox((0.80f, 0.80f, 0.2f, 0), (0.80f, 0.80f, 0.2f, 0.10f), (0.5f, 0.5f, 0.15f, 0.26f)), new Transform3D(Basis.Identity, new Vector3(tx, top + 0.26f, tz)), white); p.Mesh(CutBox((0.82f, 0.82f, 0.2f, 0), (0.82f, 0.82f, 0.2f, 0.05f)), new Transform3D(Basis.Identity, new Vector3(tx, top + 0.24f, tz)), p.Accent);
        p.Cyl(0.03f, 0.9f, tx + 0.3f, top + 0.9f, tz, f, seg: 6); p.Lamp(0.05f, tx + 0.3f, top + 1.37f, tz, ViewStyle.Command.Beacon);
        // the compressor trains: motor, coupling, the strapped barrel with its coil
        float len = w * 0.36f, vx = -w / 2 + 2.05f + len / 2;
        for (int i = 0; i < 2; i++)
        {
            float z = -0.35f + i * 1.35f, up = y + 0.80f;
            p.Vessel(len, 0.44f, vx, up, z, y, p.Accent, coil: true, white.Darkened(i * 0.06f));
            float mx = vx - len / 2 - 0.92f; p.Cyl(0.34f, 0.72f, mx, up, z, clip, new Vector3(0, 0, 90), seg: 20); for (int k = 0; k < 6; k++) p.Cyl(0.375f, 0.03f, mx - 0.28f + k * 0.11f, up, z, f, new Vector3(0, 0, 90), seg: 20); p.Cyl(0.10f, 0.4f, mx + 0.5f, up, z, steel, new Vector3(0, 0, 90), seg: 12); p.Box(0.6f, up - y - 0.28f, 0.5f, mx, y + (up - y - 0.28f) / 2, z, f);
            p.Pipe(0.075f, steel, new Vector3(vx + len * 0.3f, up + 0.4f, z), new Vector3(vx + len * 0.3f, up + 0.85f, z), new Vector3(w / 2 - 2.3f, up + 0.85f, z), new Vector3(w / 2 - 2.3f, up + 0.85f, -d / 2 + 1.6f));
        }
        p.Pipe(0.12f, white.Darkened(0.06f), new Vector3(tx, y + 0.62f, tz + tw / 2 - 0.05f), new Vector3(tx, y + 0.62f, tz + tw / 2 + 0.35f), new Vector3(vx - len * 0.2f, y + 0.62f, tz + tw / 2 + 0.35f), new Vector3(vx - len * 0.2f, y + 0.85f, -0.6f));
        // the cold box, gold cold heads on its roof, a ladder up its side
        float cx = w / 2 - 1.35f, cz = -d / 2 + 1.25f, cw = 1.65f; const float ch = 5.1f; var cold = p.Shed(cx, cz, y, cw, cw, ch, 0.2f, rings: 4); float ct = y + ch;
        foreach (float s in Sides) foreach (float t in Sides)
        {
            float x = cx + s * 0.34f, z = cz + t * 0.34f; p.Cyl(0.17f, 0.06f, x, ct + 0.03f, z, f, seg: 16); p.Cyl(0.12f, 0.46f, x, ct + 0.26f, z, a.Gold, seg: 16);
            for (int i = 0; i < 4; i++) p.Cyl(0.19f, 0.03f, x, ct + 0.24f + i * 0.075f, z, steel, seg: 16); p.Cyl(0.14f, 0.10f, x, ct + 0.55f, z, f, seg: 14);
        }
        var east = cold(90, 0.35f); foreach (float s in Sides) east.Box(0.035f, ch - 0.1f, 0.035f, s * 0.17f, ch / 2, 0.16f, ViewStyle.Shop.Crane); for (float up = 0.25f; up < ch - 0.1f; up += 0.27f) east.Box(0.33f, 0.025f, 0.025f, 0, up, 0.16f, steel);
        cold(0, 0).Bars(0.9f, 0.2f, 0, 0.42f, 0.03f); cold(0, 0.2f).Box(0.62f, 0.9f, 0.06f, 0, 1.5f, 0.02f, white.Darkened(0.1f)); cold(0, 0.2f).Box(0.05f, 0.2f, 0.06f, 0.22f, 1.5f, 0.06f, f); cold(270, 0).Grille(0.8f, 0.4f, 0, 3.0f);
        p.Pipe(0.05f, steel, new Vector3(cx - 0.55f, y + 0.5f, cz + cw / 2 + 0.10f), new Vector3(cx - 0.55f, y + 4.2f, cz + cw / 2 + 0.10f), new Vector3(cx - 0.55f, y + 4.2f, cz + cw / 2 - 0.05f));
        // the vent between tower and cold box
        float sx = cx - cw / 2 - 0.42f, sz = cz - 0.45f; p.Cyl(0.11f, 5.9f, sx, y + 2.95f, sz, steel, seg: 14); for (int i = 0; i < 5; i++) p.Cyl(0.14f, 0.05f, sx, y + 0.7f + i * 1.1f, sz, f, seg: 14); p.Cyl(0.12f, 0.2f, sx, y + 5.55f, sz, clip, seg: 14); p.Cyl(0.2f, 0.09f, sx, y + 5.95f, sz, f, topR: 0.08f, seg: 14); p.Vent(sx, y + 6.05f, sz, 0.12f); p.Box(0.36f, 0.07f, 0.07f, sx + 0.2f, y + 3.4f, sz, f);
        // the membranes: eight tubes between two end plates
        float mx2 = w / 2 - 1.2f, mz = 0.45f; foreach (float s in Sides) p.Box(0.08f, 1.3f, 0.95f, mx2 + s * 0.78f, y + 0.68f, mz, s < 0 ? p.Accent.Darkened(0.2f) : f);
        for (int i = 0; i < 6; i++) { float up = y + 0.32f + i / 2 * 0.38f, z = mz + (i % 2 - 0.5f) * 0.44f; p.Cyl(0.13f, 1.5f, mx2, up, z, white, new Vector3(0, 0, 90), seg: 16); foreach (float s in Sides) p.Cyl(0.145f, 0.05f, mx2 + s * 0.45f, up, z, clip, new Vector3(0, 0, 90), seg: 16); }
        // the products
        float r = 0.56f, mid = y + r + 0.42f, bz = d / 2 - 0.88f; p.BallTank(r, w / 2 - 2.35f, mid, bz, y, a.BufferBand); p.BallTank(r, w / 2 - 0.95f, mid, bz, y, a.ArgonBand); p.Pipe(0.045f, steel, new Vector3(w / 2 - 2.35f, mid + r * 1.15f, bz), new Vector3(w / 2 - 2.35f, mid + r + 0.3f, bz), new Vector3(w / 2 - 0.95f, mid + r + 0.3f, bz), new Vector3(w / 2 - 0.95f, mid + r * 1.15f, bz));
        for (int i = 0; i < 2; i++) p.Radiator(new Vector3(-w / 2 + 1.55f + i * 2.05f, y, d / 2 - 0.42f), 0, 1.8f, 0.75f);
        p.LightMast(-w / 2 + 0.22f, d / 2 - 0.2f, 3.2f, 0, 0);
    }

    /// <summary>A lit sight glass up a fermenter: the broth behind it.</summary>
    private static void Broth(KitParts p, float x, float z, float y, float r, float tall, float yaw)
    {
        var wall = new KitParts.Wall(p, yaw, r, new Vector3(x, y, z)); wall.Box(r * 0.40f + 0.12f, tall + 0.14f, 0.07f, 0, tall / 2, 0.01f, ViewStyle.HullFrame);
        p.LampBox(r * 0.40f, tall, 0.05f, x + Mathf.Sin(Mathf.DegToRad(yaw)) * (r + 0.03f), y + tall / 2, z + Mathf.Cos(Mathf.DegToRad(yaw)) * (r + 0.03f), FoodBrothLit, new Vector3(0, yaw, 0));
        for (float up = 0.2f; up < tall; up += 0.28f) wall.Box(r * 0.40f, 0.025f, 0.04f, 0, up, 0.05f, ViewStyle.HullFrame);
    }

    /// <summary>The protein plant: two fermenters with the broth lit behind their glass, the electrolyser in its shed, bottles of hydrogen and oxygen, the fat
    /// reactor lying along the front, the dryer.</summary>
    private static void ProteinPlant(KitParts p, float w, float d, float h)
    {
        var a = ViewStyle.AirLook; Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite;
        float y = p.Slabs(w, d), bx = -w / 2 + 1.15f, bz = -d / 2 + 1.1f, sx = -w / 2 + 2.6f, sz = -d / 2 + 0.85f;
        p.Column(bx, bz, y, 0.60f, 2.3f, p.Accent, 200, manYaw: 60); p.Column(sx, sz, y, 0.36f, 1.6f, p.Accent, 180, manYaw: 60); Broth(p, bx, bz, y + 0.62f, 0.60f, 1.25f, 5); Broth(p, sx, sz, y + 0.55f, 0.36f, 0.85f, 5);
        p.Pipe(0.07f, steel, new Vector3(bx + 0.4f, y + 2.75f, bz), new Vector3(bx + 0.4f, y + 3.05f, bz), new Vector3(sx, y + 3.05f, sz), new Vector3(sx, y + 2.2f, sz)); p.Pipe(0.06f, p.Accent.Darkened(0.2f), new Vector3(bx + 0.55f, y + 0.5f, bz), new Vector3(sx - 0.3f, y + 0.5f, bz));
        // the electrolyser
        float ex = w / 2 - 1.2f, ez = -d / 2 + 0.98f, ew = 1.75f, ed = 1.3f; const float eh = 1.55f; var wall = p.Shed(ex, ez, y, ew, ed, eh, 0.16f);
        wall(0, 0.35f).Grille(0.6f, 0.5f, 0, 0.62f); wall(0, -0.38f).Box(0.56f, 0.95f, 0.05f, 0, 0.66f, 0.02f, white.Darkened(0.1f)); wall(0, -0.38f).Box(0.05f, 0.16f, 0.06f, 0.2f, 0.66f, 0.06f, f); wall(90, 0).Grille(0.7f, 0.4f, 0, 0.7f);
        p.AirUnit(ex - 0.25f, y + eh, ez, 0.72f); p.Cyl(0.02f, 0.9f, ex + 0.55f, y + eh + 0.45f, ez - 0.3f, f, seg: 6); p.Lamp(0.045f, ex + 0.55f, y + eh + 0.92f, ez - 0.3f, ViewStyle.Command.Beacon);
        p.Pipe(0.05f, steel, new Vector3(ex - ew / 2 + 0.05f, y + 1.0f, ez + 0.2f), new Vector3(sx + 0.7f, y + 1.0f, ez + 0.2f), new Vector3(sx + 0.7f, y + 0.75f, ez + 0.2f), new Vector3(sx + 0.3f, y + 0.75f, ez + 0.05f));
        // the gases: two hydrogen flasks (red), two oxygen (gold)
        p.FlaskRow(2, w / 2 - 1.75f, 0.44f, 0.38f, y, 0.17f, 0.95f, a.CoBand); p.FlaskRow(2, w / 2 - 0.74f, 0.44f, 0.38f, y, 0.17f, 0.95f, a.OxygenBand);
        // the fat reactor along the front, the dryer and its cyclone
        p.Vessel(w * 0.36f, 0.34f, -w / 2 + 0.75f + w * 0.18f, y + 0.62f, d / 2 - 0.62f, y, p.Accent, coil: true);
        float dx = w / 2 - 1.65f, dz = d / 2 - 0.68f; p.Case(1.0f, 0.78f, 0.72f, dx, y, dz, white, 0.06f); p.Louvres(0.5f, 4, dx - 0.12f, y + 0.22f, dz + 0.37f); p.Box(0.10f, 0.10f, 0.03f, dx + 0.32f, y + 0.55f, dz + 0.37f, ViewStyle.HullBand);
        float qx = dx + 0.95f; foreach (float s in Sides) foreach (float t in Sides) p.Beam(new Vector3(qx + s * 0.24f, y, dz + t * 0.24f), new Vector3(qx + s * 0.20f, y + 1.0f, dz + t * 0.20f), 0.05f, f);
        p.Cyl(0.06f, 0.55f, qx, y + 0.68f, dz, white, topR: 0.24f, seg: 18); p.Cyl(0.24f, 0.48f, qx, y + 1.19f, dz, white, seg: 18); p.Cyl(0.26f, 0.06f, qx, y + 0.97f, dz, f, seg: 18); p.Cyl(0.26f, 0.06f, qx, y + 1.42f, dz, f, seg: 18); p.Cyl(0.10f, 0.2f, qx, y + 1.53f, dz, steel, seg: 12); p.Cyl(0.13f, 0.14f, qx, y + 0.35f, dz, p.Accent, seg: 14); p.Vent(qx, y + 1.7f, dz, 0.09f);
        p.Pipe(0.07f, steel, new Vector3(dx, y + 0.76f, dz), new Vector3(dx, y + 1.28f, dz), new Vector3(qx - 0.2f, y + 1.28f, dz)); p.Pipe(0.05f, steel, new Vector3(-w / 2 + 0.8f + w * 0.36f + 0.1f, y + 0.62f, dz), new Vector3(dx - 0.45f, y + 0.62f, dz));
        p.LightMast(-w / 2 + 0.22f, d / 2 - 0.2f, 2.7f, 0, 0);
    }

    /// <summary>The food works, the largest plant: the electrolyser hall, two tall fermenters with lit glass and a bridge between their decks, a ball each of hydrogen
    /// and oxygen, the pipe rack, the fat reactor, the dryer house under its spray tower, the radiators.</summary>
    private static void FoodWorks(KitParts p, float w, float d, float h)
    {
        var a = ViewStyle.AirLook; Color f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float y = p.Slabs(w, d), sw = w * 0.52f, sd = d * 0.38f, sx = -w / 2 + 0.7f + sw / 2, sz = -d / 2 + 0.7f + sd / 2; const float high = 3.0f; float roof = y + high;
        var wall = p.Shed(sx, sz, y, sw, sd, high, 0.32f);
        p.RollerDoor(wall(0, -sw * 0.30f), 1.7f, 1.9f); for (int i = 0; i < 3; i++) { var bay = wall(0, -sw * 0.04f + i * sw * 0.2f); bay.Glass(1.3f, 0.5f, 0, 1.85f); bay.Grille(1.2f, 0.45f, 0, 0.85f); }
        foreach (float s in Sides) { wall(270, s * sd * 0.22f).Glass(1.2f, 0.5f, 0, 1.85f); wall(180, s * sw * 0.25f).Grille(1.8f, 0.7f, 0, 1.3f); wall(90, s * sd * 0.22f).Grille(1.0f, 0.6f, 0, 1.2f); }
        for (int i = 0; i < 4; i++) p.AirUnit(sx + (i - 1.5f) * sw * 0.215f, roof, sz - sd * 0.18f, 1.15f); for (int i = 0; i < 3; i++) p.Skylight(sx + (i - 1f) * sw * 0.24f, roof, sz + sd * 0.22f, 1.35f, 0.8f);
        p.EdgePipe(sx - sw * 0.42f, sx + sw * 0.40f, roof, sz + sd * 0.40f, roof); foreach (float s in Sides) p.Cowl(sx + s * sw * 0.41f, roof, sz + 0.2f, 0.13f, 0.8f);
        // the fermenters, their decks joined
        float r = 1.15f, x1 = w / 2 - r - 0.8f, x0 = x1 - 2 * r - 0.95f, z0 = -d / 2 + r + 0.9f; const float tall = 4.7f, deck = 3.9f;
        p.Column(x0, z0, y, r, tall, p.Accent, 180, deck, manYaw: 45); p.Column(x1, z0, y, r, tall, p.Accent, 90, deck, manYaw: 40); foreach (float x in new[] { x0, x1 }) Broth(p, x, z0, y + 0.95f, r, 2.3f, 0);
        p.Box(0.5f, 0.07f, 0.75f, (x0 + x1) / 2, y + deck, z0, steel.Darkened(0.3f));
        foreach (float x in new[] { x0, x1 }) { p.Pipe(0.11f, steel, new Vector3(x + r * 0.5f, y + tall + 0.7f, z0 + 0.3f), new Vector3(x + r * 0.5f, y + tall + 1.25f, z0 + 0.3f), new Vector3(x + r * 0.5f, y + tall + 1.25f, z0 + r + 0.62f), new Vector3(x + r * 0.5f, y + 0.6f, z0 + r + 0.62f), new Vector3(x + r * 0.5f, y + 0.6f, z0 + r * 0.7f)); }
        // the pipe rack from the hall to the fermenters and on to the front
        float rz = sz + sd / 2 + 0.85f, r0 = sx - sw * 0.1f, r1 = x1 + 0.4f, ry = y + 2.75f; int legs = 5;
        for (int i = 0; i < legs; i++) { float x = Mathf.Lerp(r0, r1, i / (legs - 1f)); foreach (float s in Sides) p.Box(0.11f, 2.7f, 0.11f, x, y + 1.35f, rz + s * 0.42f, f); foreach (float up in new[] { 0, -0.55f }) p.Box(0.10f, 0.10f, 0.95f, x, ry + up, rz, f); p.Beam(new Vector3(x, y + 0.3f, rz - 0.42f), new Vector3(x, ry - 0.6f, rz + 0.42f), 0.04f, steel); foreach (float s in Sides) p.Box(0.13f, 0.2f, 0.13f, x, y + 1.5f, rz + s * 0.42f, clip); }
        foreach (float s in new[] { -0.28f, 0, 0.28f }) p.Cyl(0.085f, r1 - r0 + 0.5f, (r0 + r1) / 2, ry + 0.14f, rz + s, s == 0 ? p.Accent : steel, new Vector3(0, 0, 90), seg: 12); foreach (float s in Sides) p.Cyl(0.065f, r1 - r0 + 0.3f, (r0 + r1) / 2, ry - 0.43f, rz + s * 0.2f, s < 0 ? a.CoBand : a.OxygenBand, new Vector3(0, 0, 90), seg: 12);
        // the gases
        float br = 1.0f, bx = w / 2 - 1.65f, mid = y + br + 0.95f; p.BallTank(br, bx, mid, d / 2 - 4.35f, y, a.CoBand); p.BallTank(br, bx, mid, d / 2 - 1.6f, y, a.OxygenBand);
        // the fat reactor along the front
        p.Vessel(w * 0.36f, 0.72f, -w / 2 + 2.5f + w * 0.18f, y + 1.2f, d / 2 - 1.35f, y, p.Accent, coil: true); p.FlaskRow(6, -w / 2 + 3.1f, 0.8f, d / 2 - 3.1f, y, 0.27f, 1.4f, p.Accent);
        // the dryer house, its spray tower on legs through the roof, the stack
        float dx = w / 2 - 5.0f, dz = d / 2 - 1.9f, dw = 2.7f, dd = 2.3f; const float dh = 2.2f; var dry = p.Shed(dx, dz, y, dw, dd, dh); dry(0, -0.5f).Glass(0.8f, 0.42f, 0, 1.3f); dry(0, 0.65f).Box(0.75f, 1.5f, 0.06f, 0, 0.95f, 0.02f, white.Darkened(0.1f)); dry(0, 0.65f).Box(0.06f, 0.2f, 0.06f, 0.26f, 0.95f, 0.07f, f); dry(0, -0.5f).Bars(0.9f, 0.16f, 0, 0.42f, 0.03f); dry(270, 0).Grille(1.0f, 0.5f, 0, 1.0f); dry(90, 0).Grille(1.0f, 0.5f, 0, 1.0f);
        float qx = dx - 0.45f, qy = y + dh; p.Cyl(0.2f, 0.5f, qx, qy + 0.25f, dz, white, topR: 0.58f, seg: 24); p.Cyl(0.58f, 1.3f, qx, qy + 1.15f, dz, white, seg: 28); foreach (float up in new[] { 0.52f, 1.1f, 1.78f }) p.Cyl(0.61f, 0.06f, qx, qy + up, dz, f, seg: 28); p.Cyl(0.592f, 0.2f, qx, qy + 1.45f, dz, p.Accent, seg: 28);
        p.Cyl(0.58f, 0.26f, qx, qy + 1.92f, dz, white, topR: 0.2f, seg: 28); p.Cyl(0.12f, 0.24f, qx, qy + 2.1f, dz, steel, seg: 12); for (int i = 0; i < 4; i++) { Vector3 o = Radial(i * 90 + 45); p.Beam(new Vector3(qx, qy, dz) + o * 0.72f, new Vector3(qx, qy + 0.75f, dz) + o * 0.6f, 0.07f, f); }
        p.Cyl(0.13f, 2.4f, dx + 0.85f, qy + 1.2f, dz - 0.5f, steel, seg: 14); foreach (float up in new[] { 0.3f, 1.2f }) p.Cyl(0.16f, 0.06f, dx + 0.85f, qy + up, dz - 0.5f, f, seg: 14); p.Cyl(0.14f, 0.24f, dx + 0.85f, qy + 2.05f, dz - 0.5f, clip, seg: 14); p.Cyl(0.24f, 0.1f, dx + 0.85f, qy + 2.45f, dz - 0.5f, f, topR: 0.1f, seg: 14); p.Vent(dx + 0.85f, qy + 2.6f, dz - 0.5f, 0.13f);
        p.Pipe(0.09f, steel, new Vector3(-w / 2 + 2.5f + w * 0.36f + 0.3f, y + 1.2f, d / 2 - 1.35f), new Vector3(dx - dw / 2 + 0.05f, y + 1.2f, d / 2 - 1.35f));
        for (int i = 0; i < 2; i++) p.Radiator(new Vector3(-w / 2 + 0.75f, y, 0.55f + i * 2.5f), 90, 2.2f, 1.7f);
        p.LightMast(-w / 2 + 0.3f, d / 2 - 0.3f, 4.2f, 0, 0); p.LightMast(w / 2 - 0.3f, 0.3f, 4.2f, 0, 0);
    }
}
