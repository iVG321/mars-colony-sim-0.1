using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>The lab this minute: what it is at (Job, "" for nothing), who has it in hand (null: nobody), what they are doing or why it stands, how far it is, and whether it moves.</summary>
public sealed record BenchNow(string Job, string Title, string Line, CrewMemberSnap? Who, double Share, bool Runs);

/// <summary>A line of the lab's notebook: the box, the sol it was found out (-1: nobody wrote it down), who by (a first name, or "") and what they wrote.</summary>
public sealed record NoteLine(string Job, int Sol, string Who, string Text);

/// <summary>Beside the tech tree (Ivo, 2026-12-26: "maybe some extra info here about whats running now or what's already done? Be creative"): the bench as it is now, and the
/// notebook that gets a line with every discovery. Sol and name come from the colony's log, so the save needs nothing new.</summary>
public static partial class Deck
{
    public static BenchNow Bench(ColonySnapshot s, GameData data)
    {
        var t = s.Tech!;
        if (t.Job is not { } j)
            return t.Labs == 0 ? new BenchNow("", "No science lab yet", "It is in the build menu, under Research.", null, 0, false) : new BenchNow("", "The bench is empty", "Pick a box that glows.", null, 0, false);
        double share = j.NeedS > 0 ? Math.Min(1, j.DoneS / j.NeedS) : 0;
        string title = StepLabel(data, j.Job) is var name && name != j.Job ? name : j.Label;
        if (j.Fetch is { } f)
        {
            var goes = f.Who >= 0 && f.Who < s.Colonists.Count ? s.Colonists[f.Who] : null;
            return new BenchNow(j.Job, title, Sentence(goes != null ? FetchShort(s, j) : "waits for a sample from outside"), goes, share, goes != null);
        }
        var sits = s.Colonists.FirstOrDefault(c => c.Alive && c.Doing == CrewDoing.Operating && s.Buildings.Any(b => b.Id == c.AtId && data.Buildings.TryGetValue(b.Kind, out var d) && d.Parts.Any(p => p.Law == "lab_bench")));
        if (double.IsNaN(j.LeftS)) return new BenchNow(j.Job, title, Sentence(LabHeldShort(s, data, j)), sits, share, false);
        return new BenchNow(j.Job, title, (sits != null ? FirstName(sits.Name) + " is at the bench. " : "") + (j.LeftS < 3600 ? "Nearly there." : string.Format(Inv, "About {0:0} h left.", j.LeftS / 3600)), sits, share, true);
    }

    /// <summary>Every box that is done, in the order it was found out. What the log no longer has stands first, without a day.</summary>
    public static IReadOnlyList<NoteLine> Notebook(ColonySnapshot s, GameData data, IReadOnlyList<TreeBox> tree)
    {
        var lines = new List<NoteLine>();
        var first = new Dictionary<string, LogSnap>(StringComparer.Ordinal);
        foreach (var l in s.Log) if (l.Kind is LogKind.Researched or LogKind.Experiment) first.TryAdd((l.Kind == LogKind.Researched ? "node:" : "exp:") + l.What, l);
        foreach (var b in tree)
        {
            if (b.Look != TreeLook.Done) continue;
            bool node = b.Job.StartsWith("node:", StringComparison.Ordinal);
            string id = b.Job[(b.Job.IndexOf(':') + 1)..], called = node ? s.Tech!.Node(id)?.Label ?? id : s.Tech!.Experiments.FirstOrDefault(e => e.Id == id)?.Label ?? id;   // the log keeps names
            var at = first.GetValueOrDefault((node ? "node:" : "exp:") + called);
            lines.Add(new NoteLine(b.Job, at == null ? -1 : (int)at.Sol, at is { N: > 0 } && at.N <= s.Colonists.Count ? FirstName(s.Colonists[at.N - 1].Name) : "", b.Def.Note));
        }
        return lines.OrderBy(l => l.Sol).ToList();   // a stable sort: the tree's own order within a sol
    }
}
