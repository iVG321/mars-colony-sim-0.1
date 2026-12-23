using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Food and soil (12-23): a greenhouse's soil on its card, and how long the colony would last if Earth went quiet.</summary>
public static partial class Deck
{
    /// <summary>From this share of its harvest on a bed reads as black soil.</summary>
    public const double BlackSoil = 0.95;

    /// <summary>What the player calls soil this good.</summary>
    public static string SoilWord(double share) => share < 0.3 ? "dirt" : share < 0.5 ? "poor" : share < 0.75 ? "fair" : share < BlackSoil ? "good" : "black";

    static List<DeckRow> SoilRows(ColonySnapshot s, SoilSnap soil)
    {
        var heap = s.Stores.FirstOrDefault(x => x.Resource == "compost");
        double lacks = Math.Max(0, soil.FullKg - soil.Kg);
        var rows = new List<DeckRow>
        {
            new("Harvest", string.Format(Inv, "{0:0}%", soil.Share * 100), soil.Share >= BlackSoil ? Tone.Good : soil.Share < 0.3 ? Tone.Notice : Tone.Calm,
                "What the crop gives against black soil on Earth. Compost raises it, the first kilos the most") { Bar = soil.Share },
            new("Soil", SoilWord(soil.Share)),
            new("Compost", string.Format(Inv, "{0:0} kg", soil.Kg), Tone.Calm, string.Format(Inv, "In the beds now. Black soil here takes {0:0} kg; past that more does nothing for the harvest. Take the greenhouse down and what is in its beds goes back on the heap, for the next one", soil.FullKg)),
        };
        if (lacks > 0) rows.Add(new("A sol", string.Format(Inv, "+{0:0.0} kg", soil.GainKgSol), soil.GainKgSol > 0.01 ? Tone.Good : Tone.Notice,
            soil.GainKgSol > 0.01 ? string.Format(Inv, "What went in last sol, the crop's own roots and leaves too. {0:0} kg to go: about {1:0} sols at this pace", lacks, lacks / soil.GainKgSol) : "Nothing went in last sol. The composter makes it from the crew's waste"));
        rows.Add(new("Heap", heap == null ? "none" : string.Format(Inv, "{0:0} kg", heap.Level), heap == null && lacks > 0 ? Tone.Notice : Tone.Calm, heap == null ? "No composter stands: raise one" : "Compost that waits to be dug in"));
        return rows;
    }

    /// <summary>If no ship ever came again: the sols the food and water would last.</summary>
    static StripCell? QuietCell(ColonySnapshot s)
    {
        if (s.Earth is not { } e || s.Crew.Alive == 0) return null;
        bool ever = double.IsInfinity(e.QuietSols);
        string first = e.QuietFirst is { } id && s.Labels.TryGetValue(id, out var l) ? l.Name : "";
        return new StripCell("quiet", "WITHOUT EARTH", ever ? "for good" : Num(e.QuietSols, "0"), ever ? "" : "sols", "", "", ever ? "" : $"{first.ToLowerInvariant()} first", ever ? Tone.Good : Tone.Calm, new List<DeckRow>
        {
            new("If Earth went quiet, you would last", ever ? "for good" : string.Format(Inv, "{0:0} sols", e.QuietSols), ever ? Tone.Good : Tone.Calm,
                "No ship, no drop, nothing more from Earth: what is in the stores, against what is eaten and what is grown and melted here"),
            new("What would run out first", ever ? "nothing" : first),
            new("Food and clean water only", "", Tone.Calm, "Spares, air and power have their own numbers"),
        });
    }
}
