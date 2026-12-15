using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// Draws every building from the snapshot with the real models: one MultiMesh per model part per kind, so 10 buildings
/// or 3000 cost the same handful of draw calls. The state (switched off, worn, cut, windows lit at night) goes into each
/// instance's custom data, rewritten only for a kind whose state changed.
/// </summary>
public sealed partial class BuildingLayer : Node3D
{
    static Shader? _shader;
    static readonly Dictionary<(Color?, PartLayer, float), ShaderMaterial> Materials = new();

    sealed class KindSet
    {
        public required string Kind;
        public required Model Model;
        public readonly List<int> Buildings = new();       // snapshot indices
        public readonly List<(MultiMesh Mesh, MultiMeshInstance3D Node, ModelPart Part)> Parts = new();
        public float[] State = Array.Empty<float>();       // per building: r g b
        public bool Dirty = true;
    }

    readonly Dictionary<string, KindSet> _kinds = new(StringComparer.Ordinal);
    readonly List<Label3D> _labels = new();
    bool _cutaway = true;

    public float IndoorFloorY { get; private set; } = 0.42f;

    /// <summary>Once, from the first snapshot: buildings do not move.</summary>
    public void Build(ColonySnapshot s, GameData data)
    {
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (!_kinds.TryGetValue(b.Kind, out var set))
            {
                var def = data.Buildings[b.Kind];
                var model = Models.Models.For(def.Model, (float)def.FootprintW, (float)def.FootprintD, HeightOf(def.Model), AccentOf(data.Spine.FamilyBand[def.Family]));
                _kinds[b.Kind] = set = new KindSet { Kind = b.Kind, Model = model };
                if (def.Model == "habitat_h1" && model.FloorY > 0) IndoorFloorY = model.FloorY;
            }
            set.Buildings.Add(i);
        }
        foreach (var set in _kinds.Values)
        {
            int n = set.Buildings.Count;
            set.State = new float[n * 3];
            for (int k = 0; k < n; k++) { set.State[k * 3 + 1] = 1; }
            foreach (var part in set.Model.Parts)
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh };
                mm.InstanceCount = n;
                var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Material(part) };
                if (part.Layer is PartLayer.Window or PartLayer.Lamp or PartLayer.Floor) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                AddChild(node);
                set.Parts.Add((mm, node, part));
            }
            WriteBuffers(s, set);
        }
        SetCutaway(_cutaway);
    }

    /// <summary>Roof off: the floors, furniture and colonists inside show.</summary>
    public void SetCutaway(bool on)
    {
        _cutaway = on;
        foreach (var set in _kinds.Values)
            foreach (var (_, node, part) in set.Parts)
                node.Visible = part.Layer == PartLayer.Floor ? on : !(on && (part.InRoof || part.Layer is PartLayer.Roof or PartLayer.RoofTrim));
    }

    public bool Cutaway => _cutaway;

    /// <summary>Per snapshot: the state of each building, written only where it changed.</summary>
    public void Apply(ColonySnapshot s, float night)
    {
        // the tint follows how much of the building's power went missing, not its worst part:
        // a base whose bunks dropped but whose life support runs is lightly marked, not drawn as dead
        var missingW = new Dictionary<string, double>(StringComparer.Ordinal);
        var anyCut = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            anyCut.Add(c.BuildingId);
            if (c.Resource == "power") missingW[c.BuildingId] = missingW.GetValueOrDefault(c.BuildingId) + Math.Max(0, c.AskedPerS - c.GotPerS);
        }
        float nightQ = Mathf.Round(night * 20) / 20;
        foreach (var set in _kinds.Values)
        {
            for (int k = 0; k < set.Buildings.Count; k++)
            {
                var b = s.Buildings[set.Buildings[k]];
                bool stopped = b.Off || b.WornOut;
                float g = b.WornOut ? 0.3f : b.Off ? 0.42f : 1f;
                float cut = 0f;
                if (!stopped && anyCut.Contains(b.Id))
                {
                    double miss = missingW.GetValueOrDefault(b.Id), asked = miss + Math.Max(0, b.PowerW);
                    cut = asked > 1 ? 0.15f + 0.45f * (float)(miss / asked) : 0.35f;
                    cut = Mathf.Round(cut * 20) / 20; // quantised, so small swings do not rewrite the buffers
                }
                bool powered = !stopped && b.PowerW > 1;
                float r = nightQ * (powered ? 1f : stopped ? 0f : 0.15f);
                int o = k * 3;
                if (set.State[o] != r || set.State[o + 1] != g || set.State[o + 2] != cut)
                {
                    set.State[o] = r; set.State[o + 1] = g; set.State[o + 2] = cut;
                    set.Dirty = true;
                }
            }
            if (set.Dirty) WriteBuffers(s, set);
        }
    }

    void WriteBuffers(ColonySnapshot s, KindSet set)
    {
        int n = set.Buildings.Count;
        foreach (var (mm, _, part) in set.Parts)
        {
            var buf = new float[n * 16];
            for (int k = 0; k < n; k++)
            {
                var xf = WorldOf(s.Buildings[set.Buildings[k]]) * part.At;
                int o = k * 16;
                var bs = xf.Basis;
                buf[o + 0] = bs.Column0.X; buf[o + 1] = bs.Column1.X; buf[o + 2] = bs.Column2.X; buf[o + 3] = xf.Origin.X;
                buf[o + 4] = bs.Column0.Y; buf[o + 5] = bs.Column1.Y; buf[o + 6] = bs.Column2.Y; buf[o + 7] = xf.Origin.Y;
                buf[o + 8] = bs.Column0.Z; buf[o + 9] = bs.Column1.Z; buf[o + 10] = bs.Column2.Z; buf[o + 11] = xf.Origin.Z;
                buf[o + 12] = set.State[k * 3]; buf[o + 13] = set.State[k * 3 + 1]; buf[o + 14] = set.State[k * 3 + 2]; buf[o + 15] = 0;
            }
            mm.Buffer = buf;
        }
        set.Dirty = false;
    }

    /// <summary>A building's place in the scene: sim x east, y north -> Godot x, -z; turned about up.</summary>
    public static Transform3D WorldOf(BuildingSnap b) =>
        new(new Basis(Vector3.Up, Mathf.DegToRad(-(float)b.RotDeg)), new Vector3((float)b.X, 0, (float)-b.Y));

    readonly List<(OmniLight3D Light, int Index)> _cabins = new();

    /// <summary>A warm light in each pressurised room while it has power at night, so the base reads as lived in (small colonies only).</summary>
    public void CabinLights(ColonySnapshot s, float night)
    {
        if (_cabins.Count == 0 && s.Buildings.Count <= 60)
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!b.Indoor) continue;
                var light = new OmniLight3D
                {
                    LightColor = ViewStyle.CabinLight, OmniRange = Mathf.Max((float)b.HalfX, (float)b.HalfY) + 4f, OmniAttenuation = 1.2f,
                    ShadowEnabled = false, Position = new Vector3((float)b.X, 3.2f, (float)-b.Y),
                };
                AddChild(light);
                _cabins.Add((light, i));
            }
        foreach (var (light, i) in _cabins)
        {
            var b = s.Buildings[i];
            bool powered = !b.Off && !b.WornOut && b.PowerW > 1;
            light.LightEnergy = night * (powered ? 2.2f : 0.15f);
            light.Visible = night > 0.02f;
        }
    }

    /// <summary>Plain labels over cut or switched-off buildings, while the colony is small enough to read them.</summary>
    public void Labels(ColonySnapshot s, IReadOnlyDictionary<string, string> lines)
    {
        int i = 0;
        if (s.Buildings.Count <= 60)
            foreach (var b in s.Buildings)
            {
                if (!lines.TryGetValue(b.Id, out var text)) continue;
                if (i >= _labels.Count)
                {
                    var l = new Label3D
                    {
                        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 22, PixelSize = 0.0005f, OutlineSize = 7,
                        Modulate = new Color(1f, 0.82f, 0.55f), OutlineModulate = new Color(0, 0, 0, 0.85f), NoDepthTest = true, FixedSize = true,
                    };
                    AddChild(l);
                    _labels.Add(l);
                }
                var lab = _labels[i++];
                lab.Text = text;
                var def = Mathf.Max((float)b.HalfX, (float)b.HalfY);
                lab.Position = new Vector3((float)b.X, HeightOfKind(b.Kind) + 1.2f + def * 0.05f, (float)-b.Y);
                lab.Visible = true;
            }
        for (; i < _labels.Count; i++) _labels[i].Visible = false;
    }

    readonly Dictionary<string, float> _heights = new(StringComparer.Ordinal);
    public float HeightOfKind(string kind) => _heights.TryGetValue(kind, out var h) ? h : 3f;

    public void RememberHeights(GameData data)
    {
        foreach (var (id, def) in data.Buildings) _heights[id] = HeightOf(def.Model);
    }

    /// <summary>Model heights (m), from the old view data's heights for these models.</summary>
    public static float HeightOf(string model) => model switch
    {
        "habitat_h1" => 4.9f, "airlock" => 3.3f, "solar_tile" => 2.6f, "battery_bank" => 1.6f, "kilopower" => 3.0f,
        _ => 2.5f,
    };

    static Color AccentOf(string band) => band switch
    {
        "life_support" => ViewStyle.LifeSupportTeal,
        "homes" => new Color(0.55f, 0.62f, 0.85f),
        "food" => new Color(0.45f, 0.72f, 0.35f),
        "industry" => new Color(0.78f, 0.55f, 0.32f),
        "research" => new Color(0.62f, 0.45f, 0.82f),
        _ => ViewStyle.Structure,
    };

    static ShaderMaterial Material(ModelPart part)
    {
        var key = (part.Colour, part.Layer, part.Surface);
        if (Materials.TryGetValue(key, out var m)) return m;
        _shader ??= GD.Load<Shader>("res://art/shaders/parts.gdshader");
        m = new ShaderMaterial { Shader = _shader };
        m.SetShaderParameter("base_colour", part.Colour ?? Colors.White);
        m.SetShaderParameter("vertex_colour", part.Colour == null ? 1f : 0f);
        m.SetShaderParameter("surface", part.Surface);
        m.SetShaderParameter("window", part.Layer == PartLayer.Window ? 1f : 0f);
        m.SetShaderParameter("lamp", part.Layer == PartLayer.Lamp ? 1f : 0f);
        m.SetShaderParameter("body", part.Layer is PartLayer.Body or PartLayer.Roof ? 1f : 0f);
        Materials[key] = m;
        return m;
    }

    /// <summary>A shared parts material for a plain colour (the colonists' layer uses it too).</summary>
    public static ShaderMaterial VertexMaterial() => Material(new ModelPart(new BoxMesh(), Transform3D.Identity, null, PartLayer.Trim, 0f));
}
