using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// A holed room as the player sees it (trouble, 12-22): a white jet of air and frost blows out of the wall while the room leaks, and once
/// patched a pale square plate sits there till the room opens again. Where and how fast is the snapshot's; the look is all that is here.
/// </summary>
public sealed partial class HoleLayer : Node3D
{
    sealed class Mark { public required CpuParticles3D Jet; public required MeshInstance3D Patch; }
    readonly Dictionary<string, Mark> _marks = new(StringComparer.Ordinal);
    readonly List<string> _gone = new();
    const float HoleHeight = 1.3f;

    public void Apply(ColonySnapshot s)
    {
        if (s.Holes.Count == 0 && _marks.Count == 0) return;
        _gone.Clear();
        foreach (var id in _marks.Keys) { bool held = false; foreach (var h in s.Holes) held |= h.BuildingId == id; if (!held) _gone.Add(id); }
        foreach (var id in _gone) { _marks[id].Jet.QueueFree(); _marks[id].Patch.QueueFree(); _marks.Remove(id); }
        foreach (var h in s.Holes)
        {
            if (!_marks.TryGetValue(h.BuildingId, out var m))
            {
                BuildingSnap? b = null;
                foreach (var x in s.Buildings) if (x.Id == h.BuildingId) b = x;
                if (b == null) continue;
                _marks[h.BuildingId] = m = Make(h, b);
            }
            m.Jet.Emitting = h.KgH > 0.5;
            m.Patch.Visible = h.Phase >= HolePhase.Curing;
        }
    }

    Mark Make(HoleSnap h, BuildingSnap b)
    {
        // out of the wall, square to it: the snapshot gives the spot a step off the wall where someone stands to patch it
        double dx = h.X - b.X, dy = h.Y - b.Y;
        var dir = Math.Abs(dx) > Math.Abs(dy) ? new Vector3(Math.Sign(dx), 0, 0) : new Vector3(0, 0, -Math.Sign(dy));
        var at = new Vector3((float)h.X, (float)b.Z + HoleHeight, -(float)h.Y) - dir * 0.7f;
        var puff = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.96f, 1f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var grow = new Curve(); grow.AddPoint(new Vector2(0, 0.12f)); grow.AddPoint(new Vector2(1, 1));
        var jet = new CpuParticles3D
        {
            Mesh = new SphereMesh { Radius = 0.35f, Height = 0.7f, RadialSegments = 8, Rings = 4 }, MaterialOverride = puff, Position = at,
            Amount = 70, Lifetime = 1.1, Direction = dir, Spread = 7, InitialVelocityMin = 4, InitialVelocityMax = 6, Gravity = new Vector3(0, -0.6f, 0),
            ScaleAmountCurve = grow, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var plate = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = dir.X != 0 ? new Vector3(0.06f, 0.7f, 0.7f) : new Vector3(0.7f, 0.7f, 0.06f) }, Position = at,
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.93f, 0.78f, 0.35f), Roughness = 0.6f }, Visible = false,
        };
        AddChild(jet); AddChild(plate);
        return new Mark { Jet = jet, Patch = plate };
    }
}
