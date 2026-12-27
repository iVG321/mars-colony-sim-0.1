using System.Globalization;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What the camera knows about a picture it has taken: who is in it, the building it is of, who died, how far out.</summary>
public sealed record PhotoFacts(IReadOnlyList<string> People, string Building, string Child, string Gone, int Count, double Km);

/// <summary>The album's words (data/album.json), filled in. Which picture is taken is the view's to decide; nothing here touches the run.</summary>
public static partial class Deck
{
    static readonly string[] CountWords = ["No", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve"];

    /// <summary>A number of the colony's own for a moment, always the same one: which of the good angles and which line it gets.</summary>
    public static int PhotoPick(ulong seed, string moment, int of)
    {
        ulong h = 14695981039346656037 ^ seed;
        foreach (char c in moment) h = (h ^ c) * 1099511628211;
        h ^= h >> 32;
        return of <= 1 ? 0 : (int)(h % (ulong)of);
    }

    /// <summary>The title and HALE-9's line under a print. nth: how many of the same moment came before it (a later one gets the next line); a colony starts at a line of its own, but a series keeps its order.</summary>
    public static (string Title, string Line) PhotoWords(ColonySnapshot s, MomentDef m, PhotoFacts f, int nth, ulong seed)
    {
        string line = m.Lines.Count == 0 ? "" : m.Lines[m.Series ? Math.Min(nth, m.Lines.Count - 1) : (nth + PhotoPick(seed, m.Id, m.Lines.Count)) % m.Lines.Count];
        return (Fill(m.Title), Fill(line));

        string Fill(string t) => t.Replace("{Count}", f.Count >= 0 && f.Count < CountWords.Length ? CountWords[f.Count] : f.Count.ToString(EndInv), StringComparison.Ordinal)
            .Replace("{Who}", f.People.Count > 0 ? f.People[0] : "Somebody", StringComparison.Ordinal)
            .Replace("{Building}", f.Building, StringComparison.Ordinal)
            .Replace("{building}", f.Building.Length > 0 ? "the " + Low(f.Building) : "the wall", StringComparison.Ordinal)
            .Replace("{Child}", f.Child, StringComparison.Ordinal)
            .Replace("{gone}", f.Gone, StringComparison.Ordinal)
            .Replace("{km}", f.Km.ToString("0.#", EndInv), StringComparison.Ordinal)
            .Replace("{sol}", SolDay(s, s.Sol).ToString(EndInv), StringComparison.Ordinal);
    }

    /// <summary>"sol 12 · 17:40", for a print taken now.</summary>
    public static string PhotoWhen(ColonySnapshot s) => When(s, s.Sol);

    /// <summary>Who is in a print, in a line: all of them up to six, else the first few and how many more.</summary>
    public static string PhotoPeople(IReadOnlyList<string> people) => people.Count switch
    {
        0 => "Nobody in it",
        <= 6 => string.Join(", ", people),
        _ => string.Create(CultureInfo.InvariantCulture, $"{string.Join(", ", people.Take(5))} and {people.Count - 5} more"),
    };
}
