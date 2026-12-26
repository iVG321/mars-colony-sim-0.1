using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What grows, as the player sees it with the roofs off: the potatoes on the grow racks, always a full crop, and the beds of the greenhouses (food and
/// soil, 12-23): red dust with a few pale sprouts at the start, near black under a full crop at the end. How good the soil is is the snapshot's; the
/// look is all that is here. One MultiMesh a kind for the crop close by, one for the crop further off and one for the soil, none of which throws a shadow.
/// </summary>
public sealed partial class SoilLayer : Node3D, Roofs.ILayer
{
    sealed class Kind
    {
        public readonly List<int> Buildings = new();   // snapshot indices
        public readonly List<SeenMesh> Crop = new();
        public readonly Dictionary<SeenMesh, ShaderMaterial> LookOf = new();
        public SeenMesh? Soil;
        public (float Share, float Lit, float Bright)[] Drawn = Array.Empty<(float, float, float)>();
    }
    readonly Dictionary<string, Kind> _kinds = new(StringComparer.Ordinal);
    BuildingLayer? _buildings;
    readonly List<(int Building, bool Sown)> _all = new();   // everything with beds, a building site or not
    int _layout = -1, _count;
    static Shader? _shader;

    const float LeavesToM = 40;   // from here on a leaflet is under two pixels: a few big leaves do for a plant
    static readonly Color Dust = new(0.40f, 0.175f, 0.09f), Humus = new(0.045f, 0.03f, 0.022f), Pale = new(1.45f, 1.10f, 0.95f);

    /// <summary>Every bed's meshes while the game loads: made in the middle of it, they are a hitch (BuildingLayer.Prewarm).</summary>
    public static void Prewarm(GameData data)
    {
        foreach (var def in data.Buildings.Values)
            if (def.Fit == null && Models.Models.HasBeds(def.Model)) Models.Models.BedsOf(def.Model, (float)def.FootprintW, (float)def.FootprintD);
    }

    public override void _Ready() => ProcessPriority = 1;   // after GameSession has said where the camera is

    public void Apply(ColonySnapshot s, GameData data, BuildingLayer buildings)
    {
        _buildings = buildings;
        if (Stale(s)) Build(s, data);
        foreach (var kind in _kinds.Values)
            for (int k = 0; k < kind.Buildings.Count; k++)
            {
                var b = s.Buildings[kind.Buildings[k]];
                float share = b.Soil is { } soil ? Mathf.Round((float)soil.Share * 200) / 200 : 1;   // in half percents: nothing to do on most ticks
                bool stopped = b.Off || b.WornOut;
                var now = (share, stopped ? 0f : b.PowerW > 1 ? 1f : 0.12f, b.WornOut ? 0.3f : b.Off ? 0.42f : 1f);   // lit and dimmed as the room is (BuildingLayer.Apply)
                if (now != kind.Drawn[k]) Write(kind, k, kind.Drawn[k] = now);
            }
    }

    public override void _Process(double delta)
    {
        Visible = _buildings is { Cutaway: true };   // asked here, not with a snapshot: the roofs come off while the game is paused too. One that is open by itself is drawn by Roofs
        if (!Visible) return;
        foreach (var kind in _kinds.Values) { foreach (var crop in kind.Crop) crop.See(); kind.Soil?.See(); }
    }

    /// <summary>A new layout, or work begun on one of them: taking it down does not move the layout (BuildingLayer.NeedsBuild).</summary>
    bool Stale(ColonySnapshot s)
    {
        if (s.LayoutVersion != _layout || s.Buildings.Count != _count) return true;
        foreach (var (i, sown) in _all) if (sown != (s.Buildings[i].Work == null)) return true;
        return false;
    }

    void Build(ColonySnapshot s, GameData data)
    {
        _layout = s.LayoutVersion; _count = s.Buildings.Count;
        _all.Clear(); Made++;
        foreach (var c in GetChildren()) c.QueueFree();
        _kinds.Clear();
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (!Models.Models.HasBeds(data.Buildings[b.Kind].Model)) continue;
            _all.Add((i, b.Work == null));
            if (b.Work != null) continue;   // nothing is sown on a building site
            if (!_kinds.TryGetValue(b.Kind, out var kind)) _kinds[b.Kind] = kind = new Kind();
            kind.Buildings.Add(i);
        }
        foreach (var (id, kind) in _kinds)
        {
            var def = data.Buildings[id];
            var look = Models.Models.BedsOf(def.Model, (float)def.FootprintW, (float)def.FootprintD);
            kind.Crop.Add(Drawn(look.Crop, soil: false, look.Soil == null, kind, (0, LeavesToM)));
            kind.Crop.Add(Drawn(look.CropFar, soil: false, look.Soil == null, kind, (LeavesToM, float.MaxValue)));
            if (look.Soil is { } soil) kind.Soil = Drawn(soil, soil: true, false, kind, (0, float.MaxValue));
            if (Inside.Book.Rooms.ContainsKey(def.Model)) foreach (var mat in kind.LookOf.Values) mat.SetShaderParameter("roomlit", 1f);   // no sun comes into a room that is cut open
            kind.Drawn = new (float, float, float)[kind.Buildings.Count];
            for (int k = 0; k < kind.Buildings.Count; k++)
            {
                kind.Drawn[k].Share = -1;   // written by the Apply that sees it first
                var at = BuildingLayer.WorldOf(s.Buildings[kind.Buildings[k]]) * new Transform3D(Basis.Identity, new Vector3(0, look.Y, 0));
                foreach (var mesh in kind.Crop) Place(mesh.All, k * Stride, at);
                if (kind.Soil != null) Place(kind.Soil.All, k * Stride, at);
            }
        }
    }

    public int Made { get; private set; }

    public void PiecesOf(int building, List<Roofs.Piece> into)
    {
        foreach (var kind in _kinds.Values)
        {
            int k = kind.Buildings.IndexOf(building);
            if (k < 0) continue;
            foreach (var mesh in kind.Soil == null ? kind.Crop : kind.Crop.Append(kind.Soil))
                into.Add(new Roofs.Piece(mesh, k, kind.LookOf[mesh], GeometryInstance3D.ShadowCastingSetting.Off, false, false));
        }
    }

    const int Stride = 20;

    SeenMesh Drawn(ArrayMesh mesh, bool soil, bool racks, Kind kind, (float, float) range)
    {
        var mat = new ShaderMaterial { Shader = _shader ??= GD.Load<Shader>("res://art/shaders/leaf.gdshader") };
        mat.SetShaderParameter("soil", soil ? 1f : 0f);
        if (racks) mat.SetShaderParameter("lamp_colour", new Color(1f, 0.80f, 0.95f));   // under their LEDs
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
        AddChild(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var seen = new SeenMesh(many, Transform3D.Identity) { Range = range };
        seen.Resize(kind.Buildings.Count);
        kind.LookOf[seen] = mat;
        return seen;
    }

    static void Place(float[] to, int o, Transform3D at)
    {
        for (int row = 0; row < 3; row++) { for (int c = 0; c < 3; c++) to[o + row * 4 + c] = at.Basis[c][row]; to[o + row * 4 + 3] = at.Origin[row]; }
    }

    static void Write(Kind kind, int k, (float Share, float Lit, float Bright) now)
    {
        float good = Mathf.Clamp((now.Share - 0.2f) / 0.8f, 0, 1);
        void Look(SeenMesh mesh, Color c)
        {
            int o = k * Stride + 12;
            var to = mesh.All;
            to[o] = c.R; to[o + 1] = c.G; to[o + 2] = c.B; to[o + 3] = 1;
            to[o + 4] = now.Lit; to[o + 5] = now.Bright; to[o + 6] = 0.40f + 0.60f * good; to[o + 7] = 0;
            mesh.Changed();
        }
        foreach (var crop in kind.Crop) Look(crop, Pale.Lerp(Colors.White, Mathf.Sqrt(good)));
        if (kind.Soil != null) Look(kind.Soil, Dust.Lerp(Humus, Mathf.Sqrt(good)));
    }
}
