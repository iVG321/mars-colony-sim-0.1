using System.IO;
using System.Text;
using System.Text.Json;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>One clip of data/motions.json, as it lies in the pose picture: its first row and how many it has.</summary>
public sealed class Clip
{
    public required string Name;
    public int Row, Frames;
    public float Rate = 1, LongS;
    /// <summary>How far the whole figure is turned about its own length (degrees): whoever lies on their side.</summary>
    public float Turn;
    /// <summary>A walk: how far a step carries the figure (suit first) if the foot on the ground is not to slide (m). --clips prints it, for step_m.</summary>
    public readonly float[] StepM = new float[2];
    /// <summary>A walk: the share of a step one foot is on the ground past the middle of it (suit first). Under a half they float between two steps.</summary>
    public readonly float[] Down = new float[2];
    public bool Walk, Once, Seat, Look, Sparks;
    public Tool Tool;
    /// <summary>Between the hands, per figure (suit first) and row: what they carry sits there, sparks fly there.</summary>
    public readonly Vector3[][] Grip = new Vector3[2][];
}

/// <summary>A way to get about, and one thing out of what they do where they are (data/motions.json).</summary>
public sealed record WalkStyle(bool? Outside, bool? Carrying, Clip Clip, double StepM, float RiseM)
{
    /// <summary>How they do it while the game runs fast.</summary>
    public WalkStyle? Fast { get; init; }

    /// <summary>A step u of the way over the ground (0 to 1, from the moment the legs pass to the next): how far the clip is through it, and how high
    /// they are (m). While a foot is down it goes back under them as fast as they go forward, whatever the length of the step; what is
    /// left over is the float between two steps, and only there do they rise.</summary>
    public (float Clip, float Rise) Step(float u, bool suit)
    {
        float down = Clip.Down[suit ? 0 : 1], own = Clip.StepM[suit ? 0 : 1];
        if (down is <= 0 or >= 0.46f || own <= 0) return (u, 4 * u * (1 - u) * RiseM);
        float over = Mathf.Clamp((float)StepM / own, 0.7f, 2.2f), off = Mathf.Min(down / over, 0.47f);
        if (u < off) return (u / off * down, 0);
        if (u > 1 - off) return (1 - (1 - u) / off * down, 0);
        float air = (u - off) / (1 - 2 * off);
        return (Mathf.Lerp(down, 1 - down, air), 4 * air * (1 - air) * RiseM);
    }
}
public readonly record struct Act(Clip Clip, float FromS, float ToS, float Weight, float FadeS);
public sealed record ActRule(HashSet<CrewDoing>? Doing, bool? Seated, IndoorSpot? Spot, bool? Outside, bool? Carrying, bool? Loading, HashSet<string>? At, Act[] Do);

/// <summary>
/// data/motions.json and the library's clips (game/art/crew/clips.bin, tools/motions/bake.py), laid on the game's own two figures. A clip is how far
/// each joint is turned from standing straight, so it fits any figure whose joints are known (Models.CrewJoints): the turns are the library's,
/// the lengths are ours. What comes out is one picture per figure: a row per frame, three pixels per joint, read by crew.gdshader, which hangs each
/// vertex on its joints. A thousand people moving cost the processor a few numbers each and the card one draw. View only.
/// </summary>
public sealed class Motions
{
    public static Motions Book { get; private set; } = null!;

    public readonly Dictionary<string, Clip> Clips = new(StringComparer.Ordinal);
    public readonly List<WalkStyle> Walks = new();
    public readonly List<ActRule> Acts = new();
    public WalkStyle Stroll = null!, Careful = null!;
    public float FadeS;
    /// <summary>How long (sim s) before they walk off with a load it is in their arms.</summary>
    public float LiftS;
    /// <summary>From how many times 1x the walks' fast half is used, how much one person's pace differs from the next one's, from how far built they finish a
    /// room from inside, and how far along it a builder goes to be in sight (m).</summary>
    public float FastFrom, PaceSpread, InsideFrom, InSightM, BehindM, LaneM, TogetherM;
    public Clip Hang = null!, Portrait = null!, Stand = null!, Drive = null!, Sit = null!;
    public readonly ImageTexture[] Poses = new ImageTexture[2];   // a suit, indoors

    /// <summary>Reads both once; every colony of this run uses the same.</summary>
    public static void Open(string dataDir) => Book ??= new Motions(Path.Combine(dataDir, "motions.json"), ProjectSettings.GlobalizePath("res://art/crew/clips.bin"));

    // ---- the library

    const int Hips = 0, Spine = 1, Chest = 2, Head = 3, ArmL = 4, ArmR = 7, ThighL = 10, ShinL = 11, FootL = 12, ThighR = 13, ShinR = 14, FootR = 15, FingerL = 16, FingerR = 17, Joints = 18;
    static readonly int[] Parent = { -1, Hips, Spine, Chest, Chest, 4, 5, Chest, 7, 8, Hips, 10, 11, Hips, 13, 14, 6, 9 };
    static readonly string[] Names = { "hips", "spine", "chest", "head", "arm_l", "fore_l", "hand_l", "arm_r", "fore_r", "hand_r", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r" };
    /// <summary>The joints the mesh hangs on, in the picture's order (Models.Bone).</summary>
    static readonly int[] Drawn = { Hips, Chest, Head, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };

    sealed class Take { public int Lib; public Vector3[] Hips = null!; public Quaternion[] Turn = null!; public int Frames => Hips.Length; }
    readonly Dictionary<string, Take> _takes = new(StringComparer.Ordinal);
    readonly List<Vector3[]> _libs = new();   // each library's joints, standing
    readonly float _fps, _closer;

    Motions(string json, string bin)
    {
        using (var r = new BinaryReader(File.OpenRead(bin)))
        {
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "MOT1" || r.ReadInt32() != Joints) throw new InvalidDataException("clips.bin is not what this version reads: run tools/motions/bake.py");
            _fps = r.ReadInt32();
            int libs = r.ReadInt32(), clips = r.ReadInt32();
            Vector3 V() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int k = 0; k < libs; k++) _libs.Add(Enumerable.Range(0, Joints).Select(_ => V()).ToArray());
            var order = new List<Take>();
            for (int k = 0; k < clips; k++)
            {
                string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                var take = new Take { Lib = r.ReadInt32() };
                int n = r.ReadInt32();
                take.Hips = new Vector3[n]; take.Turn = new Quaternion[n * Joints];
                order.Add(take); _takes[name] = take;
            }
            foreach (var t in order)
                for (int f = 0; f < t.Frames; f++)
                {
                    t.Hips[f] = V();
                    for (int j = 0; j < Joints; j++) t.Turn[f * Joints + j] = new Quaternion(r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f, r.ReadInt16() / 32767f).Normalized();
                }
        }
        _takes["stand"] = new Take { Lib = -1, Hips = new[] { _libs[0][Hips], _libs[0][Hips] }, Turn = Enumerable.Repeat(Quaternion.Identity, 2 * Joints).ToArray() };

        using var doc = JsonDocument.Parse(File.ReadAllText(json));
        var root = doc.RootElement;
        FadeS = root.GetProperty("fade_s").GetSingle(); LiftS = root.GetProperty("lift_s").GetSingle();
        _closer = root.GetProperty("closer_deg").GetSingle();
        var rows = new List<float>[] { new(), new() };
        foreach (var p in root.GetProperty("clips").EnumerateObject()) Clips[p.Name] = Lay(p.Name, p.Value, rows);
        for (int k = 0; k < 2; k++)
        {
            var bytes = new byte[rows[k].Count * 4];
            Buffer.BlockCopy(rows[k].ToArray(), 0, bytes, 0, bytes.Length);
            int wide = Drawn.Length * 3;
            Poses[k] = ImageTexture.CreateFromImage(Image.CreateFromData(wide, rows[k].Count / 4 / wide, false, Image.Format.Rgbaf, bytes));
        }
        Hang = ClipOf("hang"); Portrait = ClipOf("portrait"); Stand = ClipOf("stand"); Drive = ClipOf("drive"); Sit = ClipOf("sit");
        WalkStyle Walk(JsonElement e) => new(Is(e, "outside"), Is(e, "carrying"), ClipOf(e.GetProperty("clip").GetString()!), e.GetProperty("step_m").GetDouble(), Num(e, "rise_m", 0)) { Fast = e.TryGetProperty("fast", out var f) ? Walk(f) : null };
        foreach (var e in root.GetProperty("walks").EnumerateArray()) Walks.Add(Walk(e));
        Stroll = Walk(root.GetProperty("stroll")); Careful = Walk(root.GetProperty("careful"));
        FastFrom = root.GetProperty("fast_from").GetSingle(); PaceSpread = root.GetProperty("pace_spread").GetSingle();
        BehindM = root.GetProperty("behind_m").GetSingle(); LaneM = root.GetProperty("lane_m").GetSingle(); TogetherM = root.GetProperty("together_m").GetSingle();
        InsideFrom = root.GetProperty("inside_from").GetSingle(); InSightM = root.GetProperty("in_sight_m").GetSingle();
        foreach (var e in root.GetProperty("acts").EnumerateArray())
            Acts.Add(new ActRule(
                e.TryGetProperty("doing", out var d) ? d.EnumerateArray().Select(x => Enum.TryParse<CrewDoing>(x.GetString(), out var v) ? v : throw new InvalidDataException($"motions.json: nobody does '{x}'")).ToHashSet() : null,
                Is(e, "seated"), Word(e, "spot") is not { } sp ? null : Enum.TryParse<IndoorSpot>(sp, ignoreCase: true, out var spot) ? spot : throw new InvalidDataException($"motions.json: there is no spot '{sp}'"), Is(e, "outside"), Is(e, "carrying"), Is(e, "loading"),
                e.TryGetProperty("at", out var at) ? at.EnumerateArray().Select(x => x.GetString()!).ToHashSet(StringComparer.Ordinal) : null,
                e.GetProperty("do").EnumerateArray().Select(a => new Act(ClipOf(a.GetProperty("clip").GetString()!), a.TryGetProperty("s", out var s) ? s[0].GetSingle() : 0, a.TryGetProperty("s", out s) ? s[1].GetSingle() : 0, Num(a, "weight", 1), Num(a, "fade_s", FadeS))).ToArray()));
        if (Walks.Count == 0 || Walks[^1] is not { Outside: null, Carrying: null }) throw new InvalidDataException("motions.json: the last of the walks has to fit everybody");
        if (Acts.Count == 0 || Acts[^1] is not { Doing: null, Seated: null, Spot: null, Outside: null, Carrying: null, Loading: null, At: null }) throw new InvalidDataException("motions.json: the last of the acts has to fit everybody");
        _takes.Clear();
    }

    Clip ClipOf(string name) => Clips.TryGetValue(name, out var c) ? c : throw new InvalidDataException($"motions.json: there is no clip '{name}'");
    static bool? Is(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.GetBoolean() : null;
    static float Num(JsonElement e, string key, float or) => e.TryGetProperty(key, out var v) ? v.GetSingle() : or;
    static string? Word(JsonElement e, string key) => e.TryGetProperty(key, out var v) ? v.GetString() : null;
    static Vector3 Three(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

    // ---- laying a clip on the figures

    Take TakeOf(string clip, string name) => _takes.TryGetValue(name, out var t) ? t : throw new InvalidDataException($"motions.json: {clip} wants '{name}', which the library does not have");

    Clip Lay(string name, JsonElement e, List<float>[] rows)
    {
        var take = TakeOf(name, e.GetProperty("from").GetString()!);
        if (e.TryGetProperty("mix", out var mix)) take = Mixed(take, TakeOf(name, mix.GetProperty("with").GetString()!), mix.GetProperty("share").GetSingle(), Is(mix, "legs_only") == true);
        var legs = Word(e, "legs") is { } l ? TakeOf(name, l) : null;
        bool Flag(string key) => Is(e, key) == true;
        var clip = new Clip
        {
            Turn = Num(e, "turn", 0),
            Name = name, Rate = Num(e, "rate", 1), Walk = Flag("walk"), Once = Flag("once"), Seat = Flag("seat"), Look = Flag("look"), Sparks = Flag("sparks"),
            Tool = Word(e, "tool") is not { } w ? Tool.None : Enum.TryParse<Tool>(w, ignoreCase: true, out var tool) ? tool : throw new InvalidDataException($"motions.json: {name} holds a '{w}'"),
            Row = rows[0].Count / 4 / (Drawn.Length * 3),
        };
        // which of the library's frames, in which order
        int from = 0, to = take.Frames - 1;
        if (e.TryGetProperty("part", out var part)) (from, to) = (Mathf.Clamp((int)(part[0].GetSingle() * _fps), 0, to), Mathf.Clamp((int)(part[1].GetSingle() * _fps), 0, to));
        float shake = Num(e, "shake_m", 0);
        var frames = Enumerable.Range(from, to - from + 1).ToList();
        if (e.TryGetProperty("still", out var still))
        {
            int f = Mathf.Clamp((int)(still.GetSingle() * _fps), 0, to);
            frames = Enumerable.Repeat(f, legs?.Frames ?? (shake > 0 ? 13 : 2)).ToList();
        }
        // a walk starts where the legs pass and the left one is in the air: the view's steps begin and end there, on the right foot
        if (clip.Walk) { int start = Passing(take); int n = take.Frames - 1; frames = Enumerable.Range(0, n + 1).Select(k => (start + k) % n).ToList(); }
        // pedalling is not in the library: the feet go round on the pedals and the legs follow
        bool pedals = e.TryGetProperty("pedal", out var pd);
        if (pedals) frames = Enumerable.Repeat(0, (int)(_fps * pd.GetProperty("turn_s").GetSingle()) + 1).ToList();
        clip.Frames = frames.Count;
        clip.LongS = (frames.Count - 1) / _fps / clip.Rate;

        var bend = new Dictionary<int, Quaternion>();
        if (e.TryGetProperty("bend", out var b))
            foreach (var p in b.EnumerateObject())
            {
                int j = Array.IndexOf(Names, p.Name);
                if (j < 0) throw new InvalidDataException($"motions.json: {name} bends '{p.Name}'");
                bend[j] = Quaternion.FromEuler(Three(p.Value) * (Mathf.Pi / 180));
            }
        // the library stands with its legs apart, ready to fight; ours stand like people
        if (!clip.Walk && !clip.Seat && take.Lib >= 0 && name != "dead")
            foreach (var (thigh, foot, way) in new[] { (ThighL, FootL, -1), (ThighR, FootR, 1) })
            {
                var by = new Quaternion(Vector3.Back, way * Mathf.DegToRad(Num(e, "closer_deg", _closer)));
                bend[thigh] = by * bend.GetValueOrDefault(thigh, Quaternion.Identity); bend[foot] = by.Inverse() * bend.GetValueOrDefault(foot, Quaternion.Identity);
            }
        var turn = new Quaternion(Vector3.Up, Mathf.DegToRad(Num(e, "turn", 0)));
        var shift = e.TryGetProperty("shift", out var sh) ? Three(sh) : Vector3.Zero;

        for (int k = 0; k < 2; k++)
        {
            var own = Models.Models.CrewJoints(suit: k == 0);
            // how our figure's limbs hang against the library's outstretched ones
            var fit = new Quaternion[Joints];
            for (int j = 0; j < Joints; j++)
            {
                fit[j] = Quaternion.Identity;
                int tip = j switch { >= ArmL and < ThighL => j is 6 ? FingerL : j is 9 ? FingerR : j + 1, FingerL or FingerR => -1, _ => -1 };
                if (tip >= 0 && take.Lib >= 0) fit[j] = Between(own[tip] - own[j], _libs[take.Lib][tip] - _libs[take.Lib][j]);
            }
            clip.Grip[k] = new Vector3[frames.Count];
            var seat = clip.Seat ? (legs ?? take).Hips.Aggregate(Vector3.Zero, (a, h) => a + h) / (legs ?? take).Frames : Vector3.Zero;
            float behind = 0; int planted = 0; var toes = new Vector3[2];
            var g = new Quaternion[Joints]; var at = new Vector3[Joints]; var src = new Vector3[Joints];
            for (int f = 0; f < frames.Count; f++)
            {
                int uf = frames[f], lf = legs == null ? uf : f % (legs.Frames - 1);
                var low = legs ?? take;
                for (int j = 0; j < Joints; j++) g[j] = ((j is Hips or >= ThighL and <= FootR ? low.Turn[lf * Joints + j] : take.Turn[uf * Joints + j]) * fit[j]).Normalized();
                for (int j = 0; j < Joints; j++)
                    if (bend.TryGetValue(j, out var more))
                    {
                        var trunk = g[j is >= ThighL and <= FootR ? Hips : j == Head ? Head : Chest];
                        var by = (trunk * more * trunk.Inverse()).Normalized();
                        for (int i = j; i < Joints; i++) if (Under(i, j)) g[i] = (by * g[i]).Normalized();
                    }
                // the hips move as far as the library's do, by the length of the legs
                var lib = _libs[Math.Max(0, low.Lib)];
                float size = own[ThighL].Y / lib[ThighL].Y;
                at[Hips] = own[Hips] + (low.Hips[lf] - lib[Hips]) * size;
                Place(at, g, own);
                if (clip.Seat) { var middle = (at[ThighL] + at[ThighR]) / 2; at[Hips] += new Vector3(0, Models.Models.SeatHipM, 0) - middle + (low.Hips[lf] - seat) * size; Place(at, g, own); }
                else
                {
                    // the lowest of the feet (or a knee) is as far off the ground as the library's
                    src[Hips] = low.Hips[lf];
                    for (int j = 1; j < Joints; j++) src[j] = src[Parent[j]] + low.Turn[lf * Joints + Parent[j]] * (lib[j] - lib[Parent[j]]);
                    float Low(Vector3[] p, Func<int, Quaternion> q, float ankle, float knee) => Math.Min(
                        Math.Min(Sole(p[FootL], q(FootL), ankle), Sole(p[FootR], q(FootR), ankle)), Math.Min(p[ShinL].Y, p[ShinR].Y) - knee);
                    if (low.Lib >= 0) { at[Hips] += new Vector3(0, Low(src, j => low.Turn[lf * Joints + j], lib[FootL].Y, 0.06f) * size - Low(at, j => g[j], own[FootL].Y, 0.08f), 0); Place(at, g, own); }
                }
                if (pedals)
                    foreach (int thigh in new[] { ThighL, ThighR })
                    {
                        float a = Mathf.Tau * f / (frames.Count - 1) + (thigh == ThighL ? 0 : Mathf.Pi), r = pd.GetProperty("crank_m").GetSingle();
                        var hip = at[thigh];
                        var foot = new Vector2(pd.GetProperty("z").GetSingle() + r * Mathf.Sin(a) - hip.Z, pd.GetProperty("y").GetSingle() + r * Mathf.Cos(a) + own[FootL].Y - hip.Y);
                        float upper = own[thigh].Y - own[thigh + 1].Y, lower = own[thigh + 1].Y - own[thigh + 2].Y, far = Mathf.Clamp(foot.Length(), 0.1f, upper + lower - 0.005f);
                        float down = Mathf.Atan2(foot.X, -foot.Y);   // forward from straight down
                        float open = Mathf.Acos(Mathf.Clamp((upper * upper + far * far - lower * lower) / (2 * upper * far), -1, 1)), knee = Mathf.Pi - Mathf.Acos(Mathf.Clamp((upper * upper + lower * lower - far * far) / (2 * upper * lower), -1, 1));
                        g[thigh] = new Quaternion(Vector3.Right, -(down + open)); g[thigh + 1] = new Quaternion(Vector3.Right, -(down + open) + knee); g[thigh + 2] = new Quaternion(Vector3.Right, 0.15f * Mathf.Sin(a));
                        at[thigh + 1] = hip + g[thigh] * (own[thigh + 1] - own[thigh]); at[thigh + 2] = at[thigh + 1] + g[thigh + 1] * (own[thigh + 2] - own[thigh + 1]);
                    }
                // whoever falls in a suit comes to lie on its pack
                if (k == 0 && take.Lib >= 0)
                {
                    float under = float.MaxValue;
                    foreach (float x in new[] { -0.2f, 0.2f }) foreach (float y in new[] { 0.93f, 1.5f }) under = Math.Min(under, (at[Chest] + g[Chest] * (new Vector3(x, y, -0.38f) - own[Chest])).Y);
                    if (under < 0) { at[Hips] -= new Vector3(0, under, 0); Place(at, g, own); }
                }
                if (clip.Walk)   // how fast the foot on the ground goes back under them
                    for (int s = 0; s < 2; s++)
                    {
                        int foot = s == 0 ? FootL : FootR;
                        var toe = at[foot] + g[foot] * new Vector3(0, -own[foot].Y, 0.08f);
                        if (f > 0 && toe.Y < 0.04f && toes[s].Y < 0.04f) { behind += toes[s].Z - toe.Z; planted++; }
                        toes[s] = toe;
                    }
                float rattle = shake > 0 && f < frames.Count - 1 ? shake * ((f & 1) == 0 ? 1 : -1) : 0;
                foreach (int j in Drawn)
                {
                    var m = new Basis(turn * g[j]);
                    var o = turn * at[j] + shift - m * own[j];
                    if (rattle != 0 && j is >= ArmL and < ThighL) o += new Vector3(rattle * 0.6f, rattle, 0);
                    rows[k].Add(m.Column0.X); rows[k].Add(m.Column1.X); rows[k].Add(m.Column2.X); rows[k].Add(o.X);
                    rows[k].Add(m.Column0.Y); rows[k].Add(m.Column1.Y); rows[k].Add(m.Column2.Y); rows[k].Add(o.Y);
                    rows[k].Add(m.Column0.Z); rows[k].Add(m.Column1.Z); rows[k].Add(m.Column2.Z); rows[k].Add(o.Z);
                }
                Vector3 left = at[FingerL].Lerp(at[6], 0.4f), right = at[FingerR].Lerp(at[9], 0.4f);
                if (planted > 0) { clip.StepM[k] = behind / planted * (frames.Count - 1) / 2; clip.Down[k] = (float)planted / (2 * (frames.Count - 1)); }
                clip.Grip[k][f] = turn * (clip.Tool is Tool.None ? (left + right) / 2 : right) + shift;
            }
        }
        return clip;
    }

    static float Sole(Vector3 ankle, Quaternion q, float high) => Math.Min((ankle + q * new Vector3(0, -high, -0.05f)).Y, (ankle + q * new Vector3(0, -high, 0.15f)).Y);
    static void Place(Vector3[] at, Quaternion[] g, Vector3[] own) { for (int j = 1; j < Joints; j++) at[j] = at[Parent[j]] + g[Parent[j]] * (own[j] - own[Parent[j]]); }
    static bool Under(int i, int j) { while (i >= 0) { if (i == j) return true; i = Parent[i]; } return false; }
    static Quaternion Between(Vector3 a, Vector3 b) => new(a.Normalized(), b.Normalized());

    /// <summary>A walk between two: both from the moment the legs pass, share of the second in it. legsOnly: the arms and the trunk stay the first's.</summary>
    static Take Mixed(Take a, Take b, float share, bool legsOnly)
    {
        int n = a.Frames - 1, m = b.Frames - 1, fromA = Passing(a), fromB = Passing(b);
        var t = new Take { Lib = a.Lib, Hips = new Vector3[n + 1], Turn = new Quaternion[(n + 1) * Joints] };
        for (int f = 0; f <= n; f++)
        {
            int fa = (fromA + f) % n;
            float at = fromB + (float)f / n * m; int f0 = (int)at % m, f1 = (f0 + 1) % m; at -= (int)at;
            t.Hips[f] = a.Hips[fa].Lerp(b.Hips[f0].Lerp(b.Hips[f1], at), share);
            for (int j = 0; j < Joints; j++)
            {
                var own = a.Turn[fa * Joints + j];
                t.Turn[f * Joints + j] = legsOnly && j is not (Hips or >= ThighL and <= FootR) ? own : own.Slerp(b.Turn[f0 * Joints + j].Slerp(b.Turn[f1 * Joints + j], at), share).Normalized();
            }
        }
        return t;
    }

    static int Passing(Take t)
    {
        int best = 0; float least = float.MaxValue;
        for (int f = 0; f < t.Frames - 1; f++)
        {
            Vector3 Down(int j) => t.Turn[f * Joints + j] * Vector3.Down;
            if (Down(ShinL).Z > Down(ShinR).Z) continue;   // the shin that trails belongs to the leg in the air
            float apart = Mathf.Abs(Down(ThighL).Z - Down(ThighR).Z);
            if (apart < least) { least = apart; best = f; }
        }
        return best;
    }
}
