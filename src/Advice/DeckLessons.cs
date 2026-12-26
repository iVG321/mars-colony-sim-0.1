using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>HALE-9's first lessons (data/lessons.json): which one is up. What is learnt already is the view's to keep; nothing here touches the run.</summary>
public static partial class Deck
{
    /// <summary>Is this lesson done: any of its atoms holds. seen: what the player has done on screen ("building", "tab_goals"); before: how many of each kind stood or were laid out at the start.</summary>
    public static bool LessonDone(LessonDef l, ColonySnapshot s, IReadOnlySet<string> seen, IReadOnlyDictionary<string, int> before)
    {
        foreach (var atom in l.Done)
            if (atom.StartsWith("view:", StringComparison.Ordinal) ? seen.Contains(atom[5..])
                : atom.StartsWith("placed:", StringComparison.Ordinal) && s.Buildings.Count(b => b.Kind == atom[7..]) > before.GetValueOrDefault(atom[7..])) return true;
        return false;
    }

    /// <summary>The lesson to show: the one that is up already (by id), else the first not learnt whose moment has come. free: HALE-9's card has nothing to
    /// press now. A lesson never stands over the next step or over trouble: it waits, or makes room. Null: none.</summary>
    public static LessonDef? Lesson(ColonySnapshot s, GameData data, IReadOnlySet<string> learnt, string? up, Voice voice)
    {
        if (voice.Card.Press != null || voice.Card.Kind is CardKind.Trouble or CardKind.News) return null;
        bool Can(LessonDef l) => !learnt.Contains(l.Id) && (!l.First || s.Sol <= data.LessonsUntilSol);
        return data.Lessons.FirstOrDefault(l => l.Id == up && Can(l)) ?? data.Lessons.FirstOrDefault(l => Can(l) && Now(l.When, s, data, voice));
    }

    static bool Now(string moment, ColonySnapshot s, GameData data, Voice voice) => moment switch
    {
        "start" => true,
        "work" => s.Colonists.Any(c => c.Outside && c.Alive) && s.Buildings.Any(b => b.Work is { Down: false }),
        "wait" => voice.Card.Kind == CardKind.Calm || voice.Card.Kind == CardKind.Goal,
        "list" => voice.Card.More > 0,
        "air" => s.Sol >= 1,
        "night" => s.SunElevationDeg <= 0,
        "paid" => s.Earth?.Goals.Any(g => g.State == GoalState.Met) == true,
        "money" => s.Earth is { } e && e.Depot.Any(d => d.Left > 0 && d.Price <= e.MsHeld),
        "storm" => StormNow(s) != null,
        "suitport" => s.Buildings.Any(b => b.Lock is { Cycling: > 0 }) && s.Colonists.Any(c => c.Doing == CrewDoing.WaitingLock && !c.Outside),
        "lab" => s.Tech is { AllOpen: false, Labs: > 0 },
        "ice" => s.Scout is { NearHints: > 0 } && IceKnown(s, data),
        "compost" => s.Stores.Any(x => x.Resource == "compost" && x.Level > 0.5),
        "soil" => s.Buildings.Any(b => b.Soil != null && b.Work == null),
        "black_soil" => s.Buildings.Any(b => b.Soil is { Share: >= BlackSoil }),
        _ when moment.StartsWith("rises:", StringComparison.Ordinal) => s.Buildings.Any(b => b.Kind == moment[6..] && b.Work is { Down: false, Done: > 0 }),
        _ => moment.StartsWith("stands:", StringComparison.Ordinal) && s.Buildings.Any(b => b.Kind == moment[7..] && b.Work == null),
    };
}
