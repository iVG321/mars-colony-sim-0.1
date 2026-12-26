using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What the lab has found out, on HALE-9's one card: told once, when the result is in, with a button to the tech map where the dust has just moved. It stands until
/// the player has read it (or a minute has gone by), and real trouble takes the card and gives it back. What a loaded game knew before is not news.
/// </summary>
public sealed class FoundCard
{
    const string Id = "found:";
    const double LongestS = 60;
    HashSet<string>? _known;
    readonly Queue<string> _news = new();
    double _shownS, _seenAt = -1;

    /// <summary>The news for the card, or null.</summary>
    public HaleTalk? Now { get; private set; }

    public static bool Is(HaleTalk? t) => t?.Id.StartsWith(Id, StringComparison.Ordinal) == true;

    /// <summary>Read, or its button pressed.</summary>
    public void Done() { _news.TryDequeue(out _); Now = null; _shownS = 0; }

    /// <summary>A few times a second. onCard: it was on the card since the last time. onPage: the tech map is open, so the page itself shows it.</summary>
    public void Refresh(ColonySnapshot s, GameData data, bool onCard, bool onPage)
    {
        if (s.Tech is not { AllOpen: false } t) return;
        double wall = Time.GetTicksMsec() / 1000.0;
        if (onCard && _seenAt >= 0) _shownS += wall - _seenAt;
        _seenAt = wall;
        var tree = Deck.Tree(t, data);
        if (_known != null)
            foreach (var b in Deck.NewlyKnown(tree, _known)) if (Deck.FoundWords(b).Length > 0) _news.Enqueue(b.Job);
        _known ??= new HashSet<string>(StringComparer.Ordinal);
        foreach (var b in tree) if (b.Look == TreeLook.Done) _known.Add(b.Job);
        if (onPage) { _news.Clear(); Now = null; return; }
        if (_shownS > LongestS) Done();
        if (!_news.TryPeek(out var job) || tree.FirstOrDefault(b => b.Job == job) is not { } box) { Now = null; return; }
        Now = new HaleTalk(Id + job, "from the lab", box.Def.Label, Deck.FoundWords(box), "Open the tech map", "tech:" + job, "Good", null);
    }
}
