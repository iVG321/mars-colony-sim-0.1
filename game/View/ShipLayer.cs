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
    }

    // the depot's drop capsules: a few, so a small pool of plain meshes (a cone body and its parachute)
    readonly List<(Node3D Body, MeshInstance3D Chute)> _capsules = new();

    Node3D NewCapsule()
    {
        var body = new Node3D();
        var shell = new StandardMaterial3D { AlbedoColor = new Color(0.86f, 0.84f, 0.80f), Roughness = 0.6f };
        var heat = new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.18f, 0.16f), Roughness = 0.9f };
        body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 1.1f, Height = 1.5f }, Position = new Vector3(0, 0.95f, 0), MaterialOverride = shell });
        body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.0f, Height = 0.2f }, Position = new Vector3(0, 0.1f, 0), MaterialOverride = heat });
        var chute = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 5f, Height = 5f, IsHemisphere = true },
            Position = new Vector3(0, 16f, 0),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.45f, 0.18f), CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.8f },
        };
        body.AddChild(chute);
        AddChild(body);
        _capsules.Add((body, chute));
        return body;
    }

    /// <summary>The drop capsules: each falls under its parachute over the last few minutes before touchdown (data descent_min), then
    /// stands by the pad for a sol, its crates on the pad. Drawn from the drop's landing time and the clock now: nothing to step.</summary>
    public void DrawDrops(ColonySnapshot s, double nowS)
    {
        if (s.Earth is not { } e) return;
        double sol = s.SolS, now = nowS / sol;
        int k = 0;
        foreach (var d in e.Drops)
        {
            double toGo = d.LandSol - now;
            if (toGo > e.DescentSols || now - d.LandSol > 1) continue;
            if (k >= _capsules.Count) NewCapsule();
            var (body, chute) = _capsules[k++];
            body.Visible = true;
            float h = toGo > 0 ? (float)(600 * toGo / Math.Max(1e-9, e.DescentSols)) : 0;
            body.Position = new Vector3((float)d.X, OnLand.At(d.X, d.Y) + h, (float)-d.Y);
            chute.Visible = toGo > 0;
        }
        for (int i = k; i < _capsules.Count; i++) _capsules[i].Body.Visible = false;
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
