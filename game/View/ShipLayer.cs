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

    public static Transform3D WorldOf(ShipSnap sh) => new(Basis.Identity, new Vector3((float)sh.X, 0, (float)-sh.Y));

    /// <summary>The lander under a ground point (sim x, y), or null: its pads span about 5 m from its centre.</summary>
    public static ShipSnap? At(ColonySnapshot s, double x, double y)
    {
        if (s.Earth is not { } e) return null;
        foreach (var sh in e.Ships)
            if ((sh.State == ShipState.Down || sh.CargoDown) && (x - sh.X) * (x - sh.X) + (y - sh.Y) * (y - sh.Y) <= 5.5 * 5.5) return sh;
        return null;
    }
}
