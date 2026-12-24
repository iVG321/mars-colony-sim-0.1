using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// HALE-9's evening report on his one card: made once at 22:00 (Deck.Evening), it stands until the player says good night, presses its button, or the
/// morning comes. It never stops the clock. Real trouble takes the card and gives it back (HaleCard.Show); a lesson waits behind it.
/// </summary>
public sealed class EveningCard
{
    const string Id = "evening:";
    EveningReport? _report;
    EveningMarks? _marks;      // the stores and the mood last evening, or as this game was opened
    int _told = int.MinValue;  // the last sol reported
    double _shownS, _seenAt = -1;

    /// <summary>The report for the card, or null: it is not evening, or it has been read.</summary>
    public HaleTalk? Now { get; private set; }

    public static bool Is(HaleTalk? t) => t?.Id.StartsWith(Id, StringComparison.Ordinal) == true;

    /// <summary>Read, or its button pressed.</summary>
    public void Done() { _report = null; Now = null; }

    /// <summary>A few times a second. onCard: it was on the card since the last time. forecastIn: the forecast has arrived
    /// (just after a load it has not, and a report made then misses the worry and is then pushed off the card by it).</summary>
    public void Refresh(ColonySnapshot s, GameData data, Voice voice, bool onCard, bool forecastIn)
    {
        var e = data.Evening;
        if (!e.On || s.Crew.Alive == 0) { Done(); return; }
        double wall = Time.GetTicksMsec() / 1000.0;
        if (onCard && _seenAt >= 0) _shownS += wall - _seenAt;
        _seenAt = wall;
        _marks ??= Deck.EveningNow(s, data);
        bool evening = Deck.IsEvening(s, data);
        if (evening && forecastIn && Deck.EveningDay(s, data) is var day && day != _told && !Deck.Urgent(voice))
        {
            _report = Deck.Evening(s, data, voice, _marks);
            _marks = Deck.EveningNow(s, data);
            (_told, _shownS) = (day, 0);
        }
        if (_report is not { } r) return;
        if (!evening && (_shownS >= e.LeastShowS || Deck.EveningOver(s, data))) { Done(); return; }
        // the worry's button for as long as the row is there; what it does is the row's own word now
        var row = r.Row == null ? null : Deck.Flat(voice.Needs).FirstOrDefault(n => Deck.SameRow(n, r.Row));
        string? look = row == null || row.Press != null ? null : row.Who.Count > 0 ? "who:" + string.Join(",", row.Who.Select(w => w[5..])) : row.BuildingId;
        Now = new HaleTalk(Id + r.Day, r.Note, r.Title, "", row?.Press != null ? row.Verb : look != null ? e.Words["show"] : null, row?.Press, e.Words["next"], null)
        {
            Lines = r.Lines, Worry = r.Worry, WorryInk = MetalPaint.ToneInk(r.Row?.Tone ?? Tone.Calm, MetalPaint.Green), Look = look, HasTheTrouble = Deck.EveningFits(r, voice),
        };
    }
}
