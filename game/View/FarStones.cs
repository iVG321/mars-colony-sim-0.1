using System.Collections.Concurrent;
using System.Threading;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// The loose stones from high up: the very stones <see cref="LooseStones"/> lays, too small to draw one by one, pressed into one picture of the whole plain, about half a metre a pixel.
/// The map's own rocks are in it too, for the shade about their feet: they are drawn as they are from any height. It holds their shape and no light: red how much of the ground they cover, green how high they stand, so the ground's shader lights them by the sun of the moment and leaves them
/// out where wheels, boots and buildings are now. Made from the map's seed each time a colony opens, a chunk at a time on one thread of the lowest priority, the ones the camera looks at
/// first; a chunk that is not done yet looks as the ground does without it, and comes in softly. Nothing of it is in the save. docs/journal/ground-feel.md.
/// </summary>
public sealed class FarStones : IDisposable
{
    readonly LooseStones _stones;
    readonly Func<int, IEnumerable<(float X, float Z, float R, float Narrow, float High, float Yaw)>> _rocks;   // the map's own in a chunk, map metres
    readonly StoneRules.BakeRule _q;
    readonly Vector3 _seam;
    readonly Vector2 _corner;
    readonly int _chunksX, _chunksY, _side, _levels;   // _side: pixels along a chunk; _levels: of half the size each, the last a chunk in four
    readonly RenderingDevice _card = RenderingServer.GetRenderingDevice();
    readonly Rid _picture, _part;
    readonly Texture2Drd _shown = new();
    readonly Image _ready;
    readonly ImageTexture _readyShown;
    readonly float[] _in;                    // how far each chunk has come in, 0 to 1; below 0 not there yet
    readonly ConcurrentQueue<(int Chunk, byte[] Data)> _done = new();
    readonly SemaphoreSlim _room = new(128); // so many finished chunks may wait for their frame (45 MB): what is done while the colony still loads
    readonly CancellationTokenSource _end = new();
    readonly ulong _began = Time.GetTicksMsec();
    LooseStones.Under _under = null!;
    Vector2 _look;
    int _left, _waited;

    double _workMs;
    volatile bool _failed;

    /// <summary>Chunks still to come (screenshots wait for them).</summary>
    public int Left => _left;

    public FarStones(StoneRules rules, LooseStones stones, Func<int, IEnumerable<(float X, float Z, float R, float Narrow, float High, float Yaw)>> rocks, Vector2 corner, int chunksX, int chunksY)
    {
        (_rocks, _seam) = (rocks, rules.Sits.Far);
        (_stones, _q, _corner, _chunksX, _chunksY) = (stones, rules.Bake, corner, chunksX, chunksY);
        _side = rules.Bake.Pixels; _levels = Math.Max(1, (int)Math.Log2(Math.Max(4, _side)) - 1);
        _left = chunksX * chunksY;
        _in = Enumerable.Repeat(-1f, _left).ToArray();
        _ready = Image.CreateEmpty(chunksX, chunksY, false, Image.Format.R8);
        _readyShown = ImageTexture.CreateFromImage(_ready);
        if (_side == 0 || _card == null) { _left = 0; return; }   // turned off, or nothing is drawn at all
        Rid New(int w, int h, RenderingDevice.TextureUsageBits use) => _card.TextureCreate(new RDTextureFormat { Format = RenderingDevice.DataFormat.Bc5UnormBlock, Width = (uint)w, Height = (uint)h, Mipmaps = (uint)_levels, UsageBits = use | RenderingDevice.TextureUsageBits.CanUpdateBit }, new RDTextureView());
        _picture = New(chunksX * _side, chunksY * _side, RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanCopyToBit);
        _part = New(_side, _side, RenderingDevice.TextureUsageBits.CanCopyFromBit);
        _shown.TextureRdRid = _picture;
    }

    /// <summary>The ground is there: the thread sets out from where the base stands (map metres), while the rest of the colony still loads.</summary>
    public void Begin(Vector2 look, LooseStones.Under under)
    {
        (_look, _under) = (look, under);
        if (_left > 0) new Thread(Work) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "far stones" }.Start();
    }

    public void On(ShaderMaterial m)
    {
        if (!_picture.IsValid) return;
        float chunk = ViewStyle.TerrainChunkM;
        m.SetShaderParameter("far_stones", _shown); m.SetShaderParameter("far_stones_in", _readyShown);
        m.SetShaderParameter("far_stones_corner", _corner); m.SetShaderParameter("far_stones_m", new Vector2(_chunksX, _chunksY) * chunk); m.SetShaderParameter("far_stones_px", chunk / _side);
        m.SetShaderParameter("far_stones_seen", _q.Seen); m.SetShaderParameter("far_stones_tone", _q.Tone); m.SetShaderParameter("far_stones_stand", _q.Stands);
        m.SetShaderParameter("far_stones_keep", _q.Keep); m.SetShaderParameter("far_stones_lag", _q.Lag); m.SetShaderParameter("far_stones_lag_from", _q.LagFrom); m.SetShaderParameter("far_stones_lag_seen", _q.LagSeen); m.SetShaderParameter("far_stones_bare", _q.Bare); m.SetShaderParameter("far_stones_seam", _seam);
    }

    /// <summary>Each frame: at most one finished chunk goes to the card, none in a frame that ran late. look: where the camera looks, map metres.</summary>
    /// <param name="covered">Nobody sees it yet: all that is ready goes up, and is there at once.</param>
    public void Follow(double delta, Vector2 look, LooseStones.Under under, bool covered = false)
    {
        if (_left == 0 && _waited < 0) return;
        _look = look; Volatile.Write(ref _under, under);
        if (_failed && _done.IsEmpty) _left = 0;
        bool late = delta > _q.LateS && _waited < 30;
        bool took = false;
        for (int n = 0; (n == 0 ? !late || covered : covered && n < 16) && _done.TryDequeue(out var r); n++)
        {
            took = true;
            _card.TextureUpdate(_part, 0, r.Data);
            int ci = r.Chunk % _chunksX, cj = r.Chunk / _chunksX;
            for (int k = 0; k < _levels; k++)
                _card.TextureCopy(_part, _picture, Vector3.Zero, new Vector3(ci * (_side >> k), cj * (_side >> k), 0), new Vector3(_side >> k, _side >> k, 1), (uint)k, (uint)k, 0, 0);
            _in[r.Chunk] = covered ? 0.999f : 0; _left--;
            _room.Release();
            if (_left == 0) GD.Print($"far stones: the whole plain {(Time.GetTicksMsec() - _began) / 1000f:0.0} s after opening, {_workMs / 1000:0.0} s of work");
        }
        _waited = took ? 0 : _waited + 1;
        bool more = false;
        for (int k = 0; k < _in.Length; k++)
            if (_in[k] >= 0 && _in[k] < 1)
            {
                _in[k] = Math.Min(1, _in[k] + (float)delta / _q.ComesInS); more = true;
                _ready.SetPixel(k % _chunksX, k / _chunksX, new Color(_in[k], 0, 0));
            }
        if (more) _readyShown.Update(_ready);
        else if (_left == 0) _waited = -1;
    }

    /// <summary>Is every chunk there that the camera sees within this far? ahead: which way it looks, map metres.</summary>
    public bool Come(Vector2 eye, Vector2 ahead, float reach)
    {
        if (_left == 0) return true;
        float chunk = ViewStyle.TerrainChunkM;
        for (int k = 0; k < _in.Length; k++)
        {
            if (_in[k] >= 0) continue;
            var to = new Vector2(k % _chunksX + 0.5f, k / _chunksX + 0.5f) * chunk - eye;
            // half the picture is about 45 degrees to a side; the chunk's own size on top
            if (to.Length() < reach && to.Dot(ahead) > 0.7f * to.Length() - chunk) return false;
        }
        return true;
    }

    public void Dispose()
    {
        _end.Cancel();
        _shown.TextureRdRid = new Rid();
        if (_picture.IsValid) { _card.FreeRid(_picture); _card.FreeRid(_part); }
    }

    // ---- the thread: nothing below touches the scene -------------------------------------------------------------------

    void Work()
    {
        var todo = Enumerable.Range(0, _chunksX * _chunksY).ToList();
        var cover = new float[_side * _side]; var high = new float[_side * _side];
        var clock = new System.Diagnostics.Stopwatch();
        try
        {
            while (todo.Count > 0)
            {
                _room.Wait(_end.Token);
                clock.Restart();
                var look = _look;   // where the camera is now: a jump across the map brings that part to the front
                int next = todo.MinBy(k => (new Vector2(k % _chunksX + 0.5f, k / _chunksX + 0.5f) * ViewStyle.TerrainChunkM).DistanceSquaredTo(look));
                todo.Remove(next);
                var data = Press(next % _chunksX, next / _chunksX, Volatile.Read(ref _under), cover, high);
                _workMs += clock.Elapsed.TotalMilliseconds;
                _done.Enqueue((next, data));
            }
        }
        catch (OperationCanceledException) { }
        // anything else on a thread of our own would take the game down with it: say so, and the ground goes without the rest
        catch (Exception e) { GD.PushError($"far stones: {e}"); _failed = true; }
    }

    /// <summary>One chunk's part of the picture, all its levels, ready for the card.</summary>
    byte[] Press(int ci, int cj, LooseStones.Under under, float[] cover, float[] high)
    {
        Array.Clear(cover); Array.Clear(high);
        int n = _side;
        float chunk = ViewStyle.TerrainChunkM, px = chunk / n, ox = ci * chunk, oz = cj * chunk;
        void Lay(int i, int j, float c, float h)
        {
            if (i < 0 || j < 0 || i >= n || j >= n) return;
            int k = j * n + i;
            cover[k] += (1 - cover[k]) * c; high[k] = Math.Max(high[k], high[k] * (1 - c) + h * c);
        }
        _stones.Lying(new Rect2(ox, oz, chunk, chunk), _q.LeastM, under, (mx, mz, r, narrow, tall, yaw) => One(mx, mz, r, narrow, 0.8f * tall * r, yaw));
        foreach (var (mx, mz, r, narrow, tops, yaw) in _rocks(cj * _chunksX + ci)) One(mx, mz, r, narrow, tops, yaw);
        void One(float mx, float mz, float r, float narrow, float tops, float yaw)
        {
            float x = (mx - ox) / px - 0.5f, z = (mz - oz) / px - 0.5f, a = r / px, h = tops / _q.HighM;
            if (a < 0.7f)
            {
                // smaller than a pixel: its share of the four about it
                int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(z); float u = x - i, v = z - j, all = Mathf.Pi * a * a * narrow;
                Lay(i, j, Math.Min(1, all * (1 - u) * (1 - v)), h); Lay(i + 1, j, Math.Min(1, all * u * (1 - v)), h); Lay(i, j + 1, Math.Min(1, all * (1 - u) * v), h); Lay(i + 1, j + 1, Math.Min(1, all * u * v), h);
                return;
            }
            float cos = Mathf.Cos(yaw), sin = Mathf.Sin(yaw);
            for (int j = Mathf.FloorToInt(z - a); j <= Mathf.CeilToInt(z + a); j++)
                for (int i = Mathf.FloorToInt(x - a); i <= Mathf.CeilToInt(x + a); i++)
                {
                    float dx = i - x, dz = j - z, along = dx * cos - dz * sin, across = (dx * sin + dz * cos) / narrow;
                    float c = Math.Clamp(0.5f + a * narrow - Mathf.Sqrt(along * along + across * across) * narrow, 0, 1);
                    if (c > 0) Lay(i, j, c, h);
                }
        }
        // its own pixels, then each level the mean of four of the last
        var data = new byte[Enumerable.Range(0, _levels).Sum(k => (n >> k) * (n >> k))];
        int at = 0;
        for (int k = 0; k < _levels; k++)
        {
            int m = n >> k;
            if (k > 0)
                foreach (var f in new[] { cover, high })
                    for (int j = 0; j < m; j++)
                        for (int i = 0; i < m; i++) f[j * m + i] = 0.25f * (f[4 * j * m + 2 * i] + f[4 * j * m + 2 * i + 1] + f[(4 * j + 2) * m + 2 * i] + f[(4 * j + 2) * m + 2 * i + 1]);
            for (int j = 0; j < m; j += 4)
                for (int i = 0; i < m; i += 4) { Block(cover, m, i, j, data.AsSpan(at, 8)); Block(high, m, i, j, data.AsSpan(at + 8, 8)); at += 16; }
        }
        return data;
    }

    /// <summary>Four by four values as the card keeps them (BC4): the highest, the lowest, and for each which of eight steps between them.</summary>
    static void Block(float[] from, int wide, int x, int y, Span<byte> to)
    {
        float lo = 1, hi = 0;
        for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { float v = from[(y + j) * wide + x + i]; lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
        int top = (int)(Math.Clamp(hi, 0, 1) * 255 + 0.5f), low = (int)(Math.Clamp(lo, 0, 1) * 255 + 0.5f);
        to[0] = (byte)top; to[1] = (byte)low;
        ulong bits = 0;
        if (top > low)
            for (int k = 0; k < 16; k++)
            {
                int step = Math.Clamp((int)((from[(y + (k >> 2)) * wide + x + (k & 3)] * 255 - low) * 7 / (top - low) + 0.5f), 0, 7);   // 7 the highest
                bits |= (ulong)(step == 7 ? 0 : step == 0 ? 1 : 8 - step) << (3 * k);
            }
        for (int b = 0; b < 6; b++) to[2 + b] = (byte)(bits >> (8 * b));
    }
}
