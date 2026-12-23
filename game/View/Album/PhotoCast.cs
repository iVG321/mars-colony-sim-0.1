using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>The people of a posed picture, in their suits, each in their own colours: there only while the picture is taken.</summary>
public sealed partial class PhotoCast : Node3D
{
    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, InstanceCount = 0 };

    public override void _Ready()
    {
        _mm.Mesh = Models.Models.CrewFigure(true, detail: true);
        AddChild(new MultiMeshInstance3D { Multimesh = _mm, MaterialOverride = CrewLayer.Figure(true, detail: true) });
        Visible = false;
    }

    public void Stand(LineUp line, IReadOnlyList<CrewMemberSnap> crew)
    {
        int n = 0;
        if (_mm.InstanceCount < line.Places.Count) _mm.InstanceCount = line.Places.Count;
        foreach (var (i, at) in line.Places)
        {
            if (i < 0) continue;   // the space they left
            var own = CrewLayer.Colours(crew[i].Index, suit: true);
            float turn = line.Yaw + (own.A - 0.5f) * 0.3f;
            _mm.SetInstanceTransform(n, new Transform3D(new Basis(Vector3.Up, turn), at));
            _mm.SetInstanceColor(n, own with { A = 1 });
            _mm.SetInstanceCustomData(n++, CrewLayer.InClip(Motions.Book.Stand, own.A * Motions.Book.Stand.LongS, own.A));
        }
        _mm.VisibleInstanceCount = n;
        Visible = true;
    }
}
