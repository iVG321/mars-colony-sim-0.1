using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;
using Model = MarsColony.View.Models.Model;

namespace MarsColony.View;

/// <summary>
/// What shows that a building is upgraded: each upgrade has a model of its own (Models.Upgrades.cs), standing where data/upgrades.json puts it on
/// that kind of building. One MultiMesh a part for every building that has it, drawn only where the camera looks, so a big colony costs what a
/// small one does. While the crew fit it, it goes up like a building site; it comes out the same way. What moves on it moves while its building runs.
/// </summary>
public sealed partial class UpgradeLayer : Node3D
{
    sealed class Fitted
    {
        public required UpgradeModel Look;
        public required float PerS;
        public bool Site, Sealed;
        /// <summary>The building each stands on, and the job that puts it there or takes it off (-1: it is on).</summary>
        public readonly List<(int Host, int Job)> At = new();
        public readonly List<(SeenMesh Mesh, MultiMeshInstance3D Node, ModelPart Part)> Parts = new();
        public Transform3D[] Worlds = Array.Empty<Transform3D>();
        public float[] State = Array.Empty<float>(), Speed = Array.Empty<float>(), Turned = Array.Empty<float>();   // state: r g b a copy
        public bool[] Runs = Array.Empty<bool>();
        public (string, string)[] Ids = Array.Empty<(string, string)>();
        public Transform3D[] Pose = Array.Empty<Transform3D>();
    }

    static readonly Dictionary<(string Upgrade, string Kind), UpgradeModel> Looks = new();
    readonly Dictionary<(string Upgrade, string Kind, bool Site), Fitted> _sets = new();
    readonly Dictionary<(string Building, string Upgrade), (float Speed, float Turned)> _kept = new();
    float[] _state = Array.Empty<float>();
    int _shown;
    const float WindUpS = 2.5f, SeenHighM = 6;

    /// <summary>Names in the data the view does not know stop the game at its start, not when the first is fitted.</summary>
    public static void Check(GameData data) { foreach (var u in data.Upgrades.Values) Models.Models.CheckLook(u); }

    static UpgradeModel LookOf(UpgradeDef u, string kind, GameData data)
    {
        if (Looks.TryGetValue((u.Id, kind), out var look)) return look;
        var def = data.Buildings[kind];
        return Looks[(u.Id, kind)] = Models.Models.Upgrade(u, def, BuildingLayer.HeightOf(def.Model), () => BuildingLayer.ModelOf(def, data));
    }

    /// <summary>What is fitted where, as one number: another one means the sets are written again.</summary>
    static int Signature(ColonySnapshot s, GameData data)
    {
        var h = new HashCode();
        h.Add(s.LayoutVersion); h.Add(s.Buildings.Count);
        foreach (var u in s.Upgrades) h.Add(u);
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (b.Fits.Count > 0) { h.Add(i); foreach (var f in b.Fits) h.Add(f); }
            if (b.Work != null && data.Buildings[b.Kind].Fit != null) { h.Add(i); h.Add(b.Work.Down); }
        }
        return h.ToHashCode() | 1;
    }

    /// <summary>Per snapshot, after the buildings took it: what is fitted, how far each job is, and which buildings run.</summary>
    public void Draw(ColonySnapshot s, GameData data, BuildingLayer buildings)
    {
        int now = Signature(s, data);
        if (now != _shown) { _shown = now; Build(s, data); }
        if (_sets.Count == 0) return;
        buildings.CopyState(ref _state, s);
        foreach (var set in _sets.Values)
        {
            bool dirty = false;
            for (int k = 0; k < set.At.Count; k++)
            {
                var (host, job) = set.At[k];
                var b = s.Buildings[host];
                set.Runs[k] = !b.Off && !b.WornOut && b.Work == null && b.PowerW > 1 && b.Run >= 0.05;
                float r = _state[host * 3], g = _state[host * 3 + 1], c = _state[host * 3 + 2];
                if (job >= 0 && s.Buildings[job].Work is { } w)
                {
                    float done = Mathf.Round((float)(w.Down ? 1 - w.Done : w.Built) * 100) / 100;
                    (r, g, c) = (0, 1, Mathf.Clamp(done, 0.001f, 1));
                }
                int o = k * 3;
                if (set.State[o] == r && set.State[o + 1] == g && set.State[o + 2] == c) continue;
                set.State[o] = r; set.State[o + 1] = g; set.State[o + 2] = c;
                foreach (var (mesh, _, part) in set.Parts) { var a = mesh.All; int at = k * 16 + 12; if (!part.Bags) a[at] = r; a[at + 1] = g; a[at + 2] = c; }
                dirty = true;
            }
            if (dirty) foreach (var (mesh, _, _) in set.Parts) mesh.Changed();
        }
    }

    void Build(ColonySnapshot s, GameData data)
    {
        foreach (var set in _sets.Values)
        {
            foreach (var (_, node, _) in set.Parts) node.QueueFree();
        }
        _sets.Clear();
        // who is being worked on, by where it stands: a fitting job lies over its building, on the very spot
        var jobs = new List<(int Job, int Host, UpgradeDef Fit, bool Down)>();
        for (int i = 0; i < s.Buildings.Count; i++)
            if (s.Buildings[i] is { Work: { } w } j && data.Buildings[j.Kind].Fit is { } fit)
                for (int k = 0; k < s.Buildings.Count; k++)
                    if (s.Buildings[k] is { Work: null } o && Math.Abs(o.X - j.X) < 0.01 && Math.Abs(o.Y - j.Y) < 0.01) { jobs.Add((i, k, fit, w.Down)); break; }
        foreach (var (job, host, fit, _) in jobs) Put(fit, host, job);
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (b.Work != null) continue;
            foreach (var f in All ? Every(data, b.Kind) : b.Fits)
                if (data.Upgrades.TryGetValue(f, out var u) && !jobs.Any(x => x.Host == i && x.Fit == u)) Put(u, i, -1);
            foreach (var g in All ? data.Upgrades.Values.Where(x => x.Global).Select(x => x.Id) : s.Upgrades)
                if (data.Upgrades.TryGetValue(g, out var u) && u.Fits.Contains(b.Kind)) Put(u, i, -1);
        }
        void Put(UpgradeDef u, int host, int job)
        {
            string kind = s.Buildings[host].Kind;
            var key = (u.Id, kind, job >= 0);
            if (!_sets.TryGetValue(key, out var set))
                _sets[key] = set = new Fitted { Look = LookOf(u, kind, data), PerS = (float)u.Look.PerMin / 60, Site = job >= 0, Sealed = LockLayer.Sealed(data.Buildings[kind], BuildingLayer.ModelOf(data.Buildings[kind], data)) };
            set.At.Add((host, job));
        }
        foreach (var ((upgrade, kind, site), set) in _sets)
        {
            int n = set.At.Count;
            bool litRoom = BuildingLayer.ModelOf(data.Buildings[kind], data).Parts.Any(p => p.Room != null);
            set.Worlds = set.At.Select(a => BuildingLayer.WorldOf(s.Buildings[a.Host])).ToArray();
            set.State = new float[n * 3]; Array.Fill(set.State, -1);   // the first Draw writes it
            set.Speed = new float[n]; set.Turned = new float[n]; set.Runs = new bool[n];
            set.Pose = new Transform3D[set.Look.Moves.Count];
            foreach (var part in set.Look.Still.Parts.Concat(set.Look.Moves.Select(m => m.Part)))
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh };
                var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = BuildingLayer.FitMaterial(part, set.Look.Still, site, litRoom) };
                if (part.Layer is PartLayer.Window or PartLayer.Lamp or PartLayer.Floor) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                AddChild(node);
                var seen = new SeenMesh(mm, part.At);
                seen.Resize(n);
                for (int k = 0; k < n; k++) { PutAt(seen.All, k, set.Worlds[k] * part.At); seen.All[k * 16 + 15] = (float)s.Buildings[set.At[k].Host].Z; if (part.Bags) seen.All[k * 16 + 12] = Docked(s, data, set.At[k].Host); }
                set.Parts.Add((seen, node, part));
            }
            for (int k = 0; k < n; k++)
            {
                (set.Speed[k], set.Turned[k]) = _kept.GetValueOrDefault((s.Buildings[set.At[k].Host].Id, upgrade));
                Turn(set, k, 0);
            }
            set.Ids = set.At.Select(a => (s.Buildings[a.Host].Id, upgrade)).ToArray();
        }
        _cut = null;
    }

    /// <summary>How wide the room or passage at each side of a building is (its +x, +z, -x and -z side), half of it in quarter metres, five bits a side: bags.gdshader keeps out of it with the roofs off.</summary>
    static float Docked(ColonySnapshot s, GameData data, int host)
    {
        var h = s.Buildings[host]; var hd = data.Buildings[h.Kind];
        var from = BuildingLayer.WorldOf(h).AffineInverse();
        float hx = (float)hd.FootprintW / 2, hz = (float)hd.FootprintD / 2;
        var sides = new int[4];
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var o = s.Buildings[i];
            if (i == host || Math.Abs(o.X - h.X) + Math.Abs(o.Y - h.Y) > 40 || !data.Buildings.TryGetValue(o.Kind, out var od) || !od.Pressurised || od.Fit != null) continue;
            var to = from * BuildingLayer.WorldOf(o);
            float ow = (float)od.FootprintW / 2, dp = (float)od.FootprintD / 2;
            float x = Mathf.Abs(to.Basis.Column0.X) * ow + Mathf.Abs(to.Basis.Column2.X) * dp, z = Mathf.Abs(to.Basis.Column0.Z) * ow + Mathf.Abs(to.Basis.Column2.Z) * dp;
            const float near = 0.7f;
            int side = Mathf.Abs(Mathf.Abs(to.Origin.X) - hx - x) < near && Mathf.Abs(to.Origin.Z) < z ? to.Origin.X > 0 ? 0 : 2
                : Mathf.Abs(Mathf.Abs(to.Origin.Z) - hz - z) < near && Mathf.Abs(to.Origin.X) < x ? to.Origin.Z > 0 ? 1 : 3 : -1;
            if (side >= 0) sides[side] = Math.Max(sides[side], Math.Min(31, (int)Mathf.Round((side % 2 == 0 ? z : x) * 4)));
        }
        return sides[0] + 32 * (sides[1] + 32 * (sides[2] + 32 * sides[3]));
    }

    /// <summary>Every building drawn with all it can take (--upgrades all): for pictures and for timing, the game itself knows nothing of it.</summary>
    public static bool All;

    static List<string> Every(GameData data, string kind)
    {
        var on = new List<string>();
        foreach (var u in data.Upgrades.Values)
            if (!u.Global && Upgrading.Check(data, kind, on, Array.Empty<string>(), u) == FitWhy.Ok) on.Add(u.Id);
        return on;
    }

    bool? _cut;

    /// <summary>Once a frame, before the picture: what moves runs on (dt: view seconds, 0 on pause), and only what is in view is drawn.</summary>
    public void See(float dt, bool cutaway)
    {
        if (_cut != cutaway)
        {
            _cut = cutaway;
            BuildingLayer.CutBags(cutaway);
            foreach (var set in _sets.Values)
                foreach (var (_, node, part) in set.Parts)
                    node.Visible = Shows(part, cutaway && !set.Sealed);
        }
        foreach (var set in _sets.Values)
        {
            if (dt > 0 && set.PerS > 0 && !set.Site && set.Look.Moves.Count > 0)
            {
                bool wrote = false;
                for (int k = 0; k < set.At.Count; k++)
                {
                    float want = set.Runs[k] ? 1 : 0;
                    if (want == 0 && set.Speed[k] == 0) continue;
                    set.Speed[k] = Mathf.MoveToward(set.Speed[k], want, dt / WindUpS);
                    set.Turned[k] = (set.Turned[k] + dt * set.PerS * set.Speed[k]) % 1000;
                    _kept[set.Ids[k]] = (set.Speed[k], set.Turned[k]);
                    if (!SeenMesh.Sees(set.Worlds[k].Origin, set.Look.ReachM, SeenHighM)) continue;
                    Turn(set, k, k * 0.37f);
                    wrote = true;
                }
                if (wrote) for (int i = set.Look.Still.Parts.Count; i < set.Parts.Count; i++) set.Parts[i].Mesh.Changed();
            }
            foreach (var (mesh, node, _) in set.Parts) if (node.Visible) mesh.See();
        }
    }

    /// <summary>Is a part of a standing building drawn with its roof on, or (cut) off?</summary>
    internal static bool Shows(ModelPart part, bool cut) => !part.OpenSite && (part.Layer == PartLayer.Floor ? cut : !(cut && (part.InRoof || part.Layer is PartLayer.Roof or PartLayer.RoofTrim)));

    static void Turn(Fitted set, int k, float own)
    {
        int first = set.Look.Still.Parts.Count;
        set.Look.At(set.Turned[k] + own, set.Pose);
        for (int m = 0; m < set.Pose.Length; m++) PutAt(set.Parts[first + m].Mesh.All, k, set.Worlds[k] * set.Pose[m]);
    }

    static void PutAt(float[] buf, int k, Transform3D xf)
    {
        int o = k * 16;
        var b = xf.Basis;
        buf[o] = b.Column0.X; buf[o + 1] = b.Column1.X; buf[o + 2] = b.Column2.X; buf[o + 3] = xf.Origin.X;
        buf[o + 4] = b.Column0.Y; buf[o + 5] = b.Column1.Y; buf[o + 6] = b.Column2.Y; buf[o + 7] = xf.Origin.Y;
        buf[o + 8] = b.Column0.Z; buf[o + 9] = b.Column1.Z; buf[o + 10] = b.Column2.Z; buf[o + 11] = xf.Origin.Z;
    }

    /// <summary>One building's upgrades beside its lone model, for a picture (--thumb KIND[!]+UPGRADE+UPGRADE[@built percent]); cut: with its roof off.</summary>
    public static void Lone(Node3D root, string kind, IEnumerable<string> upgrades, GameData data, float built, bool cut)
    {
        BuildingLayer.CutBags(cut);
        foreach (var id in upgrades)
        {
            var look = LookOf(data.Upgrades[id], kind, data);
            var pose = new Transform3D[look.Moves.Count];
            look.At(0.1f, pose);
            int i = 0;
            foreach (var part in look.Still.Parts.Concat(look.Moves.Select(m => m.Part)))
            {
                int move = i++ - look.Still.Parts.Count;
                if (!Shows(part, cut)) continue;
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh, InstanceCount = 1 };
                mm.SetInstanceTransform(0, move < 0 ? part.At : pose[move]);
                mm.SetInstanceCustomData(0, new Color(part.Bags ? 0 : 1, 1, built < 1 ? built : 0, 0));
                root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = BuildingLayer.FitMaterial(part, look.Still, built < 1, false) });
            }
        }
    }
}
