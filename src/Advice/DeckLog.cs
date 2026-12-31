using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The Log tab: what happened to this colony, newest first, in three columns: its people, what it built and learned, its trouble.
/// photo: the album's print of a line, or null; such a line opens it. prints: how many the album holds (-1: no album).</summary>
public static partial class Deck
{
    const int LogRows = 14;   // a column's lines: what the tallest console shows

    public static IReadOnlyList<DeckColumn> Log(ColonySnapshot s, Func<LogSnap, string?>? photo = null, int prints = -1) => new[]
    {
        WithAlbum(prints, LogColumn(s, photo, "PEOPLE AND SHIPS", "Nobody has come or gone yet", LogKind.Founded, LogKind.Landed, LogKind.Cargo, LogKind.SiteHome, LogKind.Birth, LogKind.Death)),
        LogColumn(s, photo, "BUILT AND LEARNED", "Nothing built yet", LogKind.Built, LogKind.RoomOpen, LogKind.Goal, LogKind.Researched, LogKind.Found, LogKind.Experiment, LogKind.ResultSent),
        LogColumn(s, photo, "TROUBLE", "None so far", LogKind.StormOn, LogKind.StormOver, LogKind.FlareWarned, LogKind.FlareOver, LogKind.Hole, LogKind.Patched, LogKind.Mended, LogKind.Broke, LogKind.Repaired),
    }.Concat(s.LastStorm is { } storm ? new[] { StormReport(storm) } : Array.Empty<DeckColumn>()).ToList();

    static DeckColumn WithAlbum(int prints, DeckColumn c) => prints < 0 ? c : c with
    {
        Rows = c.Rows.Take(LogRows - 1).Prepend(new DeckRow("HALE-9's photo album", prints == 0 ? "empty yet" : prints == 1 ? "1 picture" : $"{prints} pictures", Tone.Notice, "The pictures HALE-9 has kept. Click, or F2", "press:album")).ToList(),
    };

    static DeckColumn LogColumn(ColonySnapshot s, Func<LogSnap, string?>? photo, string head, string none, params LogKind[] kinds)
    {
        var rows = new List<DeckRow>();
        for (int k = s.Log.Count - 1; k >= 0 && rows.Count < LogRows; k--)
        {
            var e = s.Log[k];
            if (Array.IndexOf(kinds, e.Kind) < 0) continue;
            int day = SolDay(s, e.Sol), same = 1;
            string? print = photo?.Invoke(e);
            // the same thing again on the same sol: one line with a count
            if (e.Kind is LogKind.Built or LogKind.Broke)
                while (k > 0 && s.Log[k - 1] is var p && p.Kind == e.Kind && p.What == e.What && SolDay(s, p.Sol) == day) { same++; k--; print ??= photo?.Invoke(p); }
            var (words, tone) = LogWords(e);
            rows.Add(new DeckRow(same > 1 ? $"{words} ×{same}" : words, print != null ? $"photo · sol {day}" : $"sol {day}", tone, print != null ? "HALE-9 took a picture. Click to open the album there" : "", print));
        }
        if (rows.Count == 0) rows.Add(new DeckRow(none, ""));
        return new DeckColumn(head, rows);
    }

    static (string Words, Tone Tone) LogWords(LogSnap e) => e.Kind switch
    {
        LogKind.Founded => ($"The first {e.N} landed", Tone.Good),
        LogKind.Landed => (e.N == 1 ? "One colonist landed" : $"{e.N} colonists landed", Tone.Good),
        LogKind.Cargo => ("A cargo ship landed", Tone.Calm),
        LogKind.Birth => ($"{e.What} was born", Tone.Good),
        LogKind.Death => ($"{e.What} died: {CauseShort((DeathCause)e.N)}", Tone.Critical),
        LogKind.Collapsed => ($"{e.What} collapsed, worn out", Tone.Critical),
        LogKind.Built => ($"{e.What} built", Tone.Calm),
        LogKind.Goal => ($"Goal met: {e.What}", Tone.Good),
        LogKind.Researched => ($"Researched: {e.What}", Tone.Notice),
        LogKind.Experiment => ($"Experiment done: {e.What}", Tone.Notice),
        LogKind.ResultSent => ($"Result home: {e.What}", Tone.Good),
        LogKind.StormOn => ("Dust storm began", Tone.Warning),
        LogKind.StormOver => ("The sky cleared", Tone.Calm),
        LogKind.FlareWarned => ("Solar flare warning", Tone.Warning),
        LogKind.FlareOver => ("Solar flare over", Tone.Calm),
        LogKind.Hole => ($"{e.What} holed by a meteoroid", Tone.Critical),
        LogKind.Mended => ($"{e.What} mended", Tone.Calm),
        LogKind.RoomOpen => ($"{e.What} open", Tone.Calm),
        LogKind.Patched => ($"Hole in {e.What} patched", Tone.Good),
        LogKind.Repaired => ($"{e.What} repaired", Tone.Good),
        LogKind.Found => ($"Found: {Low(e.What)}", Tone.Good),
        LogKind.SiteHome => ($"Brought home: {e.What}", Tone.Good),
        LogKind.Broke => ($"{e.What} broke down", Tone.Warning),
        _ => ("", Tone.Calm),
    };
}
