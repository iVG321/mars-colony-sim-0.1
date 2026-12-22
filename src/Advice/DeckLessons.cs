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

    /// <summary>The first lesson not learnt yet, or null when there is none, or the colony is past its first days.</summary>
    public static (LessonDef Lesson, int Number)? Lesson(ColonySnapshot s, GameData data, IReadOnlySet<string> learnt)
    {
        if (s.Sol > data.LessonsUntilSol) return null;
        for (int k = 0; k < data.Lessons.Count; k++) if (!learnt.Contains(data.Lessons[k].Id)) return (data.Lessons[k], k + 1);
        return null;
    }
}
