using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What a greenhouse is doing, in one word and one line. Its pumps and its valve turn day and night, so "running" says nothing: growing or
/// not growing is what the player wants to know, and what holds it.</summary>
public static partial class Why
{
    /// <summary>Under this share of its lamps' or the sun's full light a crop only just grows.</summary>
    const double Glimmer = 0.02;

    /// <summary>Does the building do what it is there for? A plant is not running because its valve is open or its pumps turn: one of the machines
    /// that make something has to.</summary>
    public static bool Makes(BuildingSnap b)
    {
        var makers = b.Parts.Where(p => p.Crop || b.OperateSeats > 0 && p.Out.Any(o => !o.Resource.StartsWith("vent_", StringComparison.Ordinal))).ToList();
        return (makers.Count > 0 ? makers : b.Parts).Any(p => p.Run > 0);
    }

    /// <summary>A building that grows a crop: its state, how it stands, and the line after its name. Null for every other building.</summary>
    public static (string Status, Tone Tone, string Line)? Crop(BuildingSnap b, IReadOnlyList<CutSnap>? cuts)
    {
        var crops = b.Parts.Where(p => p.Crop).ToList();
        if (crops.Count == 0) return null;
        var real = cuts?.Where(c => !c.Spare && c.GotPerS < c.AskedPerS * 0.999).ToList() ?? new List<CutSnap>();
        static bool Lamps(PartRunSnap p) => p.In.Any(i => i.Resource == "power");
        var on = crops.Where(p => p.Run > 1e-9).ToList();
        if (on.Count == 0)
        {
            // the night first: with no sun and no power to spare, nothing is wrong
            bool dark = crops.Any(p => p.Held == HeldWhy.Dark), cut = crops.Any(p => real.Any(c => c.Part == p.Name));
            if (dark && !cut)
                return ("Not growing", Tone.Calm, "nothing grows in the dark" + (crops.Any(Lamps) ? ". Its lamps wait for power to spare, or for the sun" : ". It goes on at sunrise"));
            foreach (var p in crops.OrderByDescending(p => real.Any(c => c.Part == p.Name)))
                if ((p.Held is not (HeldWhy.Dark or HeldWhy.Sunlit) || real.Any(c => c.Part == p.Name)) && PartState(b, p, real) is { } st)
                {
                    int k = st.IndexOf(": ", StringComparison.Ordinal);
                    bool waits = st.StartsWith("waiting: ", StringComparison.Ordinal);
                    return ("Not growing", Tone.Warning, "nothing grows, " + (waits ? "it waits for " : "") + (k > 0 ? st[(k + 2)..] : st));
                }
            return ("Not growing", Tone.Warning, "nothing grows");
        }
        double kgDay = on.Sum(p => p.Out.Where(o => o.Resource == "food").Sum(o => o.PerS) * p.Run) * 86400;
        bool sun = on.Any(p => !Lamps(p)), lamps = on.Any(Lamps);
        string by = sun && lamps ? "the sun and its lamps" : sun ? "the sun" : "its lamps";
        double soil = b.Soil?.Share ?? 1, care = b.Care?.Run ?? 1;
        bool barely = on.Sum(p => p.Run) < Glimmer * soil * care;
        string line = barely ? $"barely grows, there is little light" : string.Format(Inv, "grows {0} kg of food a day by {1}", kgDay.ToString(kgDay >= 10 ? "0" : kgDay >= 1 ? "0.0" : "0.00", Inv), by);
        // what holds it, the thing to mend first; two of them at most
        var holds = new List<string>();
        var tone = Tone.Good;
        foreach (var g in real.Where(c => c.Reason != CutWhy.InputShort).GroupBy(c => (c.Part, c.Resource)))
        {
            tone = Tone.Warning;
            holds.Add(string.Format(Inv, "Short of {0}: {1} at {2:0}%", Res(b.Labels, g.Key.Resource), g.Key.Part.ToLowerInvariant(), g.Sum(c => c.GotPerS) / g.Sum(c => c.AskedPerS) * 100));
        }
        if (b.Wear.Where(w => w.Worn).MinBy(w => w.Condition) is { } worn)
        {
            if (tone == Tone.Good) tone = Tone.Notice;
            holds.Add(string.Format(Inv, "Worn to {0:0}%, {1}", worn.Condition * 100, Repair(worn)));
        }
        var slow = new List<(double Share, string Words)>();
        if (care < 0.9) slow.Add((care, string.Format(Inv, "Too few workers slow it to {0:0}%", care * 100)));
        if (soil < Deck.BlackSoil) slow.Add((soil, string.Format(Inv, "Its soil gives {0:0}% of a full harvest", soil * 100)));
        holds.AddRange(slow.OrderBy(x => x.Share).Select(x => x.Words));
        return (barely ? "Barely growing" : "Growing", tone, string.Join(". ", holds.Take(2).Prepend(line)));
    }
}
