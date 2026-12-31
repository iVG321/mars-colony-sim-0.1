using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The doors between rooms (Ivo, 31 Dec 2026: "door are still open towards the new crew module"). Where two rooms meet the wall has a way through (parts.gdshader, docked); while
/// either of them has no air to count on, a leaf stands in it, and the lamp over it is red. Ready: no leaf, a green lamp. Built when the layout changes, looked at once a snapshot,
/// written only when a room's state changed: two draw calls, whatever the base's size. Only faces that look into the room are there, so a wall cut away towards the camera takes its door with it.
/// </summary>
public sealed partial class DoorLayer : Node3D
{
    readonly MultiMesh _leaves = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D };
    readonly MultiMesh _lamps = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true };
    readonly List<(int Room, int Next, Transform3D At, bool Lamp)> _doors = new();
    readonly List<bool> _shut = new();
    static readonly Color Red = new(0.95f, 0.06f, 0.03f), Green = new(0.10f, 0.80f, 0.25f);
    static readonly Transform3D Gone = new(Basis.FromScale(Vector3.Zero), Vector3.Zero);

    public DoorLayer()
    {
        var parts = new List<(Mesh, Transform3D, Color)>();
        void Plate(float w, float h, float x, float y, float z, Color c) => parts.Add((new QuadMesh { Size = new Vector2(w, h) }, new Transform3D(Basis.Identity, new Vector3(x, y, z)), c));
        // the leaf that stands where nothing is docked (Models.Room.cs Hatches), as its room sees it
        Plate(1.02f, 2.04f, 0, 1.06f, -0.025f, new Color(0.66f, 0.66f, 0.64f));
        Plate(0.80f, 0.70f, 0, 0.52f, -0.018f, new Color(0.56f, 0.56f, 0.55f));
        foreach (float bar in new[] { 0.13f, 0.94f, 1.96f }) Plate(0.98f, 0.05f, 0, bar, -0.012f, new Color(0.42f, 0.43f, 0.45f));
        Plate(0.62f, 0.10f, 0, 0.72f, -0.008f, new Color(0.80f, 0.62f, 0.14f));
        Plate(0.30f, 0.045f, 0.24f, 1.03f, -0.006f, new Color(0.88f, 0.40f, 0.12f));
        foreach (var (r, z, c) in new[] { (0.19f, -0.010f, new Color(0.12f, 0.12f, 0.13f)), (0.145f, -0.006f, new Color(0.05f, 0.07f, 0.09f)) })
            parts.Add((new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.002f, RadialSegments = 20, Rings = 1, CapBottom = false }, new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(0, 1.45f, z)), c));
        _leaves.Mesh = MeshMerge.Build(parts);
        // the lamp sits on a black plate: on the lit wall alone it washes out
        _lamps.Mesh = MeshMerge.Build(new List<(Mesh, Transform3D, Color)>
        {
            (new QuadMesh { Size = new Vector2(0.46f, 0.20f) }, new Transform3D(Basis.Identity, Vector3.Zero), Colors.Black),
            (new QuadMesh { Size = new Vector2(0.32f, 0.09f) }, new Transform3D(Basis.Identity, new Vector3(0, 0, 0.006f)), Colors.White),
        });
        AddChild(new MultiMeshInstance3D { Multimesh = _leaves, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.8f, EmissionEnabled = true, Emission = new Color(0.10f, 0.095f, 0.085f) } });
        AddChild(new MultiMeshInstance3D { Multimesh = _lamps, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } });
    }

    /// <summary>On a layout change: every door of a room with another one behind it.</summary>
    public void Build(ColonySnapshot s, IEnumerable<(int Room, int Next, Transform3D At, bool Lamp)> doors)
    {
        _doors.Clear(); _doors.AddRange(doors);
        _leaves.InstanceCount = 0; _lamps.InstanceCount = 0;
        _leaves.InstanceCount = _doors.Count; _lamps.InstanceCount = _doors.Count;
        _shut.Clear();
        Apply(s);
    }

    public void Apply(ColonySnapshot s)
    {
        for (int d = 0; d < _doors.Count; d++)
        {
            var (room, next, at, lamp) = _doors[d];
            if (room >= s.Buildings.Count || next >= s.Buildings.Count) return;   // the layout has moved on: Build comes
            bool shut = BuildingLayer.ShutIn(s.Buildings[room]) || BuildingLayer.ShutIn(s.Buildings[next]);
            bool isNew = d >= _shut.Count;
            if (!isNew && _shut[d] == shut) continue;
            if (isNew) { _shut.Add(shut); _lamps.SetInstanceTransform(d, lamp ? at * new Transform3D(Basis.Identity, new Vector3(0, 2.27f, 0.075f)) : Gone); } else _shut[d] = shut;
            _leaves.SetInstanceTransform(d, shut ? at : Gone);
            _lamps.SetInstanceColor(d, shut ? Red : Green);
        }
    }
}
