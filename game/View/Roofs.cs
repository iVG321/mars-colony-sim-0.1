using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>What the player wants of the roofs (R). Auto: the building one looks at close up opens by itself; On: none does; Off: all are open.</summary>
public enum RoofsAre { Auto, On, Off }

/// <summary>data/inside.json, by_itself: when the roof of the building one looks at goes by itself.</summary>
public sealed record RoofRules(float OpenM, float ShutM, float FadeS, float SettleS, float ReachM, float HoldM, float HighM);

/// <summary>
/// Close up, the roof of the building in the middle of the screen fades away by itself and comes back when one looks elsewhere (Ivo, 26 Dec 2026: "that was a nice
/// touch and i kinda miss that"). The layers draw every building of a kind as one, so the one that opens has its roof taken out of its layers and drawn here, by itself,
/// with what shows only once the roof is off beside it (SeenMesh's own numbers, so whatever moves or lights up goes on doing it). All else stays where it is.
/// With all roofs off (R) its layers draw it as they do the others.
/// </summary>
public sealed partial class Roofs : Node3D
{
    /// <summary>One part of one building in a layer: Roof goes with the roof, else it shows only without one. Shades: its shadow stays when it is gone.</summary>
    public readonly record struct Piece(SeenMesh Of, int At, Material Look, GeometryInstance3D.ShadowCastingSetting Shadow, bool Roof, bool Shades);

    /// <summary>A layer with parts that come or go with the roofs.</summary>
    public interface ILayer
    {
        /// <summary>Another number: its meshes were made again.</summary>
        int Made { get; }
        void PiecesOf(int building, List<Piece> into);
    }

    sealed class Drawn
    {
        public Piece Piece;
        public required MultiMesh Mesh;
        public required MultiMeshInstance3D Node;
        public required float[] Floats;
        public int Seen = -1;
    }

    sealed class Opened
    {
        public required string Id;
        public int Building;
        public TurnedBox Box;
        public float Off;            // 0 its roof is on, 1 off
        public int Warm;             // frames left of a roof that only looks as if it were on (Warmed)
        public readonly List<Drawn> Parts = new();
    }

    readonly RoofRules _q = Inside.Book.ByItself;
    readonly ILayer[] _layers;
    readonly Banks _banks;
    readonly List<Opened> _open = new();
    readonly List<(string Id, int Building, TurnedBox Box)> _rooms = new();
    readonly List<Piece> _pieces = new();
    int _made = -1;
    bool _near, _all, _held, _warmed;
    string? _middle, _next;
    float _nextS;

    public Roofs(Banks banks, params ILayer[] layers) { Name = "Roofs"; _banks = banks; _layers = layers; }

    /// <summary>Once a frame, before See. focus: the ground in the middle of the screen; eye: the lens, highM over it. may: no roof goes by itself otherwise. all: every roof is off.</summary>
    public void Move(ColonySnapshot s, BuildingLayer buildings, float dt, Vector3 focus, Vector3 eye, float highM, float viewM, bool may, bool all)
    {
        int made = 0;
        foreach (var l in _layers) made = made * 31 + l.Made;
        if (made != _made) { _made = made; Again(s, buildings.WithInside()); }
        _all = all;
        _near = may && viewM <= (_near ? _q.ShutM : _q.OpenM);
        // what one sees in the middle is a wall or a roof, not the ground behind it: that far up the line of sight, though never far off when one looks along the plain
        var back = new Vector2(eye.X - focus.X, eye.Z - focus.Z) * (_q.HighM / Mathf.Max(highM, 0.1f));
        back = back.LimitLength(2 * _q.HighM);
        var there = _near ? Middle(focus.X + back.X, -focus.Z - back.Y) : null;
        // no hurry: what one only passes over stays shut. Zoomed out they close at once
        if (!_near) _middle = _next = null;
        else if (there == _middle) _next = there;
        else if (there != _next) { _next = there; _nextS = 0; }
        else if ((_nextS += dt) >= _q.SettleS) _middle = there;
        if (_middle != null && !_open.Any(o => o.Id == _middle) && _rooms.FindIndex(r => r.Id == _middle) is var at and >= 0) Start(_rooms[at]);
        float step = _q.FadeS > 0 ? Mathf.Min(dt, 0.1f) / _q.FadeS : 1;
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            var o = _open[i];
            o.Off = Mathf.MoveToward(o.Off, o.Id == _middle ? 1 : 0, step);
            if (o.Warm > 0) o.Warm--;
            else if (o.Off <= 0 && o.Id != _middle) { End(o); _open.RemoveAt(i); continue; }
            Show(o);
        }
    }

    /// <summary>For the album's picture: every roof is on, whatever is open now.</summary>
    public void Hold(bool on) { _held = on; foreach (var o in _open) Show(o); }

    /// <summary>Is there no roof over this spot (scene metres)? Whoever is indoors elsewhere is not drawn and cannot be picked.</summary>
    public bool Shows(Vector3 at)
    {
        if (_held) return false;
        if (_all) return true;
        foreach (var o in _open) if (o.Off > 0 && o.Box.Holds(at.X, -at.Z)) return true;
        return false;
    }

    /// <summary>How far the roof of this building is off by itself (0 on, 1 off).</summary>
    public float OffOf(string id)
    {
        if (!_held) foreach (var o in _open) if (o.Id == id) return o.Warm > 0 ? 0 : Mathf.SmoothStep(0, 1, o.Off);
        return 0;
    }

    /// <summary>Once a frame: what is in view of them, as its layer has it now.</summary>
    public void See()
    {
        foreach (var o in _open)
            foreach (var d in o.Parts)
            {
                if (!d.Node.Visible) continue;
                bool seen = d.Piece.Of.Shown(d.Piece.At);
                d.Mesh.VisibleInstanceCount = seen ? 1 : 0;
                if (!seen || d.Seen == d.Piece.Of.Version) continue;
                d.Seen = d.Piece.Of.Version;
                Array.Copy(d.Piece.Of.All, d.Piece.At * d.Floats.Length, d.Floats, 0, d.Floats.Length);
                d.Mesh.Buffer = d.Floats;
            }
    }

    /// <summary>The building in the middle, or the nearest one within reach of it. The one that is open keeps its place until another is nearer by a good step.</summary>
    string? Middle(double x, double y)
    {
        string? best = null; double least = _q.ReachM;
        foreach (var (id, _, box) in _rooms)
        {
            double reach = box.Hx + box.Hy + _q.ReachM + _q.HoldM;
            if (Math.Abs(box.X - x) > reach || Math.Abs(box.Y - y) > reach) continue;
            var (lx, ly) = box.Local(x, y);
            double dx = Math.Abs(lx) - box.Hx, dy = Math.Abs(ly) - box.Hy;
            double off = dx > 0 && dy > 0 ? Math.Sqrt(dx * dx + dy * dy) : Math.Max(dx, dy);   // below 0: this far inside it
            if (id == _middle) off -= _q.HoldM;
            if (off <= least) (best, least) = (id, off);
        }
        return best;
    }

    /// <summary>The layers have other meshes now: what is open is taken out of the new ones, and what stands no more is forgotten.</summary>
    void Again(ColonySnapshot s, IReadOnlyList<int> rooms)
    {
        foreach (var o in _open) End(o);
        _rooms.Clear();
        foreach (int i in rooms) _rooms.Add((s.Buildings[i].Id, i, s.Buildings[i].Box));
        for (int i = _open.Count - 1; i >= 0; i--)
        {
            int at = _rooms.FindIndex(r => r.Id == _open[i].Id);
            if (at < 0) { _open.RemoveAt(i); continue; }
            (_open[i].Building, _open[i].Box) = (_rooms[at].Building, _rooms[at].Box);
            Take(_open[i]);
        }
        if (_middle != null && _rooms.All(r => r.Id != _middle)) _middle = null;
        if (_warmed || _rooms.Count == 0) return;
        _warmed = true;   // the card makes its programs ready for a fading roof now, not at the first one: under a roof that is still whole nobody sees it
        Fading(BuildingLayer.BagsMaterial(false));
        Start(_rooms[0], warm: 3);
    }

    void Start((string Id, int Building, TurnedBox Box) room, int warm = 0)
    {
        var o = new Opened { Id = room.Id, Building = room.Building, Box = room.Box, Warm = warm };
        Take(o);
        _open.Add(o);
    }

    void Take(Opened o)
    {
        _pieces.Clear();
        foreach (var l in _layers) l.PiecesOf(o.Building, _pieces);
        foreach (var p in _pieces)
        {
            var like = p.Of.Mesh;
            var mesh = new MultiMesh { TransformFormat = like.TransformFormat, UseColors = like.UseColors, UseCustomData = like.UseCustomData, Mesh = like.Mesh, InstanceCount = 1 };
            var node = new MultiMeshInstance3D { Multimesh = mesh, MaterialOverride = Fading((ShaderMaterial)p.Look), CastShadow = p.Shadow };
            AddChild(node);
            if (p.Roof) p.Of.Leave(p.At, true);
            o.Parts.Add(new Drawn { Piece = p, Mesh = mesh, Node = node, Floats = new float[p.Of.Stride] });
        }
        Show(o);
    }

    void End(Opened o)
    {
        foreach (var d in o.Parts) { if (d.Piece.Roof) d.Piece.Of.Leave(d.Piece.At, false); d.Node.Visible = false; d.Node.QueueFree(); }
        o.Parts.Clear();
        _banks.Open(o.Id, 0);
    }

    void Show(Opened o)
    {
        float off = _held ? 0 : Mathf.SmoothStep(0, 1, o.Off);
        if (o.Warm > 0 && !_held) off = Mathf.Max(off, 1e-4f);
        foreach (var d in o.Parts)
        {
            if (!d.Piece.Roof)
            {
                // it comes just where the roof goes; once all of it is there it is drawn as in any open room. With all roofs off its layer draws it
                d.Node.Visible = off > 0 && !_all;
                d.Node.MaterialOverride = off < 1 ? Fading((ShaderMaterial)d.Piece.Look) : d.Piece.Look;
                d.Node.SetInstanceShaderParameter("gone", new Vector2(-off, 0));
                continue;
            }
            bool gone = off >= 1 || _all && !_held;
            d.Node.Visible = !gone || d.Piece.Shades;
            d.Node.CastShadow = gone && d.Piece.Shades ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : d.Piece.Shadow;
            d.Node.SetInstanceShaderParameter("gone", new Vector2(gone ? 0 : off, d.Piece.Shades || gone ? 0 : off));
        }
        _banks.Open(o.Id, off);
    }

    static readonly Dictionary<ShaderMaterial, ShaderMaterial> Fadings = new();
    static readonly Dictionary<Shader, Shader> FadingShaders = new();

    /// <summary>The same look with a share of it left out (FADE in its shader), so no roof that stays pays for it.</summary>
    static ShaderMaterial Fading(ShaderMaterial of)
    {
        if (Fadings.TryGetValue(of, out var m)) return m;
        if (!FadingShaders.TryGetValue(of.Shader, out var shader))
            FadingShaders[of.Shader] = shader = new Shader { Code = of.Shader.Code.Replace("shader_type spatial;", "shader_type spatial;\n#define FADE") };
        m = (ShaderMaterial)of.Duplicate();
        m.Shader = shader;
        return Fadings[of] = m;
    }
}
