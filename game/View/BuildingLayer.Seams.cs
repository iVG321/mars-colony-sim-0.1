using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The dark collar where two rooms on the 3 m steps stand flush: one a door spot, on the line between their shells, as high as the lower one's straight wall and a little
/// over it, open where the door is. A big home (round, or under its earth) has one at its door, deep enough to reach its shell. With the roof of either off it sinks to
/// the sill with the walls. All of them are one MultiMesh.
/// </summary>
public sealed partial class BuildingLayer
{
    SeenMesh? _seams;
    MultiMeshInstance3D? _seamNode;
    readonly List<(string A, string B, Transform3D At, float High, float Thick)> _seamAt = new();
    float[] _seamDown = Array.Empty<float>();

    const float SeamThick = 0.16f, SeamDeep = 0.50f, SeamGapM = 1.24f, SeamLintelM = 2.25f, HomeSeamM = 2.7f;

    void BuildSeams(ColonySnapshot s, GameData data)
    {
        _seamNode?.QueueFree(); _seamNode = null; _seams = null; _seamAt.Clear();
        var open = new Dictionary<(int, int), List<(double X, double Y, double Nx, double Ny, int Of, float Wall, bool Home)>>();
        foreach (var set in _kinds.Values)
        {
            var def = data.Buildings[set.Kind];
            bool home = def.Model is "habitat_inflatable" or "habitat_vault" or "habitat_gallery" or "habitat_complex";
            if (set.Site || !home && !Models.Models.Stepped(def.Model, def.FootprintW, def.FootprintD) || set.Model.Parts.FirstOrDefault(p => p.Room != null)?.Room is not { } room) continue;
            float wall = home ? HomeSeamM : room.KneeY;
            foreach (int i in set.Buildings)
            {
                var b = s.Buildings[i];
                foreach (var h in Placement.Docks(def, b.X, b.Y, b.RotDeg))
                {
                    int cx = (int)Math.Floor(h.X), cy = (int)Math.Floor(h.Y);
                    for (int dx = -1; dx <= 1; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            if (!open.TryGetValue((cx + dx, cy + dy), out var there)) continue;
                            foreach (var o in there)
                                if (o.Of != i && Math.Abs(o.X - h.X) < 0.3 && Math.Abs(o.Y - h.Y) < 0.3 && o.Nx * h.Nx + o.Ny * h.Ny < -0.99)
                                    {
                                    // two rooms: a thin one on the line; a home's goes from there into its shell (z points out of this building)
                                    var turn = new Basis(Vector3.Up, (float)Math.Atan2(h.Nx, -h.Ny));
                                    float thick = home || o.Home ? SeamDeep : SeamThick, off = home == o.Home ? 0 : (home ? -1 : 1) * (SeamDeep - SeamThick) / 2;
                                    _seamAt.Add((b.Id, s.Buildings[o.Of].Id, new Transform3D(turn, new Vector3((float)h.X, (float)Math.Min(b.Z, s.Buildings[o.Of].Z), -(float)h.Y) + turn.Z * off), Mathf.Min(o.Wall, wall) + 0.12f, thick));
                                }
                        }
                    if (!open.TryGetValue((cx, cy), out var mine)) open[(cx, cy)] = mine = new();
                    mine.Add((h.X, h.Y, h.Nx, h.Ny, i, wall, home));
                }
            }
        }
        if (_seamAt.Count == 0) return;
        // a block a metre each way; three of them make a collar: two legs and what is over the door
        var part = new ModelPart(MeshMerge.Build([(new BoxMesh(), new Transform3D(Basis.Identity, new Vector3(0, 0.5f, 0)), ViewStyle.Kit.Dark)]), Transform3D.Identity, null, PartLayer.Trim, 0f);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh };
        AddChild(_seamNode = new MultiMeshInstance3D { Name = "Seams", Multimesh = mm, MaterialOverride = PartMaterial(part) });
        _seams = new SeenMesh(mm, part.At);
        _seams.Resize(3 * _seamAt.Count);
        _seamDown = new float[_seamAt.Count];
        for (int k = 0; k < _seamDown.Length; k++) WriteSeam(k, _cutaway ? 1 : 0);
        _seams.Changed();
    }

    /// <summary>Once a frame, before See: the collars of a room whose roof goes sink with it.</summary>
    public void SeamsUnder(Roofs roofs)
    {
        if (_seams == null) return;
        bool moved = false;
        for (int k = 0; k < _seamAt.Count; k++)
        {
            float down = _cutaway ? 1 : Mathf.Max(roofs.OffOf(_seamAt[k].A), roofs.OffOf(_seamAt[k].B));
            if (down == _seamDown[k]) continue;
            WriteSeam(k, down); moved = true;
        }
        if (moved) _seams.Changed();
    }

    void WriteSeam(int k, float down)
    {
        _seamDown[k] = down;
        var (_, _, at, high, thick) = _seamAt[k];
        float h = Mathf.Lerp(high, Inside.Book.SillM - 0.03f, down), leg = (Models.Models.StepM - SeamGapM) / 2;
        for (int n = 0; n < 3; n++)
        {
            // over the door: gone as soon as the rest sinks, or it would lie across the way
            var size = n < 2 ? new Vector3(leg, h, thick) : new Vector3(SeamGapM, down > 0 ? 0.001f : Mathf.Max(0.001f, high - SeamLintelM), thick);
            var basis = at.Basis * Basis.FromScale(size);
            var from = at * (n < 2 ? new Vector3((n * 2 - 1) * (SeamGapM + leg) / 2, 0, 0) : new Vector3(0, down > 0 ? 0 : SeamLintelM, 0));
            var a = _seams!.All; int o = (3 * k + n) * _seams.Stride;
            (a[o], a[o + 1], a[o + 2], a[o + 3]) = (basis.X.X, basis.Y.X, basis.Z.X, from.X);
            (a[o + 4], a[o + 5], a[o + 6], a[o + 7]) = (basis.X.Y, basis.Y.Y, basis.Z.Y, from.Y);
            (a[o + 8], a[o + 9], a[o + 10], a[o + 11]) = (basis.X.Z, basis.Y.Z, basis.Z.Z, from.Z);
            (a[o + 12], a[o + 13], a[o + 14], a[o + 15]) = (0, 1, 0, at.Origin.Y);
        }
    }
}
