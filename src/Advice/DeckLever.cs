using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One notch of a building's priority lever: the band, its name, whether the lever can go there, and what it means or why not.</summary>
public sealed record LeverNotch(string Id, string Name, bool Open, string Tip);

/// <summary>A building's priority as a lever: the notches from the lowest to the highest, and the one it stands in. Head: whose priority it is (only the extras of a home move).
/// Locked: life support, which nothing moves.</summary>
public sealed record PriorityLever(string Head, string Word, int At, bool Locked, IReadOnlyList<LeverNotch> Notches);

public static partial class Deck
{
    /// <summary>The lever on a building's card. Null: it is only a mark on the ground.</summary>
    public static PriorityLever? Lever(ColonySnapshot s, BuildingSnap b, GameData? data)
    {
        if (data == null || data.Buildings.GetValueOrDefault(b.Kind) is { Marked: true }) return null;
        int last = s.Bands.Length - 1, at = b.BumpedBand != null ? Array.IndexOf(s.Bands, b.BumpedBand) : 0;
        if (at < 1)
        {
            string top = $"{s.BandNames[0]}: always first, and never cut before anything else. Nothing moves it";
            return new PriorityLever("Priority", s.BandNames[0], last, true, Enumerable.Range(0, last + 1).Select(i => new LeverNotch(s.Bands[last - i], s.BandNames[last - i], false, top)).ToList());
        }
        bool extras = b.Band == s.Bands[0];
        int own = at - b.Bump, most = data.Spine.BumpBands, low = Math.Min(last, own + most), high = Math.Max(1, own - most);
        string Name(int k) => s.BandNames[k];
        var notches = new List<LeverNotch>();
        for (int k = last; k >= 1; k--)
        {
            bool open = k >= high && k <= low;
            string means = (extras ? "its lamps and other extras; its life support stays on top. " : "") + (b.Work != null ? "power, materials and people go to it " : "power and people go to it ")
                + (k == 1 ? $"right after what is {Name(0)}" : $"after what is {Name(k - 1)}") + (k < last ? $", before what is {Name(k + 1)}" : ", last of all")
                + (b.OwnGrid ? "" : s.BandFloors[k] >= 1 ? ". It uses no battery while the power switch stands on Saving" : s.BandFloors[k] > 0 ? string.Format(Inv, ". It runs the battery down to {0:0}%, then it stops", s.BandFloors[k] * 100) : ". It runs the battery down to nothing");
            string tip = open ? $"{Name(k)}: {means}." + (k == at ? " It stands here now" : " Click or drag to put it here") + " (PgUp, PgDn)"
                : $"{Name(k)}: shut. " + (k < high && high == 1 ? NoBandUp(s, b) : $"It is {Name(own)} by itself, and a building moves {(most == 1 ? "one step" : $"{most} steps")} at most");
            notches.Add(new LeverNotch(s.Bands[k], Name(k), open, tip));
        }
        return new PriorityLever(extras ? "Extras" : "Priority", Name(at), last - at, false, notches);
    }

    /// <summary>How many bands a building has to move to stand as near to a notch as it may; 0: it stands there, or cannot move.</summary>
    public static int LeverStep(ColonySnapshot s, BuildingSnap b, GameData data, string band)
    {
        if (Lever(s, b, data) is not { Locked: false } lever) return 0;
        int want = lever.Notches.ToList().FindIndex(n => n.Id == band);
        if (want < 0) return 0;
        int to = Enumerable.Range(0, lever.Notches.Count).Where(i => lever.Notches[i].Open).MinBy(i => Math.Abs(i - want));
        return lever.At - to;
    }
}
