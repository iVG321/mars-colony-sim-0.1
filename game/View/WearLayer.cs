using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Worn ground (ice outpost, 12-22): the sim's grading (RoadsSnap: prints, compacted track, road on a 4 m grid) as the small texture the ground
/// shader already draws wear from (art/shaders/ground.gdshader, wear_map). The sim grades once a sol, so this packs once a sol, on a worker
/// thread, and uploads one image of a texel per cell. No mesh of its own; the fresh wheel marks of the last drives are VehicleLayer's.
/// R: the grade / 3. G: the best grade within a cell (where the shader looks at all, and the road's shoulders). B: the grade run soft at its
/// edges, so a line of cells draws as a band and not as a staircase.
/// Round the base the crew's own feet draw a second, finer sheet over it (FootSnap, 1 m cells, about once an hour): the scuffed yard and the paths.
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

    ImageTexture? _feet;
    int _feetShown = -1, _feetAsked = -1;
    Task<(FootSnap Of, Image Image)>? _feetJob;

    /// <summary>The trodden ground round the base, when the sim has a new picture of it.</summary>
    public void Feet(FootSnap? f)
    {
        var m = _terrain.Material;
        if (_feetJob is { IsCompleted: true } done)
        {
            _feetJob = null;
            var (of, image) = done.Result;
            _feetShown = of.Version;
            if (_feet == null || _feet.GetWidth() != image.GetWidth() || _feet.GetHeight() != image.GetHeight()) _feet = ImageTexture.CreateFromImage(image); else _feet.Update(image);
            m.SetShaderParameter("wear_zone", _feet);
            m.SetShaderParameter("zone_origin", new Vector2((float)of.X0, (float)-of.Y1));
            m.SetShaderParameter("zone_size", new Vector2((float)(of.W * of.CellM), (float)(of.D * of.CellM)));
        }
        if (f == null) { if (_feetShown != -1 && _feetJob == null) { _feetShown = _feetAsked = -1; m.SetShaderParameter("zone_size", new Vector2(1e-4f, 1e-4f)); } return; }
        if (f.Version == _feetAsked || _feetJob != null) return;
        _feetAsked = f.Version;
        _feetJob = Task.Run(() => (f, Pack(f)));
    }

    /// <summary>Blurred over a stride's width (people do not walk in one another's prints), and the most trodden cell nearby for the shader's early out.</summary>
    static Image Pack(FootSnap f)
    {
        int w = f.W, d = f.D;
        var wide = new float[w * d]; var top = new byte[w * d];
        for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
            {
                int at = i + j * w;
                byte a = i > 0 ? f.Level[at - 1] : (byte)0, b = f.Level[at], c = i < w - 1 ? f.Level[at + 1] : (byte)0;
                wide[at] = Math.Max(b * 0.8f, 0.26f * a + 0.5f * b + 0.26f * c); top[at] = Math.Max(a, Math.Max(b, c));
            }
        var px = new byte[w * d * 4];
        for (int j = 0; j < d; j++)
            for (int i = 0; i < w; i++)
            {
                int at = i + j * w;
                float a = j > 0 ? wide[at - w] : 0, b = wide[at], c = j < d - 1 ? wide[at + w] : 0;
                byte t = Math.Max(top[at], Math.Max(j > 0 ? top[at - w] : (byte)0, j < d - 1 ? top[at + w] : (byte)0));
                px[4 * at] = f.Level[at]; px[4 * at + 1] = t; px[4 * at + 2] = (byte)Math.Min(255, Math.Max(b * 0.9f, 0.26f * a + 0.5f * b + 0.26f * c)); px[4 * at + 3] = 255;
            }
        return Image.CreateFromData(w, d, false, Image.Format.Rgba8, px);
    }

    public void Apply(RoadsSnap? r)
    {
        if (_job is { IsCompleted: true } done)
        {
            _job = null;
            var (version, image) = done.Result;
            _shown = version;
            if (_texture == null || _texture.GetWidth() != image.GetWidth()) _texture = ImageTexture.CreateFromImage(image); else _texture.Update(image);
            _terrain.Material.SetShaderParameter("wear_map", _texture);
            _terrain.Material.SetShaderParameter("wear_on", 1f);   // only now: with no map yet the whole plain read as road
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
        m.SetShaderParameter("map_origin", new Vector2((float)r.X0, (float)-r.Y1));
        m.SetShaderParameter("map_size", new Vector2((float)(r.W * r.CellM), (float)(r.D * r.CellM)));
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
