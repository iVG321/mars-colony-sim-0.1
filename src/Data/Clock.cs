namespace MarsColony.Data;

/// <summary>The game's clock beside the player's (data/clock.json): how much of a sol goes by in a real second, and the small hours that go by
/// faster. Pure numbers: the sim never reads them, only who steps it does (Host.LiveColony).</summary>
public sealed class ClockDef
{
    public double GameSPerRealS { get; init; } = 60;
    public double NightFromH { get; init; }
    public double NightToH { get; init; }
    public double NightTimes { get; init; } = 1;
    public double NightEaseS { get; init; }

    double NightH => ((NightToH - NightFromH) % 24 + 24) % 24;

    /// <summary>What the picked speed is multiplied by at this local hour: 1 by day, NightTimes in the small hours, a smooth way from one to
    /// the other inside them that takes NightEaseS real seconds at the picked speed.</summary>
    public double Night(double localHour, double solS, double speed)
    {
        double into = ((localHour - NightFromH) % 24 + 24) % 24;
        if (into >= NightH || NightTimes == 1) return 1;
        double hourS = solS / 24, edgeS = Math.Min(into, NightH - into) * hourS;
        // the game seconds that go by in the ease: its mean pace is half way
        double easeS = NightEaseS * GameSPerRealS * Math.Max(speed, 1) * (1 + NightTimes) / 2;
        double u = easeS > 0 ? Math.Clamp(edgeS / easeS, 0, 1) : 1;
        return 1 + (NightTimes - 1) * u * u * (3 - 2 * u);
    }

    /// <summary>A whole sol in real seconds at 1x (the eases left out).</summary>
    public double SolRealS(double solS) => solS / GameSPerRealS * (1 - NightH / 24 * (1 - 1 / NightTimes));

    internal static ClockDef From(IReadOnlyDictionary<string, double> v)
    {
        double Of(string key, double least) => v.TryGetValue(key, out var x) ? x >= least ? x : throw new DataException($"clock.json: {key} {x} is under {least}") : throw new DataException($"clock.json has no {key}");
        return new ClockDef { GameSPerRealS = Of("game_s_per_real_s", 1), NightFromH = Of("night_from_h", 0), NightToH = Of("night_to_h", 0), NightTimes = Of("night_times", 1), NightEaseS = Of("night_ease_s", 0) };
    }
}
