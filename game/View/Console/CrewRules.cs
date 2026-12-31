using System.Text.Json;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>Who stands where on the Crew tab, from data/console.json "crew": the drawers, their rows, what puts somebody in one, and the page's own numbers.</summary>
public static class CrewRules
{
    /// <summary>One drawer. Rows is empty for a crowd without rows. Trouble: it holds those with something wrong, red the ones who need help now.</summary>
    public sealed record Drawer(string Id, string Name, bool Trouble, bool Red, Color Ink, Color? Light, Color Dim, float Weight, IReadOnlyList<string> Rows)
    {
        public bool Crowd => Rows.Count == 0;
    }

    static readonly JsonElement C = ConsoleLook.Crew;
    static JsonElement At(string part, string key) => C.GetProperty(part).GetProperty(key);
    static float N(string part, string key) => At(part, key).GetSingle();
    static string[] Words(JsonElement e) => e.EnumerateArray().Select(x => x.GetString()!).ToArray();

    static readonly List<string> TroubleRows = C.GetProperty("troubles").EnumerateArray().Select(t => t.GetProperty("name").GetString()!).ToList();
    public static readonly IReadOnlyList<Drawer> Drawers = C.GetProperty("drawers").EnumerateArray().Select(d =>
    {
        string? trouble = d.TryGetProperty("trouble", out var t) ? t.GetString() : null;
        Color Ink(string key, Color or) => d.TryGetProperty(key, out var v) ? new Color(v.GetString()!) : or;
        return new Drawer(d.GetProperty("id").GetString()!, d.GetProperty("name").GetString()!, trouble != null, trouble == "red", Ink("ink", MetalPaint.Ink),
            trouble != null ? Ink("ink", MetalPaint.Red) : d.TryGetProperty("light", out var l) ? new Color(l.GetString()!) : null, Ink("dim", Colors.White), d.GetProperty("weight").GetSingle(),
            trouble != null ? TroubleRows : d.TryGetProperty("rows", out var rows) ? rows.EnumerateArray().Select(r => r.GetProperty("name").GetString()!).ToList() : new List<string>());
    }).ToList();

    /// <summary>The most rows any drawer has: what the height is shared by.</summary>
    public static readonly int Rows = Math.Max(1, Drawers.Max(d => d.Rows.Count));

    public static readonly TroubleLines Lines = new(At("lines", "air_low").GetDouble(), At("lines", "air_red").GetDouble(), At("lines", "need_low").GetDouble(), At("lines", "need_red").GetDouble(), At("lines", "rest").GetDouble());

    /// <summary>Where the word about their rest turns: the lines of the meter on their card.</summary>
    public static readonly float RestAmber = (float)ConsoleLook.LedNeeds["rest"].Low, RestRed = (float)ConsoleLook.LedNeeds["rest"].Bad;

    public static readonly float RowLeast = N("row", "least"), RowMost = N("row", "most"), Header = N("row", "header"), Rail = N("row", "rail"), Gap = N("row", "gap");
    public static readonly float NameWide = N("tiles", "name_wide"), DoingWide = N("tiles", "doing_wide"), DoingLeast = N("tiles", "doing_least"), Spread = N("tiles", "spread"), HelpMost = N("tiles", "help_most");
    public static readonly float Fuller = N("order", "fuller"), And = N("order", "and"), AfterH = N("order", "after_h"), CloseH = N("order", "close_h"), CloseRedH = N("order", "close_red_h"),
        CloseS = N("order", "close_least_s"), CloseRedS = N("order", "close_red_least_s");
    public static readonly float Slide = N("motion", "slide"), Width = N("motion", "width"), Drag = N("motion", "drag"), Bolt = N("motion", "bolt"), LiftS = N("motion", "lift_s"), Glide = N("motion", "glide"),
        Wave = N("motion", "wave"), WaveS = N("motion", "wave_s");
    static readonly Vector2[] _pace = At("motion", "pace").EnumerateArray().Select(x => new Vector2(x[0].GetSingle(), x[1].GetSingle())).ToArray();
    /// <summary>How much quicker everything goes while the game runs at so many times its own speed (paused: as the slowest).</summary>
    public static float Pace(double times)
    {
        for (int i = 1; i < _pace.Length; i++)
            if (times <= _pace[i].X) return Mathf.Lerp(_pace[i - 1].Y, _pace[i].Y, Mathf.Clamp(Mathf.InverseLerp(_pace[i - 1].X, _pace[i].X, (float)times), 0, 1));
        return _pace[^1].Y;
    }

    static readonly int Doings = Enum.GetValues<CrewDoing>().Length, JobsN = Enum.GetValues<CrewJob>().Max(j => (int)j) + 1;
    static readonly (int, int)[] _place = Places();
    static readonly (int, int)[] _ill = Troubled(false), _red = Troubled(true);

    /// <summary>The one drawer and row somebody stands in: their trouble first, then what they do.</summary>
    public static (int Drawer, int Row) Of(in Soul p)
    {
        if (p.Worst.What != Ailment.None && (p.Worst.Red ? _red : _ill)[(int)p.Worst.What] is var at && at.Item1 >= 0) return at;
        return _place[((int)p.Doing * JobsN + (int)p.Job) * 2 + (p.Digs ? 1 : 0)];
    }

    static (int, int)[] Troubled(bool red)
    {
        var to = new (int, int)[Enum.GetValues<Ailment>().Length];
        Array.Fill(to, (-1, 0));
        int d = Drawers.ToList().FindIndex(x => x.Trouble && x.Red == red), r = 0;
        foreach (var t in C.GetProperty("troubles").EnumerateArray()) { foreach (var of in Words(t.GetProperty("of"))) to[(int)Enum.Parse<Ailment>(of)] = (d, r); r++; }
        return to;
    }

    static (int, int)[] Places()
    {
        // every rule with its strength: a crowd's (asleep) before all, then digging, then the rows from the top
        var rules = new List<(string Who, int D, int R)>();
        int d = 0;
        foreach (var e in C.GetProperty("drawers").EnumerateArray())
        {
            if (e.TryGetProperty("who", out var who)) foreach (var w in Words(who)) rules.Insert(0, (w, d, 0));
            int r = 0;
            if (e.TryGetProperty("rows", out var rows)) foreach (var row in rows.EnumerateArray()) { foreach (var w in Words(row.GetProperty("who"))) if (w == "dig") rules.Insert(rules.Count(x => Drawers[x.D].Crowd), (w, d, r)); else rules.Add((w, d, r)); r++; }
            d++;
        }
        foreach (var (w, _, _) in rules)
            if (w is not ("dig" or "*") && (w[0] == '/' ? !Enum.TryParse<CrewJob>(w[1..], out _) : !Enum.TryParse<CrewDoing>(w, out _))) throw new InvalidOperationException($"console.json crew: nobody can be '{w}'");
        var rest = rules.FirstOrDefault(x => x.Who == "*", (Who: "*", D: Drawers.Count - 1, R: 0));
        var to = new (int, int)[Doings * JobsN * 2];
        for (int i = 0; i < to.Length; i++)
        {
            string doing = ((CrewDoing)(i / 2 / JobsN)).ToString(), job = "/" + (CrewJob)(i / 2 % JobsN);
            var hit = rules.FirstOrDefault(x => x.Who == "dig" ? i % 2 == 1 : x.Who == doing || x.Who == job, rest);
            to[i] = (hit.D, hit.R);
        }
        return to;
    }
}
