using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What the lab has found out, on HALE-9's one card. A test that can turn out badly or well (Deck.ResultNow) stays there until the player presses something: it waits in the
/// save, behind real trouble and behind the tech map. Everything else the lab finds out is told once, with a button to the tech map, and stands until it is read or a minute
/// has gone by; what a loaded game knew before is not news then.
/// </summary>
public sealed class FoundCard
{
    const string Id = "found:";
    const double LongestS = 60;
    HashSet<string>? _known;
    readonly HashSet<string> _read = new(StringComparer.Ordinal);     // pressed, and the colony has not heard of it yet
    readonly Queue<string> _news = new();
    string? _result;
    double _shownS, _seenAt = -1;

    /// <summary>A result was read: its key (HeardOrder).</summary>
    public event Action<string>? Heard;

    /// <summary>The news for the card, or null.</summary>
    public HaleTalk? Now { get; private set; }

    public static bool Is(HaleTalk? t) => t?.Id.StartsWith(Id, StringComparison.Ordinal) == true;

    /// <summary>Read, or its button pressed.</summary>
    public void Done()
    {
        if (_result is { } key) { _read.Add(key); _result = null; Now = null; Heard?.Invoke(key); return; }
        _news.TryDequeue(out _); Now = null; _shownS = 0;
    }

    /// <summary>A few times a second. onCard: it was on the card since the last time. onPage: the tech map is open, so the page itself shows what is only told once.</summary>
    public void Refresh(ColonySnapshot s, GameData data, bool onCard, bool onPage)
    {
        if (s.Tech is not { AllOpen: false } t) return;
        double wall = Time.GetTicksMsec() / 1000.0;
        if (onCard && _seenAt >= 0 && _result == null) _shownS += wall - _seenAt;
        _seenAt = wall;
        var tree = Deck.Tree(t, data);
        if (_known != null)
            foreach (var b in Deck.NewlyKnown(tree, _known)) if (!data.Tech.Luck.ContainsKey(b.Job) && Deck.FoundWords(b).Length > 0) _news.Enqueue(b.Job);
        _known ??= new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in tree) if (b.Look == TreeLook.Done) _known.Add(b.Job);
        if (Deck.ResultNow(s, data, _read) is { } r)
        {
            _result = r.Key;
            var lines = new[] { r.Found, r.Cost, r.Way }.Where(x => x.Length > 0).ToList();
            Now = new HaleTalk(Id + r.Key, "from the lab", r.Title, "", r.Verb, r.Press, "Good", null)
            {
                Lines = lines, Worry = r.Bad && r.Cost.Length > 0 ? 1 : -1, WorryInk = MetalPaint.Amber,
            };
            return;
        }
        _result = null;
        if (onPage) { _news.Clear(); Now = null; return; }
        if (_shownS > LongestS) Done();
        if (!_news.TryPeek(out var job) || tree.FirstOrDefault(b => b.Job == job) is not { } box) { Now = null; return; }
        Now = new HaleTalk(Id + job, "from the lab", box.Def.Label, Deck.FoundWords(box), "Open the tech map", "tech:" + job, "Good", null);
    }
}
