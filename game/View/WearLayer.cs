using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Worn ground (ice outpost, 12-22): the sim's grading (RoadsSnap: prints, compacted track, road on a 4 m grid) as the small texture the ground
/// shader already draws wear from (art/shaders/ground.gdshader, wear_map). The sim grades once a sol, so this packs once a sol, on a worker
/// thread, and uploads one image of a texel per cell. No mesh of its own; the fresh wheel marks of the last drives are VehicleLayer's.
/// R: the grade / 3. G: the best grade within a cell (where the shader looks at all, and the road's shoulders). B: the grade run soft at its
/// edges, so a line of cells draws as a band and not as a staircase.
/// </summary>
public sealed class WearLayer
{
    readonly TerrainLayer _terrain;
    ImageTexture? _texture;
    int _shown = -1;
    Task<(int Version, Image Image)>? _job;

    public WearLayer(TerrainLayer terrain) => _terrain = terrain;

    /// <summary>True when the ground shows the latest grading (screenshots wait for it).</summary>
    public bool Settled { get; private set; } = true;

    public void Apply(RoadsSnap? r)
    {
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            var (version, image) = done.Result;
            _shown = version;
            if (_texture == null || _texture.GetWidth() != image.GetWidth()) _texture = ImageTexture.CreateFromImage(image); else _texture.Update(image);
            _terrain.Material.SetShaderParameter("wear_map", _texture);
        }
        Settled = _job == null && (r?.Version ?? -1) == _shown;
        if (r == null)
        {
            // another colony loaded with nothing driven yet
            if (_shown != -1 && _job == null) { _shown = -1; _terrain.Material.SetShaderParameter("wear_on", 0f); }
            return;
        }
        if (r.Version == _shown || _job != null) return;
        var m = _terrain.Material;
        m.SetShaderParameter("zone_size", new Vector2(1e-4f, 1e-4f));   // no finer sheet for a build zone: the map's is all there is
        m.SetShaderParameter("map_origin", new Vector2((float)r.X0, (float)-r.Y1));
        m.SetShaderParameter("map_size", new Vector2((float)(r.W * r.CellM), (float)(r.D * r.CellM)));
        m.SetShaderParameter("wear_on", 1f);
        _job = Task.Run(() => (r.Version, Pack(r)));
    }

    static Image Pack(RoadsSnap r)
    {
        int w = r.W, d = r.D;
        var px = new byte[w * d * 4];
        for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
            {
                int best = 0; float soft = 0;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int x = i + di, y = j + dj;
                        if (x < 0 || y < 0 || x >= w || y >= d) continue;
                        int s = r.Stage[x + y * w];
                        if (s == 0) continue;
                        if (s > best) best = s;
                        soft += s * (di == 0 ? 0.5f : 0.25f) * (dj == 0 ? 0.5f : 0.25f);
                    }
                if (best == 0) continue;
                int own = r.Stage[i + j * w], at = 4 * (i + j * w);
                px[at] = (byte)(own * 85); px[at + 1] = (byte)(best * 85);
                px[at + 2] = (byte)Math.Min(255, Math.Min(best, 0.7f * own + 0.55f * soft) * 85);
                px[at + 3] = 255;
            }
        return Image.CreateFromData(w, d, false, Image.Format.Rgba8, px);
    }
}
