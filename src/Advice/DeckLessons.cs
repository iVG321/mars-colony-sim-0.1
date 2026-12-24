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

    /// <summary>The lesson to show: the one whose moment has come (or that is up already, by id), else the first of the row not learnt yet. Null
    /// when there is none, or the colony is past its first days. Number: its place in the row, 0 outside it.</summary>
    public static (LessonDef Lesson, int Number)? Lesson(ColonySnapshot s, GameData data, IReadOnlySet<string> learnt, string? up)
    {
        foreach (var l in data.Lessons)
            if (l.When != null && !learnt.Contains(l.Id) && (l.Id == up || Now(l.When, s))) return (l, 0);
        if (s.Sol > data.LessonsUntilSol) return null;
        int n = 0;
        foreach (var l in data.Lessons)
        {
            if (l.When != null) continue;
            n++;
            if (!learnt.Contains(l.Id)) return (l, n);
        }
        return null;
    }

    static bool Now(string moment, ColonySnapshot s) => moment switch
    {
        "suitport" => s.Buildings.Any(b => b.Lock is { Cycling: > 0 }) && s.Colonists.Any(c => c.Doing == CrewDoing.WaitingLock && !c.Outside),
        "lab" => s.Tech is { AllOpen: false, Labs: > 0 },
        "compost" => s.Stores.Any(x => x.Resource == "compost" && x.Level > 0.5),
        "soil" => s.Buildings.Any(b => b.Soil != null && b.Work == null),
        "black_soil" => s.Buildings.Any(b => b.Soil is { Share: >= BlackSoil }),
        _ => false,
    };
}
