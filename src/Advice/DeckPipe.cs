using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The reactor's heat pipe in HALE-9's words (skeleton 18m): only when the electric heaters had to take over.</summary>
public static partial class Deck
{
    /// <summary>This room's heat comes down the pipe, and the pipe has more of it: what its walls lose costs no power.</summary>
    static bool OnPipe(ColonySnapshot s, VolumeSnap v) => v.Piped && s.Buildings.Where(b => b.Site == v.Site && b.Radiator is { PipeM: > 0 }).Sum(b => b.Radiator!.PipeW - b.Radiator.ToBaseW) > 100;

    /// <summary>The pipe is cold, or more rooms hang on it than it can warm: the heaters run on the battery now.</summary>
    static IEnumerable<Need> PipeNeeds(ColonySnapshot s, GameData data)
    {
        var reactors = s.Buildings.Where(b => b.Work == null && b.Radiator is { PipeM: > 0 }).ToList();
        if (reactors.Count == 0) yield break;
        double heaters = s.Volumes.Where(v => v.Piped).Sum(v => v.HeaterLsAskW + v.HeaterComfortAskW);
        if (heaters < data.Hints.PipeHeatersW) yield break;
        double has = reactors.Sum(b => b.Radiator!.PipeW), need = s.PipedMeanW;
        var off = reactors.FirstOrDefault(b => b is { Off: true, Switchable: true });
        string battery = string.Format(Inv, "The battery stands at {0:0}%.", s.BatteryFrac * 100);
        if (has < 1)
            yield return new Need(off != null ? "The reactor is switched off: electric heaters took over" : "The reactor is cold: electric heaters took over", string.Format(Inv, "They want {0:0.0} kW now, about {1:0.0} over a whole sol. {2}", heaters / 1000, need / 1000, battery)
                + (s.BatteryFrac < data.Hints.PipeBatteryFrac ? " When it is empty, the rooms freeze." : ""), s.BatteryFrac < data.Hints.PipeBatteryFrac ? Tone.Warning : Tone.Notice, "temp", reactors[0].Id) { Event = true, Key = "pipe", Verb = off != null ? "Switch it on" : null, Press = off != null ? "switch:" + off.Id : null };
        else if (reactors.Any(b => b.RampLeftH > 0.05))
            yield return new Need("The reactor is warming up: electric heaters help out", string.Format(Inv, "They take {0:0.0} kW till it is hot again. {1}", heaters / 1000, battery), Tone.Notice, "temp", reactors[0].Id) { Key = "pipe" };
        else
            yield return new Need("The heat pipe has no more to give", string.Format(Inv, "The rooms take all {0:0} kW of it, and their electric heaters {1:0.0} kW more. {2}", has / 1000, heaters / 1000, battery), Tone.Notice, "temp", reactors[0].Id) { Key = "pipe" };
    }
}
