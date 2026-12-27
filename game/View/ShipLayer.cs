using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The landers, read from the snapshot's Earth: one per ship that is down, where it set down (a lander stays where it landed), and one coming
/// down on its engines in the last minutes before it lands (data ship_descent_min). A ship further out or parked in orbit is not on the map;
/// the console's Earth tab and Needs you show it. The parts are one MultiMesh each, so ten landers cost what one does.
/// </summary>
public sealed partial class ShipLayer : Node3D
{
    readonly List<(MultiMesh Mesh, Transform3D At)> _parts = new();
    readonly List<ShipSnap> _down = new();
    int _shown = -1;
    readonly List<(ShipSnap Ship, float High, Transform3D At)> _coming = new();
    readonly List<(Node3D Node, OmniLight3D Glow)> _engines = new();

    // the way down: fast from high up, then slower and slower over the last hundred metres; in from the side over this far, leaning back
    // against it (a look only)
    const float FromM = 700, SlowM = 150, AsideM = 150, LeanDeg = 11, BlastFromM = 45, FlameM = 17;

    /// <summary>Where a ship coming down is now, or null when none is.</summary>
    public (ShipSnap Ship, Vector3 At)? Coming => _coming.Count > 0 ? (_coming[0].Ship, _coming[0].At.Origin) : null;

    void NewEngines()
    {
        var node = new Node3D();
        var flame = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/flame.gdshader") };
        var cone = new CylinderMesh { TopRadius = 0.6f, BottomRadius = 3.4f, Height = 1, RadialSegments = 24, Rings = 8, CapTop = false, CapBottom = false, Material = flame };
        foreach (float turn in new[] { 0f, 120f, 240f })
        {
            float a = Mathf.DegToRad(turn);
            node.AddChild(new MeshInstance3D { Mesh = cone, Position = new Vector3(Mathf.Sin(a) * 1.6f, 1.2f, Mathf.Cos(a) * 1.6f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        var glow = new OmniLight3D { LightColor = Models.ViewStyle.EngineGlow, OmniRange = 55, OmniAttenuation = 0.7f, ShadowEnabled = false };
        node.AddChild(glow);
        AddChild(node);
        _engines.Add((node, glow));
    }

    public override void _Ready()
    {
        foreach (var part in Models.Models.Lander().Parts)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh, InstanceCount = 0 };
            _parts.Add((mm, part.At));
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = BuildingLayer.PartMaterial(part) });
        }
        _falling = new(this, Models.Models.DropCapsule(open: false)); _landed = new(this, Models.Models.DropCapsule(open: true)); _canopies = new(this, Models.Models.DropCanopy()); _cloths = new(this, Models.Models.DropCloth());
    }

    // the depot's drop capsules (Models.Drop.cs): the capsule, its parachute in the air, and the same cloth on the ground once it is down
    Swarm _falling = null!, _landed = null!, _canopies = null!, _cloths = null!;

    /// <summary>One model, many times over: a MultiMesh a part.</summary>
    sealed class Swarm
    {
        readonly List<(MultiMesh Mesh, Transform3D At)> _parts = new();
        readonly List<Transform3D> _at = new();
        public Swarm(Node3D parent, Models.Model model)
        {
            foreach (var part in model.Parts)
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh, InstanceCount = 0 };
                _parts.Add((mm, part.At));
                parent.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = BuildingLayer.PartMaterial(part) });
            }
        }
        public void Add(Transform3D at) => _at.Add(at);
        /// <summary>Everything added since the last time is what there is now.</summary>
        public void Lay()
        {
            foreach (var (mm, part) in _parts)
            {
                if (mm.InstanceCount != _at.Count) mm.InstanceCount = _at.Count;
                for (int i = 0; i < _at.Count; i++) { mm.SetInstanceTransform(i, _at[i] * part); mm.SetInstanceCustomData(i, new Color(0, 1, 0, 0)); }
            }
            _at.Clear();
        }
    }

    const float DropFromM = 600, SwingDeg = 5;   // a look only; slower and slower toward the ground

    const double CapsuleR = 1.4, ClothR = 1.7, MastR = 1.3, LampR = 0.4, LanderR = 6, FarM = 24;
    const double ClothX = -1.6, ClothY = -3.4;   // the cloth on the side away from the pad and from where the next ones come down
    readonly Dictionary<int, (double X, double Y)> _dropAt = new();   // capsule by its place in the snapshot: where it is drawn

    /// <summary>Where capsule k stands: where the sim put it, or the nearest open ground if a building, a heap, a lamp, a mast, a lander or another capsule is there. View only.
    /// Looked for again only when something new was built on it.</summary>
    (double X, double Y) DropAt(ColonySnapshot s, GameData data, int k, IReadOnlyList<YardPlan.Light> lamps)
    {
        var d = s.Earth!.Drops[k];
        bool same = _dropSeen == (s.Buildings.Count, lamps);
        if (_dropAt.TryGetValue(k, out var had) && (same || Open(had.X, had.Y))) return had;
        for (double off = 0; off <= FarM; off += 1)
            for (int a = 0; a < (off == 0 ? 1 : 16); a++)
            {
                // round it from the west on, the side away from the pad
                double t = Math.PI + (a % 2 == 0 ? a / 2 : -(a + 1) / 2) * Math.PI / 8, x = d.X + off * Math.Cos(t), y = d.Y + off * Math.Sin(t);
                if (Open(x, y)) return _dropAt[k] = (x, y);
            }
        return _dropAt[k] = (d.X, d.Y);

        bool Open(double x, double y) => Clear(x, y, CapsuleR) && Clear(x + ClothX, y + ClothY, ClothR);
        bool Clear(double x, double y, double r)
        {
            static bool Near(double x, double y, double ox, double oy, double m) => (x - ox) * (x - ox) + (y - oy) * (y - oy) < m * m;
            foreach (var b in s.Buildings)
            {
                if (b.Box.Holds(x, y, r)) return false;
                if (data.Buildings.TryGetValue(b.Kind, out var def) && def.Pile is { } p && b.Box.World(p.X, p.Y) is var (px, py) && Near(x, y, px, py, p.MaxRadiusM + r)) return false;
            }
            foreach (var l in lamps) if (Near(x, y, l.X, l.Y, (l.Mast ? MastR : LampR) + r)) return false;
            foreach (var sh in s.Earth!.Ships) if ((sh.State == ShipState.Down || sh.CargoDown || sh.ComingDown) && Near(x, y, sh.X, sh.Y, LanderR + r)) return false;
            foreach (var (o, at) in _dropAt) if (o != k && (Near(x, y, at.X, at.Y, CapsuleR + r) || Near(x, y, at.X + ClothX, at.Y + ClothY, ClothR + r))) return false;
            return true;
        }
    }

    /// <summary>The landed capsule under a ground point (sim x, y): its place in the snapshot, or -1.</summary>
    public int DropUnder(double x, double y)
    {
        foreach (int k in _dropsDown) if (_dropAt.TryGetValue(k, out var at) && (x - at.X) * (x - at.X) + (y - at.Y) * (y - at.Y) <= CapsuleR * CapsuleR) return k;
        return -1;
    }

    /// <summary>Capsule k's foot, or null when it is not standing there.</summary>
    public (double X, double Y)? DropFoot(int k) => _dropsDown.Contains(k) && _dropAt.TryGetValue(k, out var at) ? at : null;
    readonly List<int> _dropsDown = new();
    (int Buildings, IReadOnlyList<YardPlan.Light>? Lamps) _dropSeen;   // what was there at the last look

    /// <summary>The drop capsules: each falls under its parachute over the last few minutes before touchdown (data descent_min), then
    /// stands by the pad for a while (data stay_sols) with the cloth beside it, its crates on the pad. Drawn from the drop's landing time and the clock now: nothing to step.</summary>
    public void DrawDrops(ColonySnapshot s, GameData data, double nowS, IReadOnlyList<YardPlan.Light> lamps)
    {
        if (s.Earth is not { } e) return;
        double now = nowS / s.SolS;
        _dropsDown.Clear();
        for (int k = 0; k < e.Drops.Count; k++)
        {
            var d = e.Drops[k];
            double toGo = d.LandSol - now;
            if (toGo > e.DescentSols || now - d.LandSol > data.Earth.DropStaySols) { _dropAt.Remove(k); continue; }
            var (dx, dy) = DropAt(s, data, k, lamps);
            var foot = new Vector3((float)dx, OnLand.At(dx, dy), (float)-dy);
            var turn = new Basis(Vector3.Up, k * 0.7f % 1.2f - 0.6f);   // the hatch more or less to the south, no two alike
            if (toGo > 0)
            {
                float left = (float)(toGo / Math.Max(1e-9, e.DescentSols));
                float swing = Mathf.DegToRad(SwingDeg) * Mathf.Sin(left * 60) * Mathf.Min(1, left * 20);   // it hangs still by the time it is down
                var at = new Transform3D(new Basis(Vector3.Back, swing) * turn, foot + Vector3.Up * (DropFromM * Mathf.Pow(left, 1.6f)));
                _falling.Add(at); _canopies.Add(at);
            }
            else
            {
                _dropsDown.Add(k);
                _landed.Add(new Transform3D(turn, foot));
                double cx = dx + ClothX, cy = dy + ClothY;
                _cloths.Add(new Transform3D(new Basis(Vector3.Up, k * 0.9f % 0.8f - 0.4f), new Vector3((float)cx, OnLand.At(cx, cy), (float)-cy)));
            }
        }
        _dropSeen = (s.Buildings.Count, lamps);
        _falling.Lay(); _landed.Lay(); _canopies.Lay(); _cloths.Lay();
    }

    /// <summary>The landers down now, redrawn only when the count changes (a lander never moves), and the ones on their way down, every frame.
    /// All of it comes from the landing time and the clock now: nothing to step. dt: view seconds, 0 on pause.</summary>
    public void Draw(ColonySnapshot s, double nowS, double dt, float night, FxLayer fx)
    {
        if (s.Earth is not { } e) return;

        _down.Clear();
        foreach (var sh in e.Ships) if (sh.State == ShipState.Down || sh.CargoDown) _down.Add(sh);   // the lander stands once its cargo is down
        _coming.Clear();
        foreach (var sh in e.Ships)
        {
            if (!sh.ComingDown) continue;
            float left = (float)Math.Clamp((sh.LandSol - nowS / s.SolS) / Math.Max(1e-9, e.ShipDescentSols), 0, 1), high = SlowM * Mathf.Pow(left, 1.7f) + FromM * Mathf.Pow(left, 5);
            var at = WorldOf(sh);
            // it comes in over the empty plain on the zone's far side, never over the base
            at = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(LeanDeg) * Mathf.SmoothStep(0.05f, 0.5f, left)), at.Origin + new Vector3(-AsideM * left * left * left, high, 0));
            _coming.Add((sh, high, at));
        }
        Engines(dt, night, fx);
        if (_down.Count + _coming.Count != _shown) Lay();
        else for (int k = 0; k < _coming.Count; k++) foreach (var (mm, part) in _parts) mm.SetInstanceTransform(_down.Count + k, _coming[k].At * part);
    }

    void Engines(double dt, float night, FxLayer fx)
    {
        for (int k = 0; k < Math.Max(_coming.Count, _engines.Count); k++)
        {
            if (k >= _coming.Count) { _engines[k].Node.Visible = false; continue; }
            if (k >= _engines.Count) NewEngines();
            var (ship, high, at) = _coming[k];
            var (node, glow) = _engines[k];
            node.Visible = high > 0;
            node.Transform = at;
            // the exhaust ends at the ground: what is left of it goes sideways as dust
            float reach = Mathf.Min(FlameM, high + 1.2f), wide = Mathf.Lerp(1.25f, 1f, Mathf.Min(1, high / FlameM));
            foreach (var c in node.GetChildren()) if (c is MeshInstance3D m) { m.Scale = new Vector3(wide, reach, wide); m.Position = new Vector3(m.Position.X, 1.2f - reach / 2, m.Position.Z); }
            glow.LightEnergy = Mathf.Lerp(0.8f, 3f, night);
            float near = 1 - Mathf.Min(1, high / BlastFromM);
            fx.Blast(WorldOf(ship).Origin, high > 0 ? near : 0, dt);
        }
    }

    void Lay()
    {
        _shown = _down.Count + _coming.Count;
        foreach (var (mm, at) in _parts)
        {
            mm.InstanceCount = _shown;
            for (int k = 0; k < _coming.Count; k++)
            {
                mm.SetInstanceTransform(_down.Count + k, _coming[k].At * at);
                mm.SetInstanceCustomData(_down.Count + k, new Color(0, 1, 0, 0));
            }
            for (int i = 0; i < _down.Count; i++)
            {
                mm.SetInstanceTransform(i, WorldOf(_down[i]) * at);
                mm.SetInstanceCustomData(i, new Color(0, 1, 0, 0));
            }
        }
    }

    public static Transform3D WorldOf(ShipSnap sh) => new(Basis.Identity, new Vector3((float)sh.X, OnLand.At(sh.X, sh.Y), (float)-sh.Y));

    /// <summary>The lander under a ground point (sim x, y), or null: its pads span about 5 m from its centre.</summary>
    public static ShipSnap? At(ColonySnapshot s, double x, double y)
    {
        if (s.Earth is not { } e) return null;
        foreach (var sh in e.Ships)
            if ((sh.State == ShipState.Down || sh.CargoDown) && (x - sh.X) * (x - sh.X) + (y - sh.Y) * (y - sh.Y) <= 5.5 * 5.5) return sh;
        return null;
    }
}
