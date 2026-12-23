using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// What shows that a building is upgraded: a dark cabinet with gold bands and a lamp at one of its corners for each upgrade of its own (one corner a slot), rising
/// while the crew fit it, and a gold line along its foot for one its whole kind has. Two meshes for the whole colony, written again only when a fit changes.
/// </summary>
public sealed partial class UpgradeLayer : Node3D
{
    readonly MultiMesh _boxes, _lines;
    string _shown = "";
    static readonly Color Gold = new(0.86f, 0.62f, 0.2f), Dark = new(0.2f, 0.21f, 0.23f), Lit = new(1f, 0.85f, 0.5f);
    static readonly (float X, float Z)[] Corners = { (1, 1), (-1, 1), (1, -1), (-1, -1) };

    public UpgradeLayer()
    {
        static Mesh Box(float x, float y, float z) => new BoxMesh { Size = new Vector3(x, y, z) };
        static Transform3D At(float x, float y, float z) => new(Basis.Identity, new Vector3(x, y, z));
        _boxes = Add(MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
        {
            (Box(1.0f, 1.7f, 1.0f), At(0, 0.85f, 0), Dark),
            (Box(1.08f, 0.16f, 1.08f), At(0, 0.35f, 0), Gold), (Box(1.08f, 0.16f, 1.08f), At(0, 1.35f, 0), Gold),
            (Box(1.12f, 0.1f, 1.12f), At(0, 1.75f, 0), Gold),
            (Box(0.24f, 0.3f, 0.24f), At(0, 1.95f, 0), Lit),
        }));
        _lines = Add(MeshMerge.Build(new List<(Mesh, Transform3D, Color)> { (Box(1f, 0.14f, 0.16f), At(0, 0.12f, 0), Gold) }));
    }

    MultiMesh Add(Mesh mesh)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh };
        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = BuildingLayer.VertexMaterial() });
        return mm;
    }

    public void Draw(ColonySnapshot s, GameData data)
    {
        // what stands on each building now, and how far the one at work has come
        var boxes = new List<Transform3D>(); var lines = new List<Transform3D>();
        var key = new System.Text.StringBuilder();
        foreach (var b in s.Buildings)
        {
            if (data.Buildings[b.Kind].Fit is { } job && b.Work is { } w)
            {
                if (job.Global) continue;
                var host = s.Buildings.FirstOrDefault(o => o.Work == null && Math.Abs(o.X - b.X) < 0.01 && Math.Abs(o.Y - b.Y) < 0.01);
                float up = Mathf.Round((float)(w.Down ? 1 - w.Done : w.Built) * 20) / 20;
                if (host == null || up <= 0 || w.Down) continue;   // coming out: its own cabinet stands till it is gone
                boxes.Add(Corner(host, data, host.Fits.Count, up)); key.Append(b.Id).Append(up);
                continue;
            }
            if (b.Work != null) continue;
            for (int i = 0; i < b.Fits.Count; i++) boxes.Add(Corner(b, data, i, 1));
            if (b.Fits.Count > 0) key.Append(b.Id).Append(b.Fits.Count);
            if (s.Upgrades.Any(u => data.Upgrades.TryGetValue(u, out var d) && d.Fits.Contains(b.Kind)))
            {
                var def = data.Buildings[b.Kind];
                lines.Add(BuildingLayer.WorldOf(b) * new Transform3D(Basis.FromScale(new Vector3((float)def.FootprintW, 1, 1)), new Vector3(0, 0, (float)def.FootprintD / 2)));
                key.Append(b.Id).Append('g');
            }
        }
        string now = key.ToString();
        if (now == _shown) return;
        _shown = now;
        Write(_boxes, boxes); Write(_lines, lines);
    }

    static Transform3D Corner(BuildingSnap b, GameData data, int slot, float up)
    {
        var def = data.Buildings[b.Kind];
        var (x, z) = Corners[slot % Corners.Length];
        return BuildingLayer.WorldOf(b) * new Transform3D(Basis.FromScale(new Vector3(1, up, 1)), new Vector3(x * (float)def.FootprintW / 2, 0, z * (float)def.FootprintD / 2));
    }

    static void Write(MultiMesh mm, List<Transform3D> at)
    {
        mm.InstanceCount = at.Count;
        for (int i = 0; i < at.Count; i++) { mm.SetInstanceTransform(i, at[i]); mm.SetInstanceCustomData(i, new Color(0, 1, 0, 0)); }
    }
}
