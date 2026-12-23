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
            int from = Parts.Count; Vector3 hub = new(x, y, z + 0.17f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.Tau / 9; Vector3 o = new(Mathf.Sin(a), Mathf.Cos(a), 0);
                Mesh(new BoxMesh { Size = new Vector3(r * 0.34f, r * 0.78f, 0.02f) }, new Transform3D(new Basis(Vector3.Back, -a) * new Basis(Vector3.Up, 0.45f), hub + o * r * 0.55f), steel.Darkened(0.12f));
            }
            Cyl(r * 0.20f, 0.08f, x, y, hub.Z + 0.02f, f, face, seg: 16); MakeRotor(from, hub, 0.8f);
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
}
