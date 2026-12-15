namespace MarsColony.View.Models;

/// The airlock (asset pass 3, Ivo 2026-12-06: "it looks like a small outhouse somewhere in eastern Europe; make a proper model").
public static partial class Models
{
    // the vessel, model frame (x along the 4 m, -z north, the front): the equipment lock (west) and the crew lock (east), both lying along x
    private const float LockAxisY = 1.8f, LockR = 1.42f, CrewAxisY = 1.65f, CrewR = 1.1f, LockJointX = 0.5f, LockFloorY = 0.75f;
    private const float HatchX = 1.27f;   // the outer hatch's middle, on the crew lock's south side

    public static Vector3 LockLightAt(int tier) => tier switch
    {
        >= 3 => new Vector3((0.62f + 1.95f) / 2, 1.93f, 2.05f),   // over the suitlock's outer hatch
        2 => new Vector3((0.62f + 1.95f) / 2, 2.57f, 2.1f),        // under the porch's fascia, where the canopy does not hide it
        _ => new Vector3(HatchX, 2.43f, 1.34f),                     // over the outer hatch
    };

    private static readonly Dictionary<(int, int), ArrayMesh> LockLights = new();

    public static ArrayMesh LockLight(int tier, int state)
    {
        tier = Math.Clamp(tier, 1, 3);
        if (LockLights.TryGetValue((tier, state), out var mesh)) return mesh;
        var colour = ViewStyle.Lock.Light[Math.Clamp(state, 0, 2)];
        var at = LockLightAt(tier);
        var parts = new List<(Mesh, Transform3D, Color)>
        {
            (new BoxMesh { Size = new Vector3(0.46f, 0.09f, 0.06f) }, new Transform3D(Basis.Identity, at), colour),
            (new SphereMesh { Radius = 0.1f, Height = 0.12f, IsHemisphere = true, RadialSegments = 10, Rings = 3 }, new Transform3D(Basis.Identity, at + new Vector3(0.38f, 0.02f, -0.06f)), colour),
        };
        return LockLights[(tier, state)] = MeshMerge.Build(parts);
    }

    private static void AirlockLock(KitParts p, float w, float d, float h)
    {
        p.Turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        p.FloorY = LockFloorY;
        p.LockInside();
        p.Layer = KitParts.Layers.Body;
        p.LockSkid();
        if (p.Tier >= 2) p.Paving(Mathf.Max(w, d), Mathf.Min(w, d), rows: 2);
        p.LockHatch(p.Tier);
        p.LockSuitports(p.Tier);
        p.Layer = KitParts.Layers.Roof;
        p.LockVessel(p.Tier);
        p.Layer = KitParts.Layers.Body;
        p.Turn = Basis.Identity;
    }

    private sealed partial class KitParts
    {
        public float FloorY = KitFloorM;   // the crew's floor (the airlock's sits up in its vessel)

        public void LockVessel(int tier)
        {
            var k = ViewStyle.Kit;
            var hull = ViewStyle.HullWhite;
            var along = new Vector3(0, 0, 90);
            const float x0 = -1.85f, x1 = 1.85f;
            // the equipment lock: west cap, shell to the joint
            Cyl(LockR, LockJointX - x0, (x0 + LockJointX) / 2, LockAxisY, 0, hull, along, seg: 32);
            Cyl(LockR, 0.15f, x0 - 0.075f, LockAxisY, 0, hull, new Vector3(0, 0, -90), topR: LockR - 0.25f, seg: 32);
            // the crew lock: narrower, to the east cap
            Cyl(CrewR, x1 - LockJointX, (LockJointX + x1) / 2, CrewAxisY, 0, hull, along, seg: 28);
            Cyl(CrewR, 0.15f, x1 + 0.075f, CrewAxisY, 0, hull, new Vector3(0, 0, 90), topR: CrewR - 0.2f, seg: 28);
            // the joint: the bulkhead ring with the inner hatch, proud of both
            Cyl(LockR + 0.07f, 0.24f, LockJointX, LockAxisY, 0, k.Steel, along, seg: 32);
            Cyl(LockR + 0.09f, 0.06f, LockJointX - 0.15f, LockAxisY, 0, k.Dark.Lightened(0.15f), along, seg: 32);
            // ribs
            foreach (float x in new[] { x0 + 0.06f, -0.75f })
                Cyl(LockR + 0.03f, 0.08f, x, LockAxisY, 0, hull.Darkened(0.1f), along, seg: 32);
            Cyl(CrewR + 0.03f, 0.08f, x1 - 0.06f, CrewAxisY, 0, hull.Darkened(0.1f), along, seg: 28);
            // the blue bands (model target), each with the category's teal stripe on its inner side
            var lk = ViewStyle.Lock;
            Cyl(LockR + 0.05f, 0.42f, -1.3f, LockAxisY, 0, lk.Band, along, seg: 32);
            Cyl(LockR + 0.05f, 0.2f, -0.92f, LockAxisY, 0, Accent, along, seg: 32);
            Cyl(CrewR + 0.05f, 0.3f, 1.62f, CrewAxisY, 0, lk.Band, along, seg: 28);
            Cyl(CrewR + 0.05f, 0.14f, 1.37f - 0.0f, CrewAxisY, 0, Accent, along, seg: 28);
            // a porthole on the equipment lock's south side, toward the camera (hooded from T2)
            {
                float a = Mathf.DegToRad(12f);
                var n = new Vector3(0, Mathf.Sin(a), Mathf.Cos(a));
                Porthole(new Vector3(-0.35f, LockAxisY, 0) + n * LockR, n, 0.2f, hood: tier >= 2);
            }
            float top = LockAxisY + LockR;
            // the depress pump on the roof: a box with a grille toward the camera, the vent stack beside it, a whip
            Box(0.8f, 0.36f, 0.7f, -1.05f, top + 0.12f, 0, hull);
            for (int i = 0; i < 4; i++) Box(0.05f, 0.22f, 0.04f, -1.32f + i * 0.18f, top + 0.13f, 0.36f, k.Dark);
            Cyl(0.09f, 0.5f, -0.3f, top + 0.2f, -0.25f, k.Steel, seg: 10);
            Cyl(0.13f, 0.06f, -0.3f, top + 0.47f, -0.25f, k.Dark, seg: 10);
            Cyl(0.025f, 1.0f, -1.55f, top + 0.75f, -0.3f, k.Steel, seg: 4);
            // T3: the dust filter canisters (a scroll filter on the return air), on a cradle behind the pump
            if (tier >= 3)
            {
                Box(0.9f, 0.08f, 0.7f, -0.05f, top - 0.02f, 0.05f, k.Dark.Lightened(0.1f));
                foreach (float z in new[] { -0.15f, 0.25f })
                {
                    Cyl(0.17f, 0.85f, -0.05f, top + 0.2f, z, hull, along, seg: 14);
                    Cyl(0.18f, 0.1f, -0.38f, top + 0.2f, z, lk.Band, along, seg: 14);
                }
            }
            // the flood lamp over the steps, on a bracket from the crew lock (warm, unshaded; it goes with the roof)
            float crewTop = CrewAxisY + CrewR;
            Box(0.06f, 0.32f, 0.06f, HatchX - 0.45f, crewTop + 0.1f, 0.55f, k.Dark);
            LampBox(0.26f, 0.1f, 0.18f, HatchX - 0.45f, crewTop + 0.28f, 0.62f, ViewStyle.Hab.Porch, new Vector3(-25, 0, 0));
        }

        public void LockSkid()
        {
            var k = ViewStyle.Kit;
            const float railZ = 0.85f, railY = 0.3f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(3.6f, 0.14f, 0.14f, 0, railY, s * railZ, k.Dark.Lightened(0.1f));
                foreach (float x in new[] { -1.55f, 1.55f })
                {
                    Box(0.16f, railY, 0.16f, x, railY / 2, s * railZ, k.Dark.Lightened(0.1f));
                    Box(0.48f, 0.06f, 0.48f, x, 0.03f, s * railZ, k.Dark);
                    for (int i = 0; i < 3; i++) Box(0.1f, 0.065f, 0.49f, x - 0.15f + i * 0.15f, 0.035f, s * railZ, ViewStyle.Lock.Hazard);
                }
                // saddles: short under the wide equipment lock, tall under the crew lock
                float under = LockAxisY - Mathf.Sqrt(LockR * LockR - railZ * railZ);
                foreach (float x in new[] { -1.3f, -0.1f })
                    Box(0.3f, under - railY, 0.18f, x, (railY + under) / 2, s * railZ * 0.97f, k.Dark.Lightened(0.2f));
                float crewUnder = CrewAxisY - Mathf.Sqrt(Mathf.Max(0.01f, CrewR * CrewR - 0.55f * 0.55f));
                Box(0.3f, crewUnder - railY, 0.16f, 1.25f, (railY + crewUnder) / 2, s * 0.55f, k.Dark.Lightened(0.2f));
            }
            foreach (float x in new[] { -1.55f, 0.2f, 1.55f }) Box(0.12f, 0.12f, 2 * railZ, x, railY, 0, k.Dark.Lightened(0.1f));
        }

        public void LockHatch(int tier)
        {
            var k = ViewStyle.Kit;
            var lk = ViewStyle.Lock;
            var hull = ViewStyle.HullWhite;
            // the housing: from inside the crew lock out to z 1.25
            const float hx0 = 0.75f, hx1 = 1.8f, hz1 = 1.25f, hy0 = 0.62f, hy1 = 2.5f;
            Box(hx1 - hx0, hy1 - hy0, hz1 - 0.35f, HatchX, (hy0 + hy1) / 2, (0.35f + hz1) / 2, hull.Darkened(0.04f));
            Box(hx1 - hx0 + 0.06f, 0.08f, hz1 - 0.3f, HatchX, hy1 + 0.04f, (0.35f + hz1) / 2, lk.Band);   // a blue cap
            if (tier < 3) HatchFace(HatchX, hz1, 0.78f);
            else
            {
                // the inner (old outer) hatch now opens into the suitlock: the printed chamber in front of it, x 0.62..1.95, z 1.25..2.0 (its south
                // face 0.5 m past the footprint, as the steps were), print layers, a slot window, its own outer hatch toward the camera
                const float sx0 = 0.62f, sx1 = 1.95f, sz1 = 1.98f, sh = 2.62f;
                var print = HullLook.Dull(ViewStyle.Hab.Print);
                var print2 = HullLook.Dull(ViewStyle.Hab.Print.Lightened(0.07f));
                for (int layer = 0; layer < 9; layer++)
                {
                    float y = sh / 9 * (layer + 0.5f), t = sh / 9;
                    var c = layer % 2 == 0 ? print : print2;
                    Box(0.2f, t, sz1 - hz1, sx0 + 0.1f, y, (hz1 + sz1) / 2, c);
                    Box(0.2f, t, sz1 - hz1, sx1 - 0.1f, y, (hz1 + sz1) / 2, c);
                    float side = (sx1 - sx0 - 0.9f) / 2;
                    if (y < 0.28f || y > 2.15f) Box(sx1 - sx0, t, 0.22f, (sx0 + sx1) / 2, y, sz1 - 0.11f, c);   // under the sill and over the door
                    else foreach (float s in new[] { -1f, 1f }) Box(side, t, 0.22f, (sx0 + sx1) / 2 + s * (0.45f + side / 2), y, sz1 - 0.11f, c);
                }
                Box(sx1 - sx0 + 0.1f, 0.14f, sz1 - hz1 + 0.12f, (sx0 + sx1) / 2, sh + 0.07f, (hz1 + sz1) / 2, print2);   // the lid
                Box(sx1 - sx0 + 0.14f, 0.1f, 0.12f, (sx0 + sx1) / 2, sh - 0.1f, sz1 + 0.01f, lk.Band);   // its blue band, toward the camera
                Windows.Add((new BoxMesh { Size = new Vector3(0.06f, 0.9f, 0.18f) }, T(sx1 + 0.005f, 1.45f, (hz1 + sz1) / 2, default), k.Dark));
                HatchFace((sx0 + sx1) / 2, sz1, 0.28f);
            }
            float face = tier >= 3 ? 1.98f : hz1, sill = tier >= 3 ? 0.28f : 0.78f, hx = tier >= 3 ? (0.62f + 1.95f) / 2 : HatchX;
            // the landing and the steps down to the ground, toward the camera; stringers either side, a yellow rail on the east
            int steps = Math.Max(1, (int)Mathf.Round(sill / 0.26f));
            float landD = tier >= 3 ? 0.35f : 0.4f;
            Box(1.0f, 0.05f, landD, hx, sill - 0.03f, face + landD / 2, lk.Grate);
            for (int i = 1; i < steps; i++)
            {
                float y = sill - 0.03f - i * sill / steps;
                Box(0.9f, 0.05f, 0.28f, hx, y, face + landD + (i - 0.5f) * 0.28f, lk.Grate);
            }
            float run = landD + (steps - 1) * 0.28f;
            foreach (float s in new[] { -1f, 1f })
            {
                Box(0.05f, 0.1f, Mathf.Sqrt(run * run + sill * sill), hx + s * 0.5f, sill / 2 - 0.03f, face + run / 2, k.Dark.Lightened(0.1f), new Vector3(Mathf.RadToDeg(Mathf.Atan2(sill, run)), 0, 0));
                if (steps > 1) Box(0.04f, 0.04f, Mathf.Sqrt(run * run + sill * sill), hx + s * 0.52f, sill / 2 + 0.85f, face + run / 2, lk.Hazard, new Vector3(Mathf.RadToDeg(Mathf.Atan2(sill, run)), 0, 0));
                if (steps > 1) Box(0.04f, 0.9f, 0.04f, hx + s * 0.52f, 0.45f + 0.02f, face + run - 0.05f, lk.Hazard);
            }
            if (tier < 2) return;
            // T2 on: the steel dust porch over the landing (tier 2), the brush and the air-shower bar, the rack of spare suits along the equipment lock
            if (tier == 2)
            {
                const float px0 = 0.62f, px1 = 1.95f, pz1 = 2.05f, ph = 2.75f;
                foreach (float x in new[] { px0, px1 })
                    Box(0.08f, ph, 0.08f, x, ph / 2, pz1, k.Steel);
                for (int i = 0; i < 6; i++)   // the corrugated canopy, falling to the camera
                    Box((px1 - px0) / 6 - 0.02f, 0.05f, pz1 - hz1 + 0.25f, px0 + (px1 - px0) * (i + 0.5f) / 6, ph + 0.05f + (i % 2) * 0.03f, (hz1 + pz1) / 2 + 0.05f, i % 2 == 0 ? k.Steel : k.Steel.Darkened(0.12f), new Vector3(-6, 0, 0));
                Box(px1 - px0 + 0.1f, 0.12f, 0.1f, (px0 + px1) / 2, ph - 0.04f, pz1, lk.Band);   // the porch's blue fascia
                // the air-shower bar on the porch's west post: a vertical pipe with nozzles, and the brush on its hose by the east post
                Cyl(0.04f, 2.0f, px0 + 0.08f, 1.3f, pz1 - 0.35f, k.Steel, seg: 6);
                for (int i = 0; i < 4; i++) Box(0.08f, 0.05f, 0.05f, px0 + 0.14f, 0.7f + i * 0.4f, pz1 - 0.35f, k.Dark);
                Box(0.1f, 0.34f, 0.1f, px1 - 0.1f, 1.25f, pz1 - 0.2f, lk.Hazard);
                Box(0.16f, 0.12f, 0.06f, px1 - 0.1f, 1.02f, pz1 - 0.2f, k.Dark);
            }
            // the suit rack outside the equipment lock (dusty suits stay outside, T2 on): a frame, two suits hanging on it facing the camera
            const float rz = 1.55f;
            Box(1.45f, 0.06f, 0.06f, -1.0f, 2.05f, rz, k.Steel);
            foreach (float x in new[] { -1.7f, -0.3f }) Box(0.06f, 2.05f, 0.06f, x, 1.025f, rz, k.Steel);
            foreach (float x in new[] { -1.7f, -0.3f }) Box(0.3f, 0.04f, 0.3f, x, 0.02f, rz, k.Dark);
            foreach (float x in new[] { -1.32f, -0.68f }) Suit(new Vector3(x, 0.12f, rz + 0.1f), 0f, helmetOn: true);
        }

        private void HatchFace(float x, float z, float sill)
        {
            var k = ViewStyle.Kit;
            var lk = ViewStyle.Lock;
            const float fw = 0.9f, fh = 1.45f;
            float yc = sill + fh / 2;
            Box(fw + 0.16f, fh + 0.16f, 0.06f, x, yc, z + 0.03f, k.Dark.Lightened(0.1f));
            Box(fw - 0.12f, fh - 0.12f, 0.05f, x, yc, z + 0.06f, lk.Hatch);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(0.05f, fh - 0.2f, 0.03f, x + s * (fw / 2 - 0.02f), yc, z + 0.075f, lk.Hazard);   // hazard edges
                Box(0.045f, Mathf.Sqrt((fw - 0.3f) * (fw - 0.3f) + (fh - 0.4f) * (fh - 0.4f)) - 0.1f, 0.025f, x, yc, z + 0.09f, lk.Hatch.Darkened(0.15f),
                    new Vector3(0, 0, s * Mathf.RadToDeg(Mathf.Atan2(fw - 0.3f, fh - 0.4f))));   // the X brace (concept art 08)
                // handrails: yellow, on standoffs either side of the frame
                Box(0.045f, 1.05f, 0.045f, x + s * (fw / 2 + 0.2f), yc + 0.05f, z + 0.14f, lk.Hazard);
                foreach (float dy in new[] { -0.42f, 0.52f }) Box(0.04f, 0.04f, 0.12f, x + s * (fw / 2 + 0.2f), yc + dy, z + 0.08f, k.Dark);
            }
            Cyl(0.13f, 0.05f, x, yc, z + 0.11f, k.Steel, new Vector3(90, 0, 0), seg: 12);   // the hand wheel
            Box(0.06f, 0.24f, 0.04f, x, yc, z + 0.13f, k.Steel);
            // the gauge and the cycle panel west of the hatch: a dial and a small screen
            Box(0.24f, 0.36f, 0.05f, x - fw / 2 - 0.42f, yc + 0.15f, z + 0.03f, k.Dark);
            Cyl(0.07f, 0.03f, x - fw / 2 - 0.42f, yc + 0.24f, z + 0.06f, k.White, new Vector3(90, 0, 0), seg: 12);
            Windows.Add((new BoxMesh { Size = new Vector3(0.14f, 0.08f, 0.02f) }, T(x - fw / 2 - 0.42f, yc + 0.05f, z + 0.065f, default), k.Dark));
            // the status light's housing over the frame (the light is the instance's node, see LockLight)
            Box(0.56f, 0.15f, 0.1f, x, sill + fh + 0.2f, z + 0.03f, k.Dark);
        }

        public void LockSuitports(int tier)
        {
            var k = ViewStyle.Kit;
            var lk = ViewStyle.Lock;
            const float portY = 1.4f;
            var ports = new[] { (-1.55f, LockAxisY, LockR), (-0.95f, LockAxisY, LockR), (0.95f, CrewAxisY, CrewR), (1.52f, CrewAxisY, CrewR) };
            for (int i = 0; i < ports.Length; i++)
            {
                var (x, axis, r) = ports[i];
                float dy = portY - axis, zz = -Mathf.Sqrt(r * r - dy * dy);
                var n = new Vector3(0, dy / r, zz / r);   // the hull's outward normal there
                var face = new Basis(Vector3.Right, n, Vector3.Right.Cross(n)).Orthonormalized();
                var keep = Layer;
                Layer = Layers.Roof;   // the rings sit on the hull: they go with it in a cutaway (the suits stand on the ground and stay)
                Put(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.08f, RadialSegments = 16, Rings = 1 }, new Transform3D(Turn * face, Turn * (new Vector3(x, portY, zz) + n * 0.02f)), k.Dark.Lightened(0.1f));
                Put(new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.06f, RadialSegments = 16, Rings = 1 }, new Transform3D(Turn * face, Turn * (new Vector3(x, portY, zz) + n * 0.05f)), k.Steel);
                Layer = keep;
                bool docked = tier >= 3 || i % 2 == 0;
                if (docked) Suit(new Vector3(x, 0.1f, zz - 0.42f), 180f, helmetOn: true);
            }
            if (tier < 2) return;
            Layer = Layers.Roof;   // hung from the hull: off with it in a cutaway
            // the canopy over the bank (T2 Mars steel; T3 the same, a shade darker with dust): a sloped sheet on two brackets, on each part
            foreach (var (x0, x1, axis, r) in new[] { (-1.85f, -0.62f, LockAxisY, LockR), (0.7f, 1.85f, CrewAxisY, CrewR) })
            {
                float y = 2.45f, z = -Mathf.Sqrt(Mathf.Max(0.01f, r * r - (y - axis) * (y - axis))) - 0.35f;
                Box(x1 - x0, 0.05f, 0.85f, (x0 + x1) / 2, y, z, tier >= 3 ? k.Steel.Darkened(0.15f) : k.Steel, new Vector3(14, 0, 0));
                Box(x1 - x0 + 0.04f, 0.1f, 0.06f, (x0 + x1) / 2, y - 0.1f, z - 0.42f, lk.Band);
            }
            Layer = Layers.Body;
        }

        public void Suit(Vector3 foot, float yawDeg, bool helmetOn)
        {
            var lk = ViewStyle.Lock;
            var keep = Turn;
            Turn = Turn * new Basis(Vector3.Up, Mathf.DegToRad(yawDeg));
            var at = keep * foot;
            // build in the suit's own frame, then move: parts' x,z are relative to the foot
            void B(float sx, float sy, float sz, float x, float y, float z, Color c) =>
                Put(new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(Turn, at + Turn * new Vector3(x, y, z)), c);
            void C(float r, float hgt, float x, float y, float z, Color c, Vector3 rot = default) =>
                Put(new CylinderMesh { TopRadius = r, BottomRadius = r, Height = hgt, RadialSegments = 10, Rings = 1 }, new Transform3D(Turn * Basis.FromEuler(rot * (Mathf.Pi / 180f)), at + Turn * new Vector3(x, y, z)), c);
            foreach (float s in new[] { -1f, 1f })
            {
                C(0.09f, 0.78f, s * 0.11f, 0.39f, 0, lk.Suit);                 // legs
                B(0.14f, 0.08f, 0.24f, s * 0.11f, 0.04f, 0.04f, lk.Suit.Darkened(0.2f));   // boots
                C(0.07f, 0.6f, s * 0.29f, 1.12f, 0.02f, lk.Suit, new Vector3(0, 0, s * 8));   // arms
            }
            B(0.46f, 0.62f, 0.32f, 0, 1.12f, 0, lk.Suit);                     // torso
            B(0.42f, 0.6f, 0.22f, 0, 1.18f, -0.26f, lk.Suit.Darkened(0.06f));   // the backpack (its hatch: the suitport docks here)
            B(0.2f, 0.12f, 0.04f, 0, 1.2f, 0.17f, ViewStyle.Lock.Band);         // the chest panel
            if (helmetOn)
            {
                Put(new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 12, Rings = 6 }, new Transform3D(Turn, at + Turn * new Vector3(0, 1.6f, 0)), lk.Suit);
                Put(new SphereMesh { Radius = 0.15f, Height = 0.22f, RadialSegments = 12, Rings = 4, IsHemisphere = false }, new Transform3D(Turn, at + Turn * new Vector3(0, 1.6f, 0.07f)), lk.Visor);
            }
            Turn = keep;
        }

        public void LockInside()
        {
            var k = ViewStyle.Kit;
            var c = ViewStyle.Inside;
            var keep = Layer;
            Layer = Layers.Inside;
            float y = LockFloorY;
            float halfEq = Mathf.Sqrt(LockR * LockR - (LockAxisY - y) * (LockAxisY - y)) - 0.08f;
            float halfCrew = Mathf.Sqrt(CrewR * CrewR - (CrewAxisY - y) * (CrewAxisY - y)) - 0.06f;
            var deck = FloorOf(Accent);
            Box(LockJointX + 1.85f, 0.06f, 2 * halfEq, (-1.85f + LockJointX) / 2, y - 0.03f, 0, deck);
            Box(1.85f - LockJointX, 0.06f, 2 * halfCrew, (LockJointX + 1.85f) / 2, y - 0.03f, 0, deck.Darkened(0.08f));
            // the lower hull, cut ViewStyle.CutRimM over the deck: one ring of each part
            var wall = ViewStyle.CrewWall(Accent);
            Put(CutHull(LockJointX + 1.85f, halfEq, ViewStyle.CutRimM), T((-1.85f + LockJointX) / 2, y, 0, default), wall);
            Put(CutHull(1.85f - LockJointX, halfCrew, ViewStyle.CutRimM), T((LockJointX + 1.85f) / 2, y, 0, default), wall);
            // the inner hatch's frame in the bulkhead: a dark square ring standing in the joint
            foreach (float s in new[] { -1f, 1f }) Box(0.12f, 1.4f, 0.1f, LockJointX, y + 0.7f, s * 0.42f, k.Dark);
            Box(0.12f, 0.1f, 0.94f, LockJointX, y + 1.4f, 0, k.Dark);
            // the suit on its donning stand, north-west, facing the room
            Box(0.08f, 1.5f, 0.08f, -1.45f, y + 0.75f, -halfEq + 0.12f, k.Steel);
            Box(0.5f, 0.05f, 0.4f, -1.45f, y + 0.02f, -halfEq + 0.3f, k.Steel);
            Suit(new Vector3(-1.45f, y + 0.05f, -halfEq + 0.42f), 0f, helmetOn: false);
            // the bench on the south wall and the tool rack on the west bulkhead
            Box(1.0f, 0.42f, 0.36f, -0.55f, y + 0.21f, halfEq - 0.2f, c.Desk);
            Box(0.14f, 1.1f, 1.1f, -1.8f, y + 0.55f, 0.2f, c.Frame);
            for (int i = 0; i < 3; i++) Box(0.16f, 0.04f, 1.0f, -1.78f, y + 0.25f + i * 0.35f, 0.2f, k.Steel);
            // the umbilical interface panel in the crew lock (suit water, O2 and power), north wall, with its teal plate
            Box(0.6f, 0.5f, 0.08f, 1.2f, y + 0.9f, -halfCrew + 0.05f, k.Dark);
            Box(0.4f, 0.12f, 0.03f, 1.2f, y + 1.0f, -halfCrew + 0.1f, Accent.Lightened(0.2f));
            // the places: two standing at the bench and the suit (the airlock's two seats), the free floor in the middle
            Station(new Vector3(-0.75f, y, halfEq - 0.65f), 0f);
            Station(new Vector3(-1.2f, y, -halfEq + 0.95f), 180f);
            Floor = (new Vector3(-0.3f, y, 0f), 0.45f);
            Layer = keep;
        }
    }
}
