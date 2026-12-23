using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// The soil in the greenhouses as the player sees it with the roofs off (food and soil, 12-23): red dust with a few pale sprouts at the start,
/// near black under a full crop at the end. How good it is is the snapshot's; the look is all that is here.
/// </summary>
public sealed partial class SoilLayer : Node3D
{
    sealed class Beds { public required MeshInstance3D Soil, Crop; public required StandardMaterial3D Earth, Leaf; public float Share = -1; }
    readonly Dictionary<string, Beds> _beds = new(StringComparer.Ordinal);
    int _layout = -1;

    static readonly Color Dust = new(0.40f, 0.175f, 0.09f), Humus = new(0.045f, 0.03f, 0.022f), Pale = new(0.52f, 0.55f, 0.20f), Green = new(0.10f, 0.34f, 0.08f);

    public void Apply(ColonySnapshot s, GameData data, bool roofsOff)
    {
        Visible = roofsOff;
        if (s.LayoutVersion != _layout)
        {
            _layout = s.LayoutVersion;
            foreach (var b in _beds.Values) b.Soil.QueueFree();
            _beds.Clear();
            foreach (var b in s.Buildings) if (b.Soil != null && b.Work == null) _beds[b.Id] = Make(b, data.Buildings[b.Kind]);
        }
        if (!roofsOff || _beds.Count == 0) return;
        foreach (var b in s.Buildings)
        {
            if (b.Soil is not { } soil || !_beds.TryGetValue(b.Id, out var beds)) continue;
            float share = Mathf.Round((float)soil.Share * 200) / 200;   // in half percents: nothing to do on most ticks
            if (share == beds.Share) continue;
            beds.Share = share;
            float good = Mathf.Clamp((share - 0.2f) / 0.8f, 0, 1);
            beds.Earth.AlbedoColor = Dust.Lerp(Humus, Mathf.Sqrt(good));
            beds.Leaf.AlbedoColor = Pale.Lerp(Green, good);
            beds.Crop.Scale = new Vector3(1, 0.35f + 0.85f * good, 1);
        }
    }

    Beds Make(BuildingSnap b, BuildingDef def)
    {
        var (soil, crop, y) = Models.Models.SoilBeds(def.Model, (float)def.FootprintW, (float)def.FootprintD);
        StandardMaterial3D Of(float rough) => new() { VertexColorUseAsAlbedo = true, Roughness = rough };
        var beds = new Beds { Soil = new MeshInstance3D { Mesh = soil }, Crop = new MeshInstance3D { Mesh = crop }, Earth = Of(1), Leaf = Of(0.8f) };
        beds.Soil.MaterialOverride = beds.Earth; beds.Crop.MaterialOverride = beds.Leaf;
        // the crop hangs from the soil, so its height is all that is scaled
        beds.Soil.Transform = BuildingLayer.WorldOf(b) * new Transform3D(Basis.Identity, new Vector3(0, y, 0));
        AddChild(beds.Soil); beds.Soil.AddChild(beds.Crop);
        return beds;
    }
}
