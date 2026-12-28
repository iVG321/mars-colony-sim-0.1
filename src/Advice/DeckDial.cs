using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>One thing a room waits for before its hatches open: which (its sign and colour are data/room_opening.json's), how far it is (0 to 1),
/// and whether it stands still: at the rate it goes now it would never get there, or only in days.</summary>
public readonly record struct DialSlice(string Thing, double Share, bool Still);

/// <summary>The dial over a room that is opening. Holds: the slice that holds it up most, -1 when all are full.</summary>
public sealed record RoomDial(IReadOnlyList<DialSlice> Slices, int Holds);

/// <summary>A room on its way to open, as a picture and in words: what it needs, how far each of it is, and when. A new thing to wait for is one more
/// line in WaitsFor.</summary>
public static partial class Deck
{
    /// <summary>Behind shut hatches, on its way to open: a new room, one opened up again, a patched one taking air, or a bigger room that is built and fills.</summary>
    public static bool IsOpening(BuildingSnap b) => b.Work != null ? Why.AirIn(b) != null : b.Hole is { } hole ? hole == HolePhase.Filling : b.Room is { Stage: RoomStage.Opening };

    public static RoomDial? DialOf(ColonySnapshot s, BuildingSnap b, GameData data)
    {
        if (!IsOpening(b)) return null;
        var waits = WaitsFor(s, b, data).ToList();
        var slices = waits.Select(w => new DialSlice(w.Thing, w.Share, w.Share < 1 && !(w.Hours < data.Hints.DialStillH))).ToList();
        int holds = -1;
        for (int k = 0; k < slices.Count; k++)
            if (slices[k].Share < 1 && (holds < 0 || Longer(k, holds))) holds = k;
        return new RoomDial(slices, holds);

        // what stands still holds it up more than what moves; of two that move the one that takes longer, of two that do not the emptier one
        bool Longer(int k, int than) => slices[k].Still != slices[than].Still ? slices[k].Still : slices[k].Still ? slices[k].Share < slices[than].Share : waits[k].Hours > waits[than].Hours;
    }

    /// <summary>What the room's hatches wait for (Mothball.cs RoomsStep, Hull.cs for a patched one): how far each is, and the hours it still takes (null: it will not get there).</summary>
    static IEnumerable<(string Thing, double Share, double? Hours)> WaitsFor(ColonySnapshot s, BuildingSnap b, GameData data)
    {
        if (b.Work != null) { if (Why.AirIn(b) is { } inside) yield return ("air", inside.Have / inside.Need, PipedInH(s, b.Work, data)); yield break; }
        if ((b.Hole != null ? HoleIn(s, b.Id)?.Fill : b.Room?.Fill) is { } air) yield return ("air", air.AirDone, air.OpenInH);
        // a patched room opens on its pressure alone: people were in it a few hours ago
        if (b.Hole == null && b.Heat is { } v)
            yield return ("heat", Math.Clamp((v.TempK - data.Hints.DialFromK) / (v.LifeSupportFloorK - data.Hints.DialFromK), 0, 1), v.WarmInH);
    }

    /// <summary>The hours a bigger room's air still takes, the slower gas of the two: the valve's pace while the tanks hold it, the makers' for what they do not. Null: nobody makes the rest.</summary>
    static double? PipedInH(ColonySnapshot s, WorkSnap w, GameData data)
    {
        double most = 0;
        foreach (var x in w.Materials)
        {
            if (!x.Piped || x.HaveKg >= x.NeedKg - 1e-6) continue;
            double rest = x.NeedKg - x.HaveKg, h = rest / x.NeedKg * (data.Events.Strikes?.RefillS ?? 0) / 3600;
            // the cabin's oxygen is made good as it goes; buffer gas comes out of the tanks, and past those from whatever makes it
            if (x.Resource == "n2_bottled" && x.SourceKg < rest) { if (GasMadeKgSol(s) is not (> 0 and var made)) return null; h = Math.Max(h, (rest - x.SourceKg) / made * s.SolS / 3600); }
            most = Math.Max(most, h);
        }
        return most;
    }

    /// <summary>What it still waits for, in words: "air 43%, opens at 97%, about 3 h; -9 °C, opens at 12 °C, about 4 h".</summary>
    static string OpensWhen(BuildingSnap b)
    {
        var parts = new List<string>(2);
        if (b.Room?.Fill is { AirDone: < 1 } air) parts.Add(string.Format(Inv, "air {0:0}%, opens at {1:0}%, {2}", FillShare(air) * 100, air.OpenShare * 100, air.OpenInH is { } h ? InHours(h) : "none goes in"));
        if (b.Heat is { } v && v.TempK < v.LifeSupportFloorK) parts.Add($"{Why.C(v.TempK)}, opens at {Why.C(v.LifeSupportFloorK)}, {WarmsIn(v)}");
        return parts.Count == 0 ? "its hatches are opening" : string.Join("; ", parts);
    }

    static string WarmsIn(VolumeSnap v) => v.WarmInH is { } h ? InHours(h) : "too little heat";

    static string InHours(double h) => h < 1 ? "under an hour" : h < 48 ? string.Format(Inv, "about {0:0} h", h) : "days to go";
}
