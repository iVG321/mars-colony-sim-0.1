using Godot;

namespace MarsColony.View.Models;

/// <summary>The square rooms of the paintings (docs/art-target: workshop.png, science_lab.png): one bolted box of white sheets with its corners and its brow
/// cut off, on a dark foot, over the same low walls and the same middle doors as every other room. With the roof off the low wall is what stays.</summary>
public static partial class Models
{
    /// <summary>A box with its four upright corners cut off, from its rings (half width, half depth, corner cut, height), closed on top. Every face knows its size.</summary>
    private static ArrayMesh CutBox(params (float W, float D, float Cut, float Y)[] rings)
    {
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var halves = new List<Vector2>(); var index = new List<int>();
        static Vector3[] Ring((float W, float D, float Cut, float Y) r) =>
        [
            new(-r.W + r.Cut, r.Y, r.D), new(r.W - r.Cut, r.Y, r.D), new(r.W, r.Y, r.D - r.Cut), new(r.W, r.Y, -r.D + r.Cut),
            new(r.W - r.Cut, r.Y, -r.D), new(-r.W + r.Cut, r.Y, -r.D), new(-r.W, r.Y, -r.D + r.Cut), new(-r.W, r.Y, r.D - r.Cut),
        ];
        void Tri(int a, int b, int c, Vector3 n)
        {
            if ((verts[b] - verts[a]).Cross(verts[c] - verts[a]).Dot(n) > 0) index.AddRange([a, c, b]); else index.AddRange([a, b, c]);
        }
        for (int j = 0; j + 1 < rings.Length; j++)
        {
            Vector3[] low = Ring(rings[j]), top = Ring(rings[j + 1]);
            for (int k = 0; k < 8; k++)
            {
                Vector3 a = low[k], b = low[(k + 1) % 8], c = top[(k + 1) % 8], e = top[k];
                float h0 = a.DistanceTo(b) / 2, h1 = e.DistanceTo(c) / 2, run = ((a + b) / 2).DistanceTo((c + e) / 2) / 2;
                var n = (b - a).Cross(e - a).Normalized();
                if (n.LengthSquared() < 0.5f) n = (c - e).Cross(e - a).Normalized();
                if (n.Dot((a + b + c + e) with { Y = 0 }) < 0) n = -n;
                int at = verts.Count;
                foreach (var (v, uv) in new[] { (a, new Vector2(-h0, -run)), (b, new Vector2(h0, -run)), (c, new Vector2(h1, run)), (e, new Vector2(-h1, run)) })
                { verts.Add(v); norms.Add(n); uvs.Add(uv); halves.Add(new Vector2(Mathf.Max(h0, h1), run)); }
                Tri(at, at + 1, at + 2, n); Tri(at, at + 2, at + 3, n);
            }
        }
        var lid = Ring(rings[^1]); int first = verts.Count;
        foreach (var v in lid) { verts.Add(v); norms.Add(Vector3.Up); uvs.Add(new Vector2(v.X, v.Z)); halves.Add(new Vector2(rings[^1].W, rings[^1].D)); }
        for (int k = 1; k < 7; k++) Tri(first, first + k, first + k + 1, Vector3.Up);
        return Baked(verts, norms, uvs, halves, index);
    }

    private sealed partial class KitParts
    {
        /// The south side carries something of its own where its round hatch would be (PortRoom).
        public bool OwnSouth;
        /// The door to the next room is drawn by somebody else (LockLayer).
        public bool OwnDoor;

        /// A place on a wall: x along it, y up, z out of it. yaw 0 looks south.
        public readonly struct Wall(KitParts p, float yawDeg, float reach, Vector3 at = default)
        {
            private readonly Transform3D _to = new(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), at + Radial(yawDeg) * reach);
            public void Box(float sx, float sy, float sz, float x, float y, float z, Color c, float rollDeg = 0, float leanDeg = 0) =>
                p.Mesh(new BoxMesh { Size = new Vector3(sx, sy, sz) }, _to * new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(-leanDeg), 0, Mathf.DegToRad(rollDeg))), new Vector3(x, y, z)), c);
            public void Disc(float r, float thick, float x, float y, float z, Color c, int seg = 16) =>
                p.Mesh(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = thick, RadialSegments = seg, Rings = 1 }, _to * new Transform3D(Basis.FromEuler(new Vector3(Mathf.Pi / 2, 0, 0)), new Vector3(x, y, z)), c);
            public void Bars(float w, float h, float x, float y, float z)
            {
                Box(w, h, 0.03f, x, y, z, WorksBlack);
                p.Mesh(HazardBars(w - 0.03f, h - 0.03f, Mathf.Min(w, h) * 0.4f), _to * new Transform3D(Basis.Identity, new Vector3(x, y, z + 0.018f)), ViewStyle.HullBand);
            }
            public void Glass(float w, float h, float x, float y)
            {
                Box(w + 0.16f, h + 0.16f, 0.06f, x, y, 0.02f, ViewStyle.HullFrame);
                p.Windows.Add((new BoxMesh { Size = new Vector3(w, h, 0.05f) }, new Transform3D(p.Turn, Vector3.Zero) * _to * new Transform3D(Basis.Identity, new Vector3(x, y, 0.035f)), ViewStyle.KitWindowGlass));
                Box(w + 0.22f, 0.05f, 0.12f, x, y + h / 2 + 0.09f, 0.05f, ViewStyle.HullWhite);
            }
            public void Glow(float w, float h, float x, float y, float z) =>
                p.Lamps.Add((new BoxMesh { Size = new Vector3(w, h, 0.05f) }, new Transform3D(p.Turn, Vector3.Zero) * _to * new Transform3D(Basis.Identity, new Vector3(x, y, z)), ViewStyle.Command.Flood));
            public void Grille(float w, float h, float x, float y)
            {
                Box(w, h, 0.05f, x, y, 0.02f, ViewStyle.HullFrame);
                int n = Math.Max(3, (int)(h / 0.09f));
                for (int i = 0; i < n; i++) Box(w - 0.1f, 0.035f, 0.05f, x, y - h / 2 + h * (i + 0.5f) / n, 0.045f, ViewStyle.Kit.Steel, leanDeg: 20);
            }
        }

        /// <summary>The shut box over a square room: a dark foot, the category's stripe, sheets standing proud between orange clips, a lifting eye on every
        /// upper corner. Gives back its four walls (south, east, north, west) for what each room hangs on them.</summary>
        public Wall[] CabinHull(float w, float d, float h, float cut = 0.24f, float brow = 0.30f)
        {
            Layer = Layers.Roof;
            Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand;
            float hw = w / 2 + 0.02f, hd = d / 2 + 0.02f, knee = h - brow, lie = brow * 0.95f;
            Mesh(CutBox((hw + 0.04f, hd + 0.04f, cut, 0f), (hw + 0.04f, hd + 0.04f, cut, 0.16f), (hw, hd, cut, 0.20f)), Transform3D.Identity, f);
            Mesh(CutBox((hw, hd, cut, 0.16f), (hw, hd, cut, knee), (hw - lie, hd - lie, cut * 0.8f, h)), Transform3D.Identity, white);
            Mesh(CutBox((hw + 0.018f, hd + 0.018f, cut, 0.70f), (hw + 0.018f, hd + 0.018f, cut, 0.86f), (hw - 0.02f, hd - 0.02f, cut, 0.88f)), Transform3D.Identity, Accent);
            Mesh(CutBox((hw + 0.02f, hd + 0.02f, cut, knee - 0.05f), (hw + 0.02f, hd + 0.02f, cut, knee + 0.01f), (hw - 0.03f, hd - 0.03f, cut, knee + 0.03f)), Transform3D.Identity, white.Darkened(0.35f));
            foreach (float a in Sides)
                foreach (float b in Sides)
                {
                    float yaw = Mathf.RadToDeg(Mathf.Atan2(a, b)); Vector3 o = Radial(yaw), at = new(a * (hw - cut / 2), 0, b * (hd - cut / 2));
                    Turned(cut * 1.1f, 0.42f, 0.10f, at + o * 0.02f + Vector3.Up * 0.36f, yaw, white.Darkened(0.14f));   // the jack the module was let down on
                    Turned(cut * 0.8f, 0.16f, 0.13f, at + o * 0.02f + Vector3.Up * 0.28f, yaw, clip);
                    Turned(cut * 0.62f, 0.26f, 0.06f, at + o * 0.02f + Vector3.Up * (knee - 0.22f), yaw, clip);
                    Turned(0.10f, 0.12f, 0.10f, new Vector3(a * (hw - lie - 0.12f), h + 0.05f, b * (hd - lie - 0.12f)), yaw, f);
                }
            Wall[] walls = [new(this, 0, hd), new(this, 90, hw), new(this, 180, hd), new(this, 270, hw)];
            for (int i = 0; i < 4; i++)
            {
                float len = (i % 2 == 0 ? w : d) - 2 * cut;
                for (float x = -len / 2 + 0.02f; x <= len / 2; x += len - 0.04f) walls[i].Box(0.07f, knee - 0.95f, 0.05f, x, (knee + 0.88f) / 2, 0.0f, white.Darkened(0.2f));
            }
            return walls;
        }

        /// <summary>A roller door in its thick white frame: slats, a hazard bar at the foot, a lamp under the lintel, a grating laid out over the dust.</summary>
        public void RollerDoor(Wall at, float wide, float high)
        {
            Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, steel = ViewStyle.Kit.Steel;
            foreach (float s in Sides)
            {
                at.Box(0.24f, high + 0.30f, 0.26f, s * (wide / 2 + 0.12f), (high + 0.30f) / 2, 0.08f, white);
                at.Box(0.05f, high, 0.12f, s * (wide / 2 - 0.02f), high / 2 + 0.05f, 0.13f, f);
                at.Box(0.12f, 0.22f, 0.06f, s * (wide / 2 + 0.12f), high * 0.62f, 0.21f, ViewStyle.HullBand);
                at.Box(0.17f, 0.4f, 0.05f, s * (wide / 2 + 0.12f), 0.28f, 0.21f, f);
            }
            at.Box(wide + 0.02f, 0.28f, 0.30f, 0, high + 0.16f, 0.09f, white);
            at.Box(wide - 0.1f, 0.10f, 0.10f, 0, high + 0.05f, 0.22f, f);
            at.Glow(wide * 0.55f, 0.05f, 0, high + 0.0f, 0.22f);
            at.Box(wide, high, 0.04f, 0, high / 2 + 0.04f, 0.03f, WorksBlack);
            int n = (int)(high / 0.13f);
            for (int i = 0; i < n; i++) at.Box(wide - 0.04f, high / n - 0.025f, 0.05f, 0, 0.05f + high * (i + 0.5f) / n, 0.06f, steel.Darkened(0.42f + 0.05f * (i % 2)), leanDeg: -6);
            at.Bars(wide - 0.06f, 0.24f, 0, 0.22f, 0.10f);
            at.Box(0.34f, 0.05f, 0.05f, 0, 0.40f, 0.11f, f);
            at.Box(wide * 0.94f, 0.03f, 0.62f, 0, 0.04f, 0.46f, f, leanDeg: 4);
            for (int i = 0; i < 6; i++) at.Box(wide * 0.88f, 0.02f, 0.05f, 0, 0.062f, 0.22f + i * 0.10f, steel, leanDeg: 4);
        }

        /// <summary>Roof gear for a flat top: a glazed hatch of dark slats.</summary>
        public void Skylight(float x, float y, float z, float sx, float sz)
        {
            Box(sx, 0.07f, sz, x, y + 0.03f, z, ViewStyle.HullWhite.Darkened(0.12f));
            Box(sx - 0.10f, 0.03f, sz - 0.10f, x, y + 0.075f, z, WorksBlack);
            int n = Math.Max(3, (int)(sx / 0.11f));
            for (int i = 0; i < n; i++) Box(0.035f, 0.05f, sz - 0.1f, x + (sx - 0.12f) * ((i + 0.5f) / n - 0.5f), y + 0.085f, z, ViewStyle.Kit.Steel.Darkened(0.3f), new Vector3(0, 0, 25));
            foreach (float s in Sides) Box(0.10f, 0.05f, 0.08f, x + s * sx * 0.3f, y + 0.08f, z + sz / 2, ViewStyle.HullBand);
        }

        /// <summary>A small air unit: a white case on a frame, its fan on top.</summary>
        public void AirUnit(float x, float y, float z, float s)
        {
            Color f = ViewStyle.HullFrame;
            Box(s * 1.12f, 0.06f, s * 1.0f, x, y + 0.03f, z, f);
            Box(s, s * 0.42f, s * 0.86f, x, y + 0.05f + s * 0.21f, z, ViewStyle.HullWhite);
            Cyl(s * 0.33f, 0.05f, x, y + 0.07f + s * 0.42f, z, f, seg: 18); Cyl(s * 0.28f, 0.02f, x, y + 0.10f + s * 0.42f, z, WorksBlack, seg: 18);
            for (int i = 0; i < 3; i++) Turned(s * 0.54f, 0.02f, 0.035f, new Vector3(x, y + 0.115f + s * 0.42f, z), i * 60, ViewStyle.Kit.Steel);
            Louvres(s * 0.5f, 3, x - s * 0.12f, y + 0.12f, z + s * 0.435f);
            Box(0.09f, 0.09f, 0.02f, x + s * 0.34f, y + 0.16f, z + s * 0.435f, ViewStyle.HullBand);
        }

        /// <summary>A pipe along a roof's edge on saddles, orange joints on it, down the wall at one end.</summary>
        public void EdgePipe(float x0, float x1, float y, float z, float down)
        {
            Color steel = ViewStyle.Kit.Steel;
            Pipe(0.045f, steel, new Vector3(x0, y + 0.02f, z), new Vector3(x0, y + 0.13f, z), new Vector3(x1, y + 0.13f, z), new Vector3(x1, y + 0.13f, z - 0.42f), new Vector3(x1, down, z - 0.42f));
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(x0, x1, 0.2f + 0.3f * i);
                Box(0.07f, 0.14f, 0.13f, x, y + 0.07f, z, ViewStyle.HullFrame);
                Cyl(0.07f, 0.10f, x + 0.12f, y + 0.13f, z, ViewStyle.HullBand, new Vector3(0, 0, 90), seg: 10);
            }
        }

        /// <summary>A crate of the colony's own kind: dark, ribbed, two latches.</summary>
        public void Trunk(float sx, float sy, float sz, float x, float y, float z, Color c, float yawDeg = 0)
        {
            Vector3 at = new(x, y, z);
            var turn = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg));
            void B(float bx, float by, float bz, float px, float py, float pz, Color of) => Turned(bx, by, bz, at + turn * new Vector3(px, py, pz), yawDeg, of);
            B(sx, sy, sz, 0, sy / 2, 0, c);
            B(sx + 0.03f, 0.06f, sz + 0.03f, 0, sy * 0.72f, 0, c.Darkened(0.35f));
            foreach (float s in Sides) { B(0.06f, sy + 0.02f, sz + 0.04f, s * (sx / 2 - 0.09f), sy / 2, 0, c.Darkened(0.35f)); B(0.07f, 0.11f, 0.03f, s * sx * 0.2f, sy * 0.70f, sz / 2 + 0.02f, ViewStyle.HullBand); }
        }
    }

    /// <summary>The workshop (docs/art-target/workshop.png): a pressurised box with its roller door to the south, the orange crane on its corner, spares in
    /// trunks beside it. Inside: a lathe, a bench with a vice, the scrap crucible with its hood, shelves of parts.</summary>
    private static void WorkshopRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        float y = KitFloorM, north = -d / 2 + KitWallT;
        p.OwnSouth = true;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        float bz = north + 0.42f, mz = p.Steps ? 0.62f : bz, lx = p.Steps ? 0 : -w / 2 + 1.0f;
        // the lathe: a cast bed on two feet, the headstock and its chuck, a tailstock, the tool post on its carriage, a tray for the chips
        foreach (float s in Sides) p.Box(0.24f, 0.55f, 0.46f, lx + s * 0.50f, y + 0.275f, mz, k.Cabinet.Darkened(0.25f));
        p.Box(0.74f, 0.05f, 0.44f, lx, y + 0.34f, mz, f);
        p.Box(1.40f, 0.16f, 0.34f, lx, y + 0.63f, mz, k.Steel.Darkened(0.2f));
        foreach (float s in Sides) p.Box(1.30f, 0.03f, 0.05f, lx, y + 0.725f, mz + s * 0.12f, k.Steel.Lightened(0.2f));
        p.Box(0.36f, 0.46f, 0.42f, lx - 0.50f, y + 0.94f, mz, ViewStyle.HullWhite);
        p.Box(0.365f, 0.07f, 0.425f, lx - 0.50f, y + 1.10f, mz, p.Accent);
        p.Box(0.20f, 0.13f, 0.012f, lx - 0.50f, y + 0.97f, mz + 0.215f, FitScreen);
        p.Box(0.16f, 0.24f, 0.22f, lx + 0.56f, y + 0.84f, mz, ViewStyle.HullWhite);
        p.Cyl(0.03f, 0.16f, lx + 0.42f, y + 0.93f, mz, k.Steel, new Vector3(0, 0, 90), topR: 0.012f, seg: 10);
        p.Moving("chuck", new Vector3(lx - 0.31f, y + 0.93f, mz), () =>
        {
            p.Cyl(0.13f, 0.07f, 0.035f, 0, 0, k.Steel, new Vector3(0, 0, 90), seg: 18);
            for (int i = 0; i < 3; i++) { float a = Mathf.Tau * i / 3; p.Box(0.06f, 0.09f, 0.05f, 0.09f, Mathf.Cos(a) * 0.08f, Mathf.Sin(a) * 0.08f, k.Dark, new Vector3(Mathf.RadToDeg(a), 0, 0)); }
            p.Cyl(0.045f, 0.34f, 0.24f, 0, 0, ViewStyle.Shop.MarsSteel.Lightened(0.25f), new Vector3(0, 0, 90), seg: 8);
            p.Cyl(0.030f, 0.24f, 0.52f, 0, 0, ViewStyle.Shop.MarsSteel.Lightened(0.35f), new Vector3(0, 0, 90), seg: 8);
        });
        p.Moving("carriage", new Vector3(lx + 0.18f, y + 0.74f, mz + 0.05f), () =>
        {
            p.Box(0.22f, 0.05f, 0.40f, 0, 0.02f, 0, f);
            p.Box(0.12f, 0.10f, 0.12f, 0, 0.09f, 0.10f, ViewStyle.Shop.Crane);
            p.Box(0.03f, 0.03f, 0.14f, 0, 0.16f, 0.06f, k.Steel);
            p.Cyl(0.05f, 0.03f, 0, 0.02f, 0.22f, k.Steel, new Vector3(90, 0, 0), seg: 12);
        });
        // the scrap crucible in its coil, the melt showing over the rim
        float cx = p.Steps ? w / 2 - KitWallT - 0.32f : 0.02f; mz = p.Steps ? north + 0.36f : bz;
        p.Cyl(0.23f, 0.10f, cx, y + 0.05f, mz, f, seg: 18);
        p.Cyl(0.19f, 0.46f, cx, y + 0.30f, mz, IndRefractory, seg: 18);
        for (int i = 0; i < 4; i++) p.Cyl(0.205f, 0.03f, cx, y + 0.16f + i * 0.09f, mz, new Color(0.62f, 0.34f, 0.17f), seg: 18);
        p.Cyl(0.22f, 0.05f, cx, y + 0.55f, mz, f, seg: 18);
        p.Moving("melt", new Vector3(cx, y + 0.578f, mz), () => p.Cyl(0.16f, 0.012f, 0, 0, 0, IndHot, seg: 18), hot: true);
        // the parts bench: drawers under a steel deck, a jig in the middle, a tray of blanks, and the two arms that build on it
        mz = bz; float bx = p.Steps ? 0 : w / 2 - 1.02f, deck = y + 0.86f;
        p.Box(1.50f, 0.05f, 0.66f, bx, deck - 0.025f, mz, k.Steel);
        foreach (float s in Sides)
        {
            p.Box(0.42f, 0.72f, 0.56f, bx + s * 0.50f, y + 0.42f, mz, k.Cabinet.Darkened(0.15f));
            for (int i = 0; i < 3; i++) { p.Box(0.38f, 0.19f, 0.015f, bx + s * 0.50f, y + 0.20f + i * 0.22f, mz + 0.285f, ViewStyle.HullWhite); p.Box(0.14f, 0.02f, 0.02f, bx + s * 0.50f, y + 0.25f + i * 0.22f, mz + 0.30f, k.Dark); }
        }
        p.Box(1.50f, 0.42f, 0.02f, bx, deck + 0.30f, mz - 0.32f, f);                                                    // the tool board
        for (int i = 0; i < 6; i++) p.Box(0.04f, 0.16f + 0.05f * (i % 3), 0.02f, bx - 0.6f + i * 0.24f, deck + 0.32f, mz - 0.30f, i % 2 == 0 ? k.Steel : ViewStyle.Shop.Crane);
        p.Box(0.26f, 0.05f, 0.22f, bx + ArmJigX, deck + 0.025f, mz + 0.02f, k.Dark);
        p.Box(0.26f, 0.03f, 0.20f, bx + 0.44f, deck + 0.015f, mz + 0.20f, ViewStyle.Shop.Crane);
        Arm(p, "weld", new Vector3(bx - 0.58f, deck, mz - 0.10f), 0, torch: true);
        Arm(p, "hand", new Vector3(bx + 0.56f, deck, mz - 0.14f), 180, torch: false);
        p.Moving("job", new Vector3(bx + ArmJigX, deck + 0.09f, mz + 0.02f), () => Blank(p));
        p.Moving("held", new Vector3(bx + 0.56f, deck + ArmFootM + ArmUpM + ArmForeM + 0.13f, mz - 0.14f), () => Blank(p), on: "hand_wrist");
        // parts on shelves along the west wall, trunks along the east
        var rack = new Fit(p.Inside, new Vector3(-w / 2 + KitWallT + 0.24f, y, d / 2 - 0.62f), 90);
        foreach (float a in Sides) foreach (float b in Sides) rack.Box(0.04f, 1.35f, 0.04f, a * 0.40f, 0.675f, b * 0.17f, FitDark);
        for (int s = 0; s < 3; s++)
        {
            rack.Box(0.84f, 0.03f, 0.38f, 0, 0.18f + s * 0.48f, 0, FitGrey);
            for (int i = 0; i < 3; i++) rack.Box(0.20f, 0.14f + 0.05f * ((i + s) % 3), 0.28f, -0.26f + i * 0.26f, 0.28f + s * 0.48f, 0, ((i + 2 * s) % 4) switch { 0 => clip, 1 => FitShell, 2 => new Color(0.22f, 0.42f, 0.56f), _ => FitGrey });
        }
        p.Trunk(0.62f, 0.36f, 0.42f, w / 2 - KitWallT - 0.26f, y, d / 2 - 0.58f, k.Cabinet.Darkened(0.3f), 90);
        p.Trunk(0.50f, 0.28f, 0.36f, w / 2 - KitWallT - 0.26f, y + 0.36f, d / 2 - 0.60f, white.Darkened(0.1f), 84);
        p.Floor = (p.Steps ? new Vector3(-1.5f, 0, 0) : new Vector3(0, 0, d / 2 - KitWallT - 0.75f), 0.5f);

        var walls = p.CabinHull(w, d, h);
        float hw = w / 2, hd = d / 2, top = h;
        p.RollerDoor(walls[0], 1.72f, 1.82f);
        walls[0].Glass(0.34f, 0.34f, -hw + 0.60f, 1.62f);
        walls[0].Box(0.30f, 0.46f, 0.10f, hw - 0.56f, 1.45f, 0.05f, white.Darkened(0.12f)); walls[0].Box(0.20f, 0.14f, 0.02f, hw - 0.56f, 1.55f, 0.11f, new Color(0.10f, 0.30f, 0.34f, 0.12f)); walls[0].Disc(0.035f, 0.05f, hw - 0.56f, 1.36f, 0.11f, clip, 10);
        foreach (int i in new[] { 1, 3 })
        {
            walls[i].Glass(0.32f, 0.38f, -hd + 0.62f, 1.68f);
            walls[i].Grille(0.44f, 0.54f, hd - 0.66f, 1.62f);
            walls[i].Bars(0.44f, 0.14f, hd - 0.66f, 1.18f, 0.02f);
        }
        walls[2].Grille(0.8f, 0.6f, -hw + 0.85f, 1.55f); walls[2].Box(0.7f, 0.9f, 0.05f, hw - 0.85f, 1.5f, 0.02f, white.Darkened(0.06f)); walls[2].Box(0.2f, 0.05f, 0.08f, hw - 0.85f, 1.55f, 0.04f, f);
        // the roof: a slatted skylight, the air unit, a pipe along the back, a plate or two
        p.Skylight(0.35f, top, 0.25f, 0.95f, 0.72f);
        p.AirUnit(-hw + 0.95f, top, -0.35f, 0.62f);
        p.EdgePipe(-0.35f, hw - 0.55f, top, -hd + 0.62f, top - 0.8f);
        p.Box(0.7f, 0.03f, 0.55f, -hw + 0.95f, top + 0.015f, 0.55f, white.Darkened(0.07f)); p.Box(0.06f, 0.05f, 0.14f, -hw + 0.68f, top + 0.03f, 0.55f, f);
        p.Cyl(0.05f, 0.20f, -hw + 0.62f, top + 0.10f, hd - 0.62f, f, seg: 10); p.Lamp(0.055f, -hw + 0.62f, top + 0.24f, hd - 0.62f, ViewStyle.Shop.Light[0]);
        // the crane on the south-east corner: a slewing post, a boom in two arms with their rams, the hook over the door's side
        Vector3 foot = new(hw - 0.48f, top, hd - 0.52f), o = Radial(38f), hip = foot + Vector3.Up * 0.46f, knee = hip + o * 0.62f + Vector3.Up * 0.52f, tip = knee + o * 0.80f - Vector3.Up * 0.12f;
        p.Cyl(0.24f, 0.10f, foot.X, top + 0.05f, foot.Z, f, seg: 16); p.Cyl(0.16f, 0.34f, foot.X, top + 0.24f, foot.Z, clip, seg: 16); p.Cyl(0.18f, 0.05f, foot.X, top + 0.36f, foot.Z, f, seg: 16);
        void Jib(Vector3 a, Vector3 b, float thick) { p.Beam(a, b, thick, clip); p.Beam(a.Lerp(b, 0.42f), a.Lerp(b, 0.58f), thick * 1.12f, WorksBlack); }
        Jib(hip - Vector3.Up * 0.05f, knee, 0.17f); Jib(knee, tip, 0.13f);
        p.Beam(foot + o * 0.14f + Vector3.Up * 0.26f, hip.Lerp(knee, 0.62f) - Vector3.Up * 0.08f, 0.06f, k.Steel); p.Beam(hip.Lerp(knee, 0.8f) - o * 0.10f + Vector3.Up * 0.12f, knee.Lerp(tip, 0.35f) + Vector3.Up * 0.10f, 0.05f, k.Steel);
        foreach (var at in new[] { hip, knee }) p.Mesh(new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.12f, Height = 0.24f, RadialSegments = 14, Rings = 1 }, new Transform3D(new Basis(new Quaternion(Vector3.Up, Radial(128f))), at), f);
        p.Beam(tip, tip - Vector3.Up * 0.66f, 0.025f, WorksBlack);
        p.Turned(0.13f, 0.18f, 0.10f, tip - Vector3.Up * 0.70f, 38f, clip); p.Beam(tip - Vector3.Up * 0.78f, tip - Vector3.Up * 0.92f, 0.035f, f); p.Beam(tip - Vector3.Up * 0.92f, tip - Vector3.Up * 0.86f + o * 0.09f, 0.035f, f);
        // what stands at its foot
        p.Trunk(0.72f, 0.42f, 0.44f, -hw + 0.52f, 0, hd + 0.34f, k.Dark.Lightened(0.05f), 4);
        p.Trunk(0.50f, 0.30f, 0.38f, -hw + 0.46f, 0.42f, hd + 0.33f, k.Cabinet.Darkened(0.35f), -5);
        p.Cyl(0.13f, 0.52f, hw - 0.22f, 0.27f, hd + 0.28f, clip, seg: 14); p.Cyl(0.05f, 0.12f, hw - 0.22f, 0.58f, hd + 0.28f, k.Steel, seg: 8);
        foreach (float up in new[] { 0.10f, 0.42f }) p.Cyl(0.14f, 0.04f, hw - 0.22f, up, hd + 0.28f, f, seg: 14);
        p.Layer = KitParts.Layers.Body;
        CutOpen(p, CutSpec.Cabin(w, d, h), (on, _) => WorkshopDress(on, w, d, h));
    }

    /// <summary>The science lab (docs/art-target/science_lab.png): the square box again, with the mast and its dish, a weather post, and the table where samples
    /// are laid out beside the hatch. Inside: two benches, the fume hood, the sample store.</summary>
    private static void LabRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f0 = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        const float t = KitWallT;
        float y = KitFloorM, north = -d / 2 + t;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        foreach (float side in Sides)
        {
            bool south = p.Steps && side > 0; float x = p.Steps ? 0 : side * w / 4;
            var f = new Fit(p.Inside, new Vector3(x, y, south ? -north - 0.02f : north + 0.02f), south ? 180 : 0);
            WorkDesk(f, 1.3f);
            // the microscope, and a rack of sample tubes
            f.Box(0.13f, 0.03f, 0.18f, 0.45f, 0.775f, 0.34f, FitDark); f.Box(0.05f, 0.24f, 0.05f, 0.45f, 0.90f, 0.28f, FitShell); f.Cyl(0.026f, 0.17f, 0.45f, 0.97f, 0.35f, FitDark, seg: 10, pitch: -25);
            f.Box(0.24f, 0.05f, 0.08f, -0.46f, 0.785f, 0.36f, FitGrey);
            for (int i = 0; i < 5; i++) f.Cyl(0.014f, 0.13f, -0.55f + i * 0.045f, 0.84f, 0.36f, (i % 3) switch { 0 => new Color(0.60f, 0.26f, 0.12f), 1 => FitLeafPale, _ => FitMug }, seg: 8);
            var seat = new Vector3(x + (p.Steps ? side * 0.30f : 0), y, south ? -north - 0.90f : north + (p.Steps ? 0.90f : 0.95f));
            Stool(p.Inside, seat);
            p.Places.Add((IndoorSpot.Desk, seat, south ? 0f : 180f));
        }
        Lockers(new Fit(p.Inside, new Vector3(w / 2 - t - 0.02f, y, d / 2 - t - 0.42f), -90), 0.7f, 1.6f, p.Accent);   // the sample store, clear of the east door
        // the fume hood in the south-west corner: a cupboard, a lit glass box with a flask on its ring, the duct up
        var hood = new Fit(p.Inside, new Vector3(-w / 2 + t + 0.24f, y, d / 2 - 0.50f), 90);
        hood.Box(0.66f, 0.78f, 0.44f, 0, 0.39f, 0, FitShell); hood.Box(0.60f, 0.03f, 0.02f, 0, 0.60f, 0.23f, FitDark); hood.Box(0.03f, 0.60f, 0.02f, 0, 0.36f, 0.23f, FitDark);
        hood.Box(0.68f, 0.05f, 0.46f, 0, 0.80f, 0, FitDark); hood.Box(0.66f, 0.62f, 0.05f, 0, 1.12f, -0.20f, FitGrey);
        foreach (float s in Sides) hood.Box(0.04f, 0.62f, 0.42f, s * 0.304f, 1.12f, 0, FitShell);
        hood.Box(0.67f, 0.20f, 0.44f, 0, 1.50f, 0, FitShell); hood.Box(0.58f, 0.24f, 0.02f, 0, 1.30f, 0.20f, k.Glass with { A = 0.5f });
        hood.Cyl(0.07f, 0.10f, -0.10f, 0.88f, 0.02f, new Color(0.24f, 0.62f, 0.66f), topR: 0.02f, seg: 12); hood.Cyl(0.018f, 0.08f, -0.10f, 0.96f, 0.02f, k.Glass, seg: 8);
        hood.Cyl(0.09f, 0.30f, 0, 1.72f, -0.05f, k.Steel, seg: 12);
        p.Floor = (p.Steps ? new Vector3(-1.5f, 0, 0) : new Vector3(-w / 4 + 0.25f, 0, d / 2 - 0.9f), 0.45f);

        var walls = p.CabinHull(w, d, h, cut: 0.34f, brow: 0.34f);
        float hw = w / 2, hd = d / 2;
        // the walls: windows by the benches, a control plate, an equipment niche, the hazard plate low on the corner
        walls[0].Glass(0.62f, 0.42f, -hw + 1.05f, 1.62f); walls[0].Glass(0.42f, 0.42f, hw - 0.86f, 1.62f);
        walls[0].Box(0.26f, 0.36f, 0.08f, 0.86f, 1.50f, 0.04f, white.Darkened(0.12f)); walls[0].Box(0.18f, 0.13f, 0.02f, 0.86f, 1.57f, 0.09f, new Color(0.62f, 0.30f, 0.34f, 0.12f));
        walls[2].Glass(0.62f, 0.42f, -hw + 1.05f, 1.62f); walls[2].Glass(0.62f, 0.42f, hw - 1.05f, 1.62f);
        walls[1].Grille(0.42f, 0.50f, hd - 0.68f, 1.60f); walls[1].Bars(0.42f, 0.13f, hd - 0.68f, 1.12f, 0.02f);
        walls[1].Box(0.40f, 0.62f, 0.05f, -hd + 0.68f, 1.50f, 0.02f, white.Darkened(0.06f)); walls[1].Box(0.16f, 0.05f, 0.08f, -hd + 0.68f, 1.52f, 0.05f, f0);
        walls[3].Glass(0.40f, 0.42f, -hd + 0.68f, 1.62f); walls[3].Bars(0.40f, 0.13f, hd - 0.70f, 1.12f, 0.02f);
        // the sample table beside the hatch: legs, trays of soil in pale rims, a microscope under its cover, a lamp over it
        float tx = hw - 0.98f, tz = hd + 0.62f, tt = 0.80f;
        p.Box(1.50f, 0.05f, 0.62f, tx, tt, tz, k.Steel.Darkened(0.15f)); p.Box(1.42f, 0.03f, 0.54f, tx, 0.24f, tz, f0);
        foreach (float a in Sides) foreach (float b in Sides) { p.Box(0.05f, tt, 0.05f, tx + a * 0.69f, tt / 2, tz + b * 0.26f, f0); p.Box(0.13f, 0.03f, 0.13f, tx + a * 0.69f, 0.015f, tz + b * 0.26f, f0); }
        for (int i = 0; i < 2; i++)
        {
            float x = tx - 0.48f + i * 0.46f;
            p.Box(0.40f, 0.06f, 0.46f, x, tt + 0.055f, tz, white.Darkened(0.1f)); p.Box(0.34f, 0.02f, 0.40f, x, tt + 0.085f, tz, i == 0 ? new Color(0.52f, 0.30f, 0.20f) : new Color(0.24f, 0.21f, 0.20f));
            for (int c = 0; c < 4; c++) p.Box(0.05f + 0.02f * (c % 2), 0.04f, 0.05f, x - 0.11f + (c % 2) * 0.2f, tt + 0.10f, tz - 0.11f + (c / 2) * 0.2f, i == 0 ? new Color(0.36f, 0.24f, 0.19f) : new Color(0.55f, 0.50f, 0.46f), new Vector3(c * 20, c * 40, c * 15));
        }
        p.Cyl(0.10f, 0.05f, tx + 0.50f, tt + 0.05f, tz + 0.06f, f0, seg: 14); p.Cyl(0.075f, 0.26f, tx + 0.50f, tt + 0.18f, tz + 0.06f, white, seg: 14); p.Cyl(0.08f, 0.04f, tx + 0.50f, tt + 0.25f, tz + 0.06f, clip, seg: 14); p.Cyl(0.03f, 0.10f, tx + 0.50f, tt + 0.36f, tz + 0.06f, k.Steel, seg: 8);
        p.Trunk(0.52f, 0.26f, 0.34f, tx - 0.32f, 0.26f, tz, white.Darkened(0.12f), 3);
        // cores in a rack against the west end, a bottle and its box beside them
        float rx = -hw + 0.62f;
        p.Box(0.86f, 0.08f, 0.36f, rx, 0.04f, hd + 0.28f, f0);
        foreach (float s in Sides) p.Box(0.05f, 1.02f, 0.05f, rx + s * 0.40f, 0.52f, hd + 0.20f, f0);
        foreach (float up in new[] { 0.38f, 0.90f }) p.Box(0.84f, 0.05f, 0.14f, rx, up, hd + 0.24f, f0);
        for (int i = 0; i < 6; i++) { p.Cyl(0.05f, 1.06f, rx - 0.31f + i * 0.125f, 0.60f, hd + 0.27f, i % 3 == 1 ? white.Darkened(0.1f) : new Color(0.60f, 0.42f, 0.30f), seg: 10); p.Cyl(0.055f, 0.06f, rx - 0.31f + i * 0.125f, 1.112f, hd + 0.27f, i % 2 == 0 ? clip : f0, seg: 10); }
        // the mast: two posts strapped together on a plate, the camera drum on top, the dish on its arm
        float mx = -hw + 1.15f, mz = -0.30f;
        p.Box(0.62f, 0.06f, 0.62f, mx, h + 0.03f, mz, f0);
        foreach (float s in Sides) { p.Box(0.13f, 1.75f, 0.15f, mx + s * 0.11f, h + 0.90f, mz, f0); p.Beam(new Vector3(mx + s * 0.27f, h + 0.06f, mz + 0.24f), new Vector3(mx + s * 0.10f, h + 0.66f, mz + 0.05f), 0.05f, k.Steel); p.Box(0.05f, 1.7f, 0.04f, mx + s * 0.11f, h + 0.90f, mz + 0.09f, k.Steel); }
        foreach (float up in new[] { 0.45f, 1.0f, 1.55f }) p.Box(0.40f, 0.07f, 0.20f, mx, h + up, mz, up == 1.0f ? clip : k.Steel);
        p.Cyl(0.15f, 0.10f, mx, h + 1.83f, mz, f0, seg: 16); p.Cyl(0.13f, 0.32f, mx, h + 2.02f, mz, white, seg: 16); p.Cyl(0.135f, 0.09f, mx, h + 2.05f, mz, WorksBlack, seg: 16); p.Cyl(0.15f, 0.05f, mx, h + 2.20f, mz, f0, seg: 16);
        p.Beam(new Vector3(mx - 0.1f, h + 1.25f, mz + 0.05f), new Vector3(mx - 0.34f, h + 1.25f, mz + 0.30f), 0.08f, f0);
        var dish = new Basis(new Quaternion(Vector3.Up, new Vector3(-0.45f, 0.45f, 0.78f).Normalized())); Vector3 da = new(mx - 0.38f, h + 1.28f, mz + 0.36f);
        p.Mesh(new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.08f, Height = 0.15f, RadialSegments = 20, Rings = 1 }, new Transform3D(dish, da), white);
        p.Mesh(new CylinderMesh { TopRadius = 0.32f, BottomRadius = 0.32f, Height = 0.015f, RadialSegments = 20, Rings = 1 }, new Transform3D(dish, da + dish * new Vector3(0, 0.075f, 0)), white.Darkened(0.12f));
        p.Mesh(new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.02f, Height = 0.22f, RadialSegments = 6, Rings = 1 }, new Transform3D(dish, da + dish * new Vector3(0, 0.17f, 0)), f0);
        p.Mesh(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 0.05f, RadialSegments = 8, Rings = 1 }, new Transform3D(dish, da + dish * new Vector3(0, 0.29f, 0)), clip);
        p.Lamp(0.045f, mx, h + 2.27f, mz, ViewStyle.Command.Beacon);
        // the rest of the roof: a skylight, the weather post, a cable from the mast in orange clips, the hood's stack
        p.Skylight(0.15f, h, -0.15f, 0.90f, 0.66f);
        float px = hw - 0.72f, pz = -hd + 0.72f;
        p.Box(0.24f, 0.05f, 0.24f, px, h + 0.025f, pz, f0); p.Cyl(0.03f, 0.75f, px, h + 0.40f, pz, k.Steel, seg: 8); p.Cyl(0.065f, 0.20f, px, h + 0.84f, pz, white, seg: 12); p.Cyl(0.07f, 0.04f, px, h + 0.80f, pz, f0, seg: 12); p.Cyl(0.075f, 0.03f, px, h + 0.95f, pz, f0, seg: 12);
        p.AirUnit(hw - 0.98f, h, 0.42f, 0.50f);
        p.Pipe(0.03f, clip.Darkened(0.1f), new Vector3(mx + 0.2f, h + 0.05f, mz - 0.2f), new Vector3(mx + 0.2f, h + 0.05f, -hd + 0.62f), new Vector3(px - 0.1f, h + 0.05f, -hd + 0.62f));
        p.Cyl(0.09f, 0.34f, -hw + 0.62f, h + 0.17f, 0.62f, k.Steel, seg: 12); p.Cyl(0.13f, 0.06f, -hw + 0.62f, h + 0.37f, 0.62f, f0, topR: 0.05f, seg: 12);
        p.Layer = KitParts.Layers.Body;
        CutOpen(p, CutSpec.Cabin(w, d, h, 0.34f, 0.34f) with { Deck = new Color(0.54f, 0.54f, 0.57f) }, (on, _) => LabDress(on, w, d, h));
    }

    /// <summary>The wash station from outside: the square box in small, high frosted lights, its warm-water tank strapped down on the roof with the blue
    /// line of the water chain, the steam let out beside it.</summary>
    private static void WashHull(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        var walls = p.CabinHull(w, d, h);
        float hw = w / 2, hd = d / 2;
        for (int i = 0; i < 4; i++)
        {
            float half = i % 2 == 0 ? hw : hd;
            foreach (float s in Sides) walls[i].Glass(0.46f, 0.20f, s * (half - 0.58f), 2.18f);
            if (i == 2) { walls[i].Grille(0.44f, 0.5f, -half + 0.6f, 1.5f); walls[i].Box(0.44f, 0.62f, 0.05f, half - 0.6f, 1.45f, 0.02f, white.Darkened(0.07f)); continue; }
            walls[i].Box(0.44f, 0.70f, 0.05f, -half + 0.6f, 1.46f, 0.02f, white.Darkened(0.05f)); walls[i].Box(0.05f, 0.16f, 0.08f, -half + 0.76f, 1.46f, 0.05f, f);
            // the water main up the wall: two pipes off a valve box, one warm, one back
            walls[i].Box(0.34f, 0.30f, 0.14f, half - 0.60f, 1.12f, 0.06f, white.Darkened(0.1f));
            walls[i].Disc(0.08f, 0.05f, half - 0.60f, 1.12f, 0.15f, i == 0 ? k.Water : clip, 12);
            foreach (float s in Sides) walls[i].Box(0.05f, 0.72f, 0.05f, half - 0.60f + s * 0.09f, 1.62f, 0.04f, s > 0 ? k.Water : k.Steel);
        }
        // the tank lying on two saddles, its stripe, straps, a gauge that glows, the pipe down to the room
        float tz = -0.28f, ty = h + 0.42f, len = w - 1.25f;
        p.Cyl(0.34f, len, 0, ty, tz, white, new Vector3(0, 0, 90), seg: 22);
        foreach (float s in Sides)
        {
            p.Mesh(new SphereMesh { Radius = 0.34f, Height = 0.26f, IsHemisphere = true, RadialSegments = 22, Rings = 5 }, new Transform3D(Basis.FromEuler(new Vector3(0, 0, -s * Mathf.Pi / 2)), new Vector3(s * len / 2, ty, tz)), white);
            p.Box(0.14f, 0.30f, 0.62f, s * len * 0.30f, h + 0.13f, tz, f);
            p.Cyl(0.355f, 0.08f, s * len * 0.30f, ty, tz, f, new Vector3(0, 0, 90), seg: 22);
            p.Box(0.10f, 0.08f, 0.08f, s * len * 0.30f, ty + 0.36f, tz, clip);
        }
        p.Cyl(0.35f, 0.16f, 0, ty, tz, k.Water, new Vector3(0, 0, 90), seg: 22);
        p.Cyl(0.07f, 0.10f, len * 0.42f, ty + 0.36f, tz, k.Steel, seg: 10);
        p.Pipe(0.05f, k.Water, new Vector3(len / 2 + 0.10f, ty, tz), new Vector3(len / 2 + 0.26f, ty, tz), new Vector3(len / 2 + 0.26f, ty, 0.30f), new Vector3(len / 2 + 0.26f, h, 0.30f));
        // the steam's way out, a light well, the air unit
        p.Cowl(-hw + 0.66f, h, hd - 0.68f, 0.10f, 0.42f);
        p.Vent(-hw + 0.66f, h + 0.55f, hd - 0.68f, 0.10f);
        p.Skylight(0.18f, h, hd - 0.72f, 0.80f, 0.46f);
        p.Layer = KitParts.Layers.Body;
    }

    /// <summary>A round-backed module after pressure_shell.png: lapped shells held down by orange straps with their ratchets, a raised plate on each end, on the
    /// same dark foot as the square rooms. Gives back its two end walls (east, west; or north, south when it runs that way: turned with the rest).</summary>
    private static KitParts.Wall[] StrappedHull(KitParts p, float w, float d, float h, int straps)
    {
        p.Layer = KitParts.Layers.Roof;
        Color white = ViewStyle.HullWhite, f = ViewStyle.HullFrame, clip = ViewStyle.HullBand;
        if (d > w) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);
        float len = Mathf.Max(w, d) + 0.04f, across = Mathf.Min(w, d) + 0.04f, r = Mathf.Min(h - 1.25f, across * 0.40f);
        void Shell(float at, float wide, float proud, float grow, Color c)
        {
            var (profile, normals) = HullProfile(across + 2 * grow, 0.14f, h + grow, r + grow, 10);
            p.Mesh(Extrude(profile, normals, wide, proud), new Transform3D(Basis.Identity, new Vector3(at, 0, 0)), c);
        }
        p.Mesh(CutBox((len / 2 + 0.05f, across / 2 + 0.05f, 0.05f, 0f), (len / 2 + 0.05f, across / 2 + 0.05f, 0.05f, 0.16f), (len / 2, across / 2, 0.05f, 0.20f)), Transform3D.Identity, f);
        Shell(0, len, 0, 0, white);
        // the laps: a wide middle shell over two outer ones, a dark lip where each ends
        Shell(0, len * 0.46f, 0.045f, 0, white);
        foreach (float s in Sides)
        {
            Shell(s * len * 0.232f, 0.05f, 0.060f, 0, white.Darkened(0.35f));
            Shell(s * (len / 2 - 0.11f), 0.16f, 0.055f, 0, f);
            Shell(s * (len / 2 - 0.26f), 0.12f, 0.030f, 0, p.Accent);
        }
        for (int i = 0; i < straps; i++)
        {
            float x = (straps == 1 ? 0 : -len * 0.15f + len * 0.30f * i / (straps - 1));
            Shell(x, 0.13f, 0.070f, 0, clip);
            foreach (float s in Sides)
            {
                p.Box(0.20f, 0.26f, 0.10f, x, 0.92f, s * (across / 2 + 0.08f), f);
                p.Box(0.12f, 0.10f, 0.14f, x, 0.98f, s * (across / 2 + 0.10f), clip.Darkened(0.25f));
                p.Box(0.24f, 0.08f, 0.14f, x, 0.24f, s * (across / 2 + 0.06f), f);
            }
        }
        // the ends: a plate raised on each, a rib round it
        foreach (var (grow, thick, c) in new[] { (-0.20f, 0.03f, white.Darkened(0.30f)), (-0.25f, 0.05f, white) })
            foreach (float s in Sides) Shell(s * (len / 2 + thick / 2 - 0.01f), thick, 0, grow, c);
        return [new KitParts.Wall(p, 90, len / 2 + 0.04f), new KitParts.Wall(p, 270, len / 2 + 0.04f), new KitParts.Wall(p, 0, across / 2), new KitParts.Wall(p, 180, across / 2)];
    }

    /// <summary>The gym from outside: the strapped shell, two big extractor fans on its back (it is a warm room), slot windows along the curve.</summary>
    private static void GymHull(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        var k = ViewStyle.Kit;
        var walls = StrappedHull(p, w, d, h, 2);
        float hw = Mathf.Max(w, d) / 2, hd = Mathf.Min(w, d) / 2;
        for (int i = 0; i < 2; i++)
        {
            walls[i].Glass(0.40f, 0.40f, -hd + 0.85f, 1.60f);
            walls[i].Grille(0.42f, 0.50f, hd - 0.86f, 1.55f);
            walls[i].Bars(0.50f, 0.13f, hd - 0.86f, 0.95f, 0.02f);
        }
        for (int i = 2; i < 4; i++) foreach (float s in Sides) walls[i].Glass(0.62f, 0.26f, s * (hw - 0.95f), 1.36f);
        // the fans in their housings, and the duct between them
        foreach (float s in Sides)
        {
            float x = s * (hw - 1.02f);
            p.Box(0.98f, 0.12f, 0.90f, x, h + 0.02f, 0, f);
            p.Cyl(0.42f, 0.26f, x, h + 0.18f, 0, white, topR: 0.38f, seg: 22); p.Cyl(0.40f, 0.05f, x, h + 0.32f, 0, f, seg: 22); p.Cyl(0.34f, 0.02f, x, h + 0.35f, 0, WorksBlack, seg: 22);
            for (int i = 0; i < 4; i++) p.Turned(0.66f, 0.02f, 0.05f, new Vector3(x, h + 0.365f, 0), i * 45, k.Steel);
            p.Cyl(0.09f, 0.05f, x, h + 0.38f, 0, clip, seg: 12);
        }
        p.Box(0.52f, 0.20f, 0.30f, 0, h + 0.12f, 0, white.Darkened(0.1f)); p.Box(0.06f, 0.22f, 0.32f, 0, h + 0.12f, 0, f);
        p.Cyl(0.02f, 1.0f, 0.12f, h + 0.55f, -0.42f, k.Steel, seg: 6); p.Lamp(0.05f, 0.12f, h + 1.08f, -0.42f, ViewStyle.Command.Beacon);
        p.Layer = KitParts.Layers.Body;
        p.Turn = Basis.Identity;
    }

    /// <summary>The crew quarters on the 3 m steps: a long strapped barrel, higher than the rooms beside it. Two double bunks (one along the north wall, one across the east end), the
    /// table in the middle, the galley and a desk on the north wall; every door spot free.</summary>
    private static void QuartersRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        const float t = KitWallT; float y = KitFloorM, hw = w / 2, hd = d / 2, north = -hd + t + 0.04f;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        p.Bunks(new Vector3(3f, y, north + 0.48f), 90f);
        p.Bunks(new Vector3(hw - t - 0.54f, y, 0), 0f);
        LongTable(new Fit(p.Inside, new Vector3(0, y, 0), 0), 1.4f, 0.8f, 1);
        foreach (float z in Sides) foreach (float x in Sides) p.Seat(new Vector3(x * 0.4f, y, z * 0.75f), z > 0 ? 180f : 0f);
        GalleyRun(new Fit(p.Inside, new Vector3(0, y, north), 0), 1.75f);
        WorkDesk(new Fit(p.Inside, new Vector3(-3f, y, north), 0), 1.4f);
        Lockers(new Fit(p.Inside, new Vector3(3f, y, hd - t - 0.04f), 180), 1.4f, 1.1f, p.Accent);
        Lockers(new Fit(p.Inside, new Vector3(-hw + t + 0.04f, y, 0), 90), 1.2f, 1.6f, p.Accent);
        Planter(new Fit(p.Inside, new Vector3(-3f, y, hd - t - 0.36f), 0), 0.55f, 0.8f);
        p.Floor = (new Vector3(-3f, 0, 0), 0.7f);

        var walls = StrappedHull(p, w, d, h, 3);
        foreach (int i in new[] { 0, 1 }) { walls[i].Glass(0.55f, 0.42f, 0, 2.55f); walls[i].Grille(0.42f, 0.40f, 1.1f, 2.45f); }
        for (int i = 2; i < 4; i++) foreach (float x in new[] { -4.6f, -2.9f, 2.9f, 4.6f }) walls[i].Glass(0.46f, 0.36f, x, 1.45f);
        // on its back what it always had: the two tanks, a panel to the sun, the air unit
        foreach (float s in Sides)
        {
            float z = s * 0.34f, x = -2.9f;
            p.Cyl(0.27f, 1.5f, x, h + 0.30f, z, white, new Vector3(0, 0, 90), seg: 20);
            p.Cyl(0.28f, 0.12f, x + 0.3f, h + 0.30f, z, s > 0 ? k.Water : f, new Vector3(0, 0, 90), seg: 20);
            foreach (float e in Sides) p.Box(0.10f, 0.22f, 0.62f, x + e * 0.5f, h + 0.08f, z, f);
        }
        p.AirUnit(3.6f, h, 0, 0.62f);
        p.Box(1.7f, 0.05f, 1.5f, 1.2f, h + 0.26f, 0, f); p.Box(1.62f, 0.03f, 1.42f, 1.2f, h + 0.295f, 0, new Color(0.07f, 0.09f, 0.22f, HullLook.Glass));
        foreach (float a in Sides) foreach (float b in Sides) p.Box(0.05f, 0.28f, 0.05f, 1.2f + a * 0.75f, h + 0.10f, b * 0.6f, k.Steel);
        for (int i = 1; i < 4; i++) p.Box(0.02f, 0.035f, 1.42f, 1.2f - 0.81f + i * 0.405f, h + 0.296f, 0, white.Darkened(0.3f));
        p.Layer = KitParts.Layers.Body;
        CutOpen(p, CutSpec.Strapped(w, d, h) with { Deck = new Color(0.50f, 0.50f, 0.49f) }, (on, _) =>
        {
            // along the north wall x runs east, along the south one west
            Window(on.N, -3.35f, 1.62f); Window(on.N, -2.55f, 1.62f); Window(on.S, 3f, 1.62f); Window(on.S, 0, 1.62f); Window(on.W, 0, 1.75f);
            Shelf(on.N, 0, 1.45f, 1.30f, 3); Festoon(on.N, -5.4f, 5.4f, 2.42f, 0.12f);
            Picture(on.S, -3.4f, 1.66f, 0.52f, 0.38f, new Color(0.66f, 0.30f, 0.16f, HullLook.Matte), new Color(0.86f, 0.56f, 0.34f, HullLook.Matte));
            Extinguisher(on.S, 0.75f, 1.35f);
            foreach (float up in new[] { BunkLowM, BunkHighM })
            {
                on.N.Box(0.40f, 0.02f, 0.12f, 3.35f, up + 0.55f, 0.07f, FitTop); on.N.Box(0.15f, 0.035f, 0.04f, 3.65f, up + 0.55f, 0.05f, RoomGlow); on.N.Box(0.16f, 0.12f, 0.006f, 2.7f, up + 0.46f, 0.012f, up > 1 ? RoomBlue : RoomRed);
                on.E.Box(0.40f, 0.02f, 0.12f, 0.35f, up + 0.55f, 0.07f, FitTop); on.E.Box(0.15f, 0.035f, 0.04f, 0.65f, up + 0.55f, 0.05f, RoomGlow); on.E.Box(0.12f, 0.15f, 0.006f, -0.3f, up + 0.48f, 0.012f, FitPaper);
            }
            return [(new(0, 1.5f, -hd + 0.7f), 1.2f, Warm * 0.7f), (new(3.5f, 1.0f, -hd + 0.6f), 0.9f, Warm * 0.9f), (new(3.5f, 2.0f, -hd + 0.6f), 0.9f, Warm * 0.8f), (new(hw - 0.6f, 1.0f, 0.6f), 0.9f, Warm * 0.9f), (new(hw - 0.6f, 2.0f, 0.6f), 0.9f, Warm * 0.8f),
                    (new(-3f, 1.2f, -hd + 0.8f), 1.0f, Cool * 0.8f)];
        });
    }

    /// <summary>The common room from outside: the square box with a wide glass lantern in the middle of its roof, over the table everybody eats at. It is the
    /// room that shines at night. Benches of stone-filled planters stand by its walls.</summary>
    private static void CommonHull(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand;
        var walls = p.CabinHull(w, d, h, cut: 0.42f, brow: 0.36f);
        float hw = w / 2, hd = d / 2;
        for (int i = 0; i < 4; i++)
        {
            float half = i % 2 == 0 ? hw : hd;
            foreach (float s in Sides) walls[i].Glass(0.92f, 0.62f, s * (half - 1.12f), 1.62f);
            foreach (float s in Sides) walls[i].Box(0.04f, 0.62f, 0.09f, s * (half - 1.12f), 1.62f, 0.03f, f);
        }
        // the lantern: a white kerb, eight leaning panes between dark bars, a round pane in its crown
        const float r = 1.28f, rise = 0.62f, crown = 0.62f;
        p.Mesh(Prism(8, false, (r + 0.22f, h - 0.02f), (r + 0.22f, h + 0.12f), (r + 0.04f, h + 0.20f), (r - 0.10f, h + 0.20f)), Transform3D.Identity, white);
        p.Windows.Add((Prism(8, false, (r, h + 0.18f), (crown, h + 0.18f + rise), (0, h + 0.18f + rise)), Transform3D.Identity, ViewStyle.KitWindowGlass));
        for (int i = 0; i < 8; i++)
        {
            Vector3 a = Radial(i * 45 + 22.5f), b = Radial(i * 45 + 67.5f);
            p.Beam(a * r + Vector3.Up * (h + 0.18f), a * crown + Vector3.Up * (h + 0.18f + rise), 0.085f, white.Darkened(0.1f));
            p.Beam(a * crown + Vector3.Up * (h + 0.18f + rise), b * crown + Vector3.Up * (h + 0.18f + rise), 0.09f, f);
            p.Beam(a * r + Vector3.Up * (h + 0.21f), b * r + Vector3.Up * (h + 0.21f), 0.08f, f);
            p.Turned(0.13f, 0.10f, 0.10f, a * (r + 0.12f) + Vector3.Up * (h + 0.19f), i * 45 + 22.5f, i % 2 == 0 ? clip : f);
        }
        // in the roof's corners: an air unit, a vent, a dish for letters home, a locker
        p.AirUnit(-hw + 0.98f, h, -hd + 0.98f, 0.58f);
        p.Cowl(hw - 0.92f, h, -hd + 0.92f, 0.10f, 0.40f);
        p.Trunk(0.52f, 0.20f, 0.34f, hw - 0.98f, h, hd - 0.92f, white.Darkened(0.16f), 45);
        float dx = -hw + 0.95f, dz = hd - 0.95f;
        p.Cyl(0.04f, 0.42f, dx, h + 0.21f, dz, k.Steel, seg: 8); p.Cyl(0.08f, 0.12f, dx, h + 0.46f, dz + 0.04f, white, new Vector3(48, 0, 0), topR: 0.30f, seg: 18);
        // planters either side of the south hatch, rocks from the plain in them
        foreach (float s in Sides)
        {
            float x = s * (hw - 1.15f), z = hd + 0.26f;
            p.Box(1.05f, 0.30f, 0.38f, x, 0.15f, z, f); p.Box(0.97f, 0.05f, 0.30f, x, 0.29f, z, WorksSoil);
            for (int i = 0; i < 4; i++) { float q = 0.10f + 0.05f * ((i * 3) % 4) / 3f; p.Box(q * 1.3f, q, q, x - 0.34f + i * 0.23f, 0.32f + q * 0.3f, z + (i % 2 - 0.5f) * 0.08f, HullLook.Dull(i % 2 == 0 ? new Color(0.42f, 0.30f, 0.25f) : new Color(0.55f, 0.38f, 0.29f)), new Vector3(i * 25, i * 47, i * 31)); }
        }
        p.Layer = KitParts.Layers.Body;
    }

    /// <summary>The grow module from outside: the strapped shell, long slots down both sides where the violet light of its racks shows, the feed tank and its
    /// lines on its back, a heat box with two fans.</summary>
    private static void GrowHull(KitParts p, float w, float d, float h)
    {
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, steel = ViewStyle.Kit.Steel;
        float hw = Mathf.Max(w, d) / 2, hd = Mathf.Min(w, d) / 2;
        var walls = StrappedHull(p, w, d, h, hw > 3 ? 3 : 2);
        for (int i = 0; i < 2; i++)
        {
            walls[i].Grille(0.44f, 0.50f, -hd + 0.86f, 1.55f); walls[i].Bars(0.50f, 0.13f, -hd + 0.86f, 0.95f, 0.02f);
            walls[i].Box(0.42f, 0.56f, 0.08f, hd - 0.86f, 1.50f, 0.03f, white.Darkened(0.10f)); walls[i].Box(0.28f, 0.18f, 0.02f, hd - 0.86f, 1.60f, 0.08f, new Color(0.18f, 0.40f, 0.24f, 0.12f)); walls[i].Disc(0.04f, 0.04f, hd - 0.86f, 1.36f, 0.08f, p.Accent, 10);
        }
        // the slots: a dark frame proud of the shell, the light behind it, bars across
        float slot = hw - 1.35f;
        for (int i = 2; i < 4; i++)
            foreach (float s in Sides)
            {
                float x = s * (0.80f + slot / 2);
                walls[i].Box(slot + 0.12f, 0.44f, 0.16f, x, 1.34f, 0.04f, f);
                p.Windows.Add((new BoxMesh { Size = new Vector3(slot, 0.30f, 0.05f) }, new Transform3D(p.Turn, Vector3.Zero) * new Transform3D(new Basis(Vector3.Up, i == 2 ? 0 : Mathf.Pi), new Vector3((i == 2 ? 1 : -1) * x, 1.34f, (i == 2 ? 1 : -1) * (hd + 0.13f))), FoodLed.Darkened(0.35f)));
                int bars = Math.Max(2, (int)(slot / 0.45f)); for (int n = 1; n < bars; n++) walls[i].Box(0.035f, 0.32f, 0.03f, x - slot / 2 + slot * n / bars, 1.34f, 0.14f, f);
                walls[i].Box(slot + 0.2f, 0.05f, 0.24f, x, 1.60f, 0.07f, white);
            }
        // on its back: the feed tank in its straps, green for food, the line to the heat box and its two fans
        float tx = -hw + 1.30f, bx = hw - 1.15f, len = Mathf.Min(1.3f, hw - 0.9f);
        p.Cyl(0.30f, len, tx, h + 0.30f, 0, white, new Vector3(0, 0, 90), seg: 20); p.Cyl(0.31f, 0.14f, tx, h + 0.30f, 0, p.Accent, new Vector3(0, 0, 90), seg: 20);
        foreach (float s in Sides)
        {
            p.Mesh(new SphereMesh { Radius = 0.30f, Height = 0.22f, IsHemisphere = true, RadialSegments = 20, Rings = 4 }, new Transform3D(Basis.FromEuler(new Vector3(0, 0, -s * Mathf.Pi / 2)), new Vector3(tx + s * len / 2, h + 0.30f, 0)), white);
            p.Box(0.12f, 0.26f, 0.56f, tx + s * len * 0.32f, h + 0.08f, 0, f); p.Cyl(0.315f, 0.06f, tx + s * len * 0.32f, h + 0.30f, 0, f, new Vector3(0, 0, 90), seg: 20);
        }
        p.Box(1.24f, 0.10f, 1.30f, bx, h + 0.02f, 0, f); p.Box(1.12f, 0.36f, 1.16f, bx, h + 0.22f, 0, white);
        foreach (float s in Sides)
        {
            p.Cyl(0.24f, 0.06f, bx, h + 0.43f, s * 0.29f, f, seg: 18); p.Cyl(0.20f, 0.02f, bx, h + 0.47f, s * 0.29f, WorksBlack, seg: 18); for (int i = 0; i < 3; i++) p.Turned(0.38f, 0.02f, 0.03f, new Vector3(bx, h + 0.485f, s * 0.29f), i * 60, steel);
            p.Box(0.09f, 0.10f, 0.03f, bx + s * 0.40f, h + 0.26f, 0.585f, clip);
        }
        for (int i = 0; i < 4; i++) p.Box(0.50f, 0.03f, 0.03f, bx, h + 0.12f + i * 0.065f, 0.585f, f);
        p.Pipe(0.04f, p.Accent.Darkened(0.1f), new Vector3(tx + len / 2 + 0.10f, h + 0.24f, 0.1f), new Vector3(0, h + 0.10f, 0.1f), new Vector3(bx - 0.5f, h + 0.10f, 0.1f));
        p.Layer = KitParts.Layers.Body;
        p.Turn = Basis.Identity;
    }

    /// <summary>What the greenhouses under soil carry where they are not soil: windows, ribs and grilles on both ends, and struts along the foot of the bank.</summary>
    private static void GreenTrim(KitParts p, float length, float span, Func<float, float> roofAt, bool alongX)
    {
        Color f = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, steel = ViewStyle.Kit.Steel;
        var keep = p.Layer; p.Layer = KitParts.Layers.Roof;
        if (!alongX) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);
        KitParts.Wall[] ends = [new KitParts.Wall(p, 90, length / 2 + 0.01f), new KitParts.Wall(p, 270, length / 2 + 0.01f)];
        float pitch = span > 12 ? 1.95f : 1.18f;
        foreach (var end in ends)
        {
            for (float x = pitch * (span > 12 ? 1.0f : 1.18f); x < span / 2 - 0.55f; x += pitch)
                foreach (float s in Sides)
                {
                    float tall = Mathf.Min(roofAt(x + 0.42f) - 0.34f - 1.30f, 1.05f); if (tall < 0.28f) continue;
                    if ((int)(x / pitch) % 3 == 2) end.Grille(0.86f, tall, s * x, 1.30f + tall / 2); else end.Glass(span > 12 ? 1.2f : 0.78f, tall, s * x, 1.30f + tall / 2);
                }
            for (float x = pitch * (span > 12 ? 1.5f : 0.68f); x < span / 2 - 0.4f; x += pitch)
                foreach (float s in Sides)
                {
                    float head = roofAt(x) - 0.12f; if (head < 1.6f) continue;
                    end.Box(0.10f, head - 1.24f, 0.12f, s * x, (head + 1.24f) / 2, 0.02f, white.Darkened(0.16f)); end.Box(0.13f, 0.14f, 0.05f, s * x, head - 0.22f, 0.08f, clip);
                }
            float crown = roofAt(0);
            end.Disc(span > 12 ? 0.62f : 0.34f, 0.08f, 0, crown - (span > 12 ? 0.95f : 0.62f), 0.02f, f, 24);
            for (int i = 0; i < 3; i++) end.Box(span > 12 ? 1.05f : 0.56f, 0.045f, 0.05f, 0, crown - (span > 12 ? 0.95f : 0.62f), 0.075f, steel, rollDeg: i * 60);
            end.Disc(0.09f, 0.06f, 0, crown - (span > 12 ? 0.95f : 0.62f), 0.10f, clip, 12);
        }
        int struts = Math.Max(3, (int)(length / 2.4f));
        for (int i = 0; i <= struts; i++)
        {
            float x = (length - 0.7f) * (i / (float)struts - 0.5f); if (Mathf.Abs(x) < 0.9f) continue;
            foreach (float s in Sides)
            {
                p.Box(0.13f, 1.30f, 0.12f, x, 0.65f, s * (span / 2 + 0.05f), f); p.Box(0.17f, 0.16f, 0.16f, x, 1.10f, s * (span / 2 + 0.06f), clip);
                p.Beam(new Vector3(x, 0.92f, s * (span / 2 + 0.06f)), new Vector3(x, 0.05f, s * (span / 2 + 0.42f)), 0.06f, steel); p.Box(0.22f, 0.04f, 0.22f, x, 0.02f, s * (span / 2 + 0.42f), f);
            }
        }
        p.Turn = Basis.Identity; p.Layer = keep;
    }
}
