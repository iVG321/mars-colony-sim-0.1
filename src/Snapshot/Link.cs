namespace MarsColony.Snapshot;

/// <summary>Whether a dish hears Earth, or what stops it: switched off, worn out, no power for its receiver, dust in a laser's way, the Sun
/// between the planets. Quiet: it hears Earth, orders get out, but its transmitter has too little power for results and calls.</summary>
public enum DishWhy : byte { Up, Off, Broken, NoPower, Dust, Sun, Quiet }

/// <summary>A dish: its building, what it can send (GB a sol) and how long before a flare it hears Earth's word of it (h; 0: no earlier).</summary>
public sealed record DishSnap(string Id, string Kind, string Name, double GbSol, DishWhy Why, double FlareWarnH)
{
    public bool Hears => Why is DishWhy.Up or DishWhy.Quiet;
    /// <summary>What it can send with the power it gets (GB a sol).</summary>
    public double NowGbSol { get; init; }
}

/// <summary>A lab result waiting to go home: what is left of it, its size (GB), and the Mission Support it pays on arrival.</summary>
public sealed record ResultSnap(string Label, double LeftGb, double SizeGb, double PaysMs);

/// <summary>The line to Earth (Sim/Comms.cs).</summary>
public sealed class LinkSnap
{
    /// <summary>No order gets to Earth now, and for how long no dish has heard it.</summary>
    public bool Down { get; init; }
    public double DownSols { get; init; }
    /// <summary>The Sun stands between the planets; the blackout on now or the next one, and when HALE-9 speaks and warns of it (sols before).</summary>
    public bool SunBetween { get; init; }
    public double SunFromSol { get; init; }
    public double SunToSol { get; init; }
    public double SunWarnSols { get; init; }
    public double SunLoudSols { get; init; }
    /// <summary>What the dishes that hear Earth can send together (GB a sol): the one number.</summary>
    public double GbSol { get; init; }
    /// <summary>What everyone's calls home would take (GB a sol), and the share the crew has been getting (0 to 1).</summary>
    public double CallsAskGbSol { get; init; }
    public double CallsShare { get; init; }
    /// <summary>No dish brings video letters now: text messages only, and word from home fills halfway.</summary>
    public bool TextsOnly { get; init; }
    /// <summary>How long till the first picture from orbit is down (sols), NaN when none is on its way.</summary>
    public double PictureInSols { get; init; } = double.NaN;
    /// <summary>What the lab's results get now (GB a sol), the ones waiting, and all sent so far (GB).</summary>
    public double ResultsGbSol { get; init; }
    public required IReadOnlyList<ResultSnap> Results { get; init; }
    public double SentGb { get; init; }
    public required IReadOnlyList<DishSnap> Dishes { get; init; }
    /// <summary>How long a message takes one way (minutes): the light's time, no dish shortens it.</summary>
    public double DelayMin { get; init; }
    /// <summary>How long before a flare the colony hears of it now (h).</summary>
    public double FlareNoticeH { get; init; }

    public double WaitingGb { get { double s = 0; foreach (var r in Results) s += r.LeftGb; return s; } }
    public double WaitingMs { get { double s = 0; foreach (var r in Results) s += r.PaysMs; return s; } }
    /// <summary>Sols till the waiting results are home, with the crew's calls sharing the line; infinite while it is down.</summary>
    public double WaitSols
    {
        get
        {
            double gb = WaitingGb;
            if (gb <= 0) return 0;
            if (Down || GbSol <= 0) return double.PositiveInfinity;
            // both ask for airtime at once: what the results ask (the whole line) against the calls
            return gb / Math.Max(GbSol - CallsAskGbSol, GbSol * GbSol / (GbSol + CallsAskGbSol));
        }
    }
}
