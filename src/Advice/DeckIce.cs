using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>What an ice tag on the map says: a few letters on the tag, and the small card under the pointer.</summary>
public sealed record IceWords(string Tag, string Title, IReadOnlyList<string> Lines, string Next, Tone NextTone);

public static partial class Deck
{
    /// <summary>A find. By radar alone the water is a guess and says so; the one great deposit (<paramref name="rich"/>: its name) never says how much there is.</summary>
    public static IceWords IceFound(FoundDepositSnap f, string? rich, GameData data)
    {
        string water = string.Format(Inv, "{0:#,0} t", Math.Max(1, f.WaterKg / 1000));
        var lines = new List<string> { f.ByRadar ? string.Format(Inv, "Radar is {0:0}% sure", f.Confidence * 100) : f.Near ? "A core proved it" : "Surveyed on foot" };
        lines.Add(rich != null ? "More water than the colony can use" : $"About {water} of water");
        if (!f.ByRadar) lines.Add(string.Format(Inv, "{0:0}% ice, {1:0.#} m down", f.WaterFraction * 100, f.DepthM));
        string? taker = data.Buildings.Values.FirstOrDefault(d => f.Near ? d.SitsOn != null : d.DigsFamily == f.Family)?.Name;
        return new IceWords(rich ?? (f.ByRadar ? water + " ?" : water), rich ?? Cap(f.Family), lines,
            f.ByRadar ? f.Near ? "Send somebody for a core to be sure" : "Survey on foot to be sure" : taker != null ? $"Place the {Low(taker)} here" : "", f.ByRadar ? Tone.Warning : Tone.Notice);
    }

    /// <summary>A spot seen from orbit that nobody has looked at yet.</summary>
    public static IceWords IceMaybe(double odds, double mapped)
    {
        var lines = new List<string> { string.Format(Inv, "Seen from orbit, {0:0}% likely", odds * 100) };
        if (mapped >= 0.02) lines.Add(string.Format(Inv, "{0:0}% of it searched", mapped * 100));
        return new IceWords(string.Format(Inv, "ice? {0:0}%", odds * 100), "Maybe ice", lines, "Send a rover or somebody to survey it", Tone.Warning);
    }

    /// <summary>The line of news when ice is found.</summary>
    public static string IceNews(FoundDepositSnap f, string? rich) => rich != null ? string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down", Low(rich), f.WaterFraction * 100, f.DepthM)
        : string.Format(Inv, "Ice found: {0}, {1:0}% ice {2:0.#} m down, about {3:#,0} t of water", f.Family, f.WaterFraction * 100, f.DepthM, f.WaterKg / 1000);
}
