using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The dust a storm blows off the edges of roofs: from every edge the wind leaves by, a thin torn veil some metres long that sinks as it goes
/// (storm_dust.gdshader). A look only, one mesh drawn once. It runs on the storm's own way blown (TerrainLayer.Blow), as the streaks and snakes on the ground do, so it has their
/// direction and gusts and stands still while the game does; nothing is worked out per frame. Laid out again only when the layout changes.
/// </summary>
public sealed partial class StormDust : Node3D
{
    const float MostHighM = 4.6f;   // what rises over a roof (masts, chimneys) is no edge
    const float LongM = 4.5f, LongPerHighM = 1.6f;
    const float LeavesFrom = 0.3f;                      // an edge the wind runs along (its outward normal against the wind less than this) has none
    const float HideBeyondM = 210;

    readonly MultiMesh _mm = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new PlaneMesh { Size = Vector2.One, SubdivideDepth = 6 } };
    readonly ShaderMaterial _look = new() { Shader = GD.Load<Shader>("res://art/shaders/storm_dust.gdshader") };
    MultiMeshInstance3D _node = null!;
    int _layout = -1;
    float _storm = -1;

    public override void _Ready()
    {
        _mm.CustomAabb = new Aabb(new Vector3(-5000, -500, -5000), new Vector3(10000, 1500, 10000));
        _look.SetShaderParameter("storm_wind", ViewStyle.StormWindMps);
        _node = new MultiMeshInstance3D { Multimesh = _mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = _look, Visible = false };
        AddChild(_node);
    }

    /// <summary>Every frame: how deep the storm is (0 to 1), and from how far off it is seen (m).</summary>
    public void Draw(ColonySnapshot s, BuildingLayer buildings, float storm, float viewM)
    {
        bool seen = storm > 0.02f && viewM < HideBeyondM;
        if (_node.Visible != seen) _node.Visible = seen;
        if (!seen) return;
        if (Mathf.Abs(storm - _storm) > 0.002f) _look.SetShaderParameter("storm", _storm = storm);
        _look.SetShaderParameter("far", Mathf.SmoothStep(HideBeyondM * 0.5f, HideBeyondM, viewM));
        if (s.LayoutVersion == _layout) return;
        _layout = s.LayoutVersion;
        LayOut(s, buildings);
    }

    void LayOut(ColonySnapshot s, BuildingLayer buildings)
    {
        var wind = ViewStyle.StormWindMps.Normalized();
        var at = new List<(Transform3D T, Color Own)>();
        foreach (var b in s.Buildings)
        {
            float h = buildings.HeightOfKind(b.Kind);
            if (!b.Indoor || b.Work is { Levelling: true }) continue;   // a machine stands well inside its pad: off the pad's edge the dust would hang in the air
            h = Math.Min(h, MostHighM);
            float hx = (float)b.Box.Hx, hz = (float)b.Box.Hy, c = (float)b.Box.C, n = (float)b.Box.S, len = LongM + LongPerHighM * h;
            var u = new Vector2(c, -n); var v = new Vector2(n, c);   // its own two ways in the scene (north is -z)
            var mid = new Vector2((float)b.X, (float)-b.Y);
            foreach (var (way, along, outM, half) in new[] { (u, v, hx, hz), (-u, v, hx, hz), (v, u, hz, hx), (-v, u, hz, hx) })
            {
                float leaves = way.Dot(wind);
                if (leaves < LeavesFrom) continue;
                var from = mid + way * (outM * 0.94f);
                // x along the edge, z down the wind, y how high the edge is
                var basis = new Basis(new Vector3(along.X, 0, along.Y) * (2 * half), new Vector3(0, h, 0), new Vector3(wind.X, 0, wind.Y) * len);
                at.Add((new Transform3D(basis, new Vector3(from.X, (float)b.Z, from.Y)), new Color(leaves, 2 * half, len, 0)));
            }
        }
        _mm.InstanceCount = at.Count;
        for (int i = 0; i < at.Count; i++) { _mm.SetInstanceTransform(i, at[i].T); _mm.SetInstanceCustomData(i, at[i].Own); }
    }
}
