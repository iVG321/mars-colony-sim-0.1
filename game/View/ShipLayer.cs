using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The landers, read from the snapshot's Earth: one per ship that is down, where it set down (a lander stays where it landed). A ship in
/// flight or parked in orbit is not on the map; the console's Earth tab and Needs you show it. The parts are one MultiMesh each, so ten
/// landers cost what one does.
/// </summary>
public sealed partial class ShipLayer : Node3D
{
    readonly List<(MultiMesh Mesh, Transform3D At)> _parts = new();
    readonly List<ShipSnap> _down = new();
    int _shown = -1;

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

    /// <summary>The landers down now; redrawn only when the count changes (a lander never moves).</summary>
    public void Draw(ColonySnapshot s)
    {
        if (s.Earth is not { } e) return;

        _down.Clear();
        foreach (var sh in e.Ships) if (sh.State == ShipState.Down || sh.CargoDown) _down.Add(sh);   // the lander stands once its cargo is down
        if (_down.Count == _shown) return;
        _shown = _down.Count;
        foreach (var (mm, at) in _parts)
        {
            mm.InstanceCount = _down.Count;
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
