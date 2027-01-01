namespace MarsColony.Snapshot;

/// <summary>Where a tech map node stands (old rule): its parents not all lit; open with nothing of it standing; lit with its kinds from Earth;
/// researched (its Mars-made kinds may be built); one of its Mars-made kinds stands (made on Mars).</summary>
public enum TechStage : byte { Locked, Open, FromEarth, Researched, MadeOnMars }

/// <summary>Why a lab job cannot start (Ok: it can). Running: it is the job the lab runs now. NoGain: the node has no kind that waits for it, so
/// Sending: its last result still waits for the line to Earth
/// (Comms.cs). Researching a NoGain node would only change its label (refused so it never spends scarce samples).</summary>
public enum LabWhy : byte { Ok, Running, Busy, NoLab, Done, Locked, Samples, Missing, Floor, Hidden, NothingToResearch, Future, Unknown, NoGain, Sending, Core, Full }

/// <summary>A building kind on a node: whether one stands, and whether it is built from Mars-made material (so it waits for the research).
/// KitWaits: its Earth kit waits for the research too.</summary>
public sealed record TechKindSnap(string Kind, string Name, bool Standing, bool MarsMade, bool KitWaits);

/// <summary>One node of the tech map (what can be built; the page the player sees is Advice's TechTree): its parents, its stage, whether it is lit, its research (bench seconds, samples), its kinds, and whether its research can start.</summary>
public sealed record TechNodeSnap(string Id, string Label, string[] Parents, string Words, TechStage Stage, bool Lit,
    bool Future, double ResearchS, int Samples, IReadOnlyList<TechKindSnap> Kinds, LabWhy Research)
{
    /// <summary>Its research is done (it can be before its first building may be placed).</summary>
    public bool Known { get; init; }
    /// <summary>What the lab works on here, in words, and what the work is ("" for none).</summary>
    public string ResearchName { get; init; } = "";
    public string ResearchDoes { get; init; } = "";
    /// <summary>Its parents not lit yet.</summary>
    public string[] DarkParents { get; init; } = Array.Empty<string>();
}

/// <summary>Why a kind cannot be placed yet: its node (by id) is locked behind DarkParents, or open but not researched (NeedsResearch).</summary>
public sealed record KindLockSnap(string Kind, string Node, bool NeedsResearch, string[] DarkParents)
{
    /// <summary>NeedsResearch holds back its Earth kit as well: it cannot be ordered or bought yet either.</summary>
    public bool Kit { get; init; }
    /// <summary>Held back by its tier (Group, Tier from 2) or by what the kind itself asks for (Tier 0): one of Wants has to stand (empty: one does), something of each of
    /// Makes ("parts|spares": either) has to be made here. Both empty with a Tier: what stands has yet to run.</summary>
    public string Group { get; init; } = "";
    public int Tier { get; init; }
    public string[] Wants { get; init; } = Array.Empty<string>();
    public string[] Makes { get; init; } = Array.Empty<string>();
    /// <summary>Neither the lab nor the tech map's lines: something has to stand or be made first.</summary>
    public bool ByTier => !NeedsResearch && DarkParents.Length == 0;
}

/// <summary>A lab experiment: bench seconds, clean water drawn over its run and the part burned (kg), points paid once its result is home, and whether
/// it can start (Missing: the kinds or nodes it waits for).</summary>
public sealed record ExperimentSnap(string Id, string Label, double LabS, double WaterKg, double LostKg, double Points, LabWhy Why, string[] Missing)
{
    /// <summary>Its result's size (GB: it pays once that is home), the rover samples it uses up, and whether it can be done again.</summary>
    public double ResultGb { get; init; }
    public int Samples { get; init; }
    public bool Repeat { get; init; }
    /// <summary>It was done, once at least.</summary>
    public bool Known { get; init; }
    /// <summary>How long it runs by itself after the bench (sols).</summary>
    public double Sols { get; init; }
    /// <summary>What somebody has to bring in from outside for it (kg), 0: nothing, or it is here.</summary>
    public double FetchKg { get; init; }
}

/// <summary>How far what an experiment wants from outside has come: nobody has gone yet, somebody walks out, scoops, carries it home.</summary>
public enum FetchStage : byte { Waits, Walking, Scooping, Carrying }

/// <summary>The errand of the running experiment: its stage and who is on it (a colonist's index, -1: nobody yet).</summary>
public sealed record FetchSnap(FetchStage Stage, int Who);

/// <summary>The lab's running job: "node:id" or "exp:id", its label, bench seconds done and needed, bench seconds a second now (0: paused),
/// an experiment's water (kg), the water it has drawn so far and burned so far.</summary>
public sealed record LabJobSnap(string Job, string Label, bool IsNode, double DoneS, double NeedS, double RatePerS, double WaterKg, double DrawnKg, double BurnedKg)
{
    public LabHeld Held { get; init; }
    /// <summary>Somebody has to bring its sample in first; null: nothing to wait for.</summary>
    public FetchSnap? Fetch { get; init; }
    /// <summary>Seconds of game time to finish at the bench's rate now; NaN while paused.</summary>
    public double LeftS => RatePerS > 1e-9 ? Math.Max(0, NeedS - DoneS) / RatePerS : double.NaN;
}

/// <summary>An experiment that runs by itself: its job, how much of its time is over (0 to 1), and the sols left.</summary>
/// <summary>How a job turned out: what the lab says, the notebook's line, and whether it has to be done again (then Words says what went wrong).</summary>
public sealed record LuckSnap(string Job, string Words, string Note, bool Again)
{
    /// <summary>Which of its outcomes it was (data/tech.json luck), and the share lost where it is ice.</summary>
    public string Id { get; init; } = "";
    public double Lost { get; init; }
}

/// <summary>A result of the lab's nobody has read yet: its key (HeardOrder), the job, the outcome (data/tech.json luck), the share lost where it is ice, whose ice (-1: none), and
/// whether it went wrong and has to be done again. It waits in the save till it is read.</summary>
public sealed record LabNewsSnap(string Key, string Job, string Id, double Lost, int Deposit, bool Again);

/// <summary>What a kind of wind turbine makes here in clear air and at the peak of a storm (W at the hour the wind blows hardest and twelve hours later, Wh over a whole sol).</summary>
public sealed record WindSnap(double PeakHour, double NightW, double DayW, double SolWh, double StormNightW, double StormDayW, double StormSolWh);

public sealed record SelfRunSnap(string Job, string Label, double Share, double LeftSols);

/// <summary>Why the lab's job ran short last tick: it ran, nobody at the bench, the bench short of power, the water held at its floor, somebody still out for the sample.</summary>
public enum LabHeld : byte { Ran, NoCrew, Power, Water, Fetch }

/// <summary>The tech map and the science lab.</summary>
public sealed class TechSnap
{
    public required IReadOnlyList<TechNodeSnap> Nodes { get; init; }
    /// <summary>Every build menu kind that cannot be placed yet, by kind.</summary>
    public required IReadOnlyDictionary<string, KindLockSnap> Locks { get; init; }
    public required IReadOnlyList<ExperimentSnap> Experiments { get; init; }
    public LabJobSnap? Job { get; init; }
    /// <summary>The experiments that run by themselves now, no hands.</summary>
    public IReadOnlyList<SelfRunSnap> Selfs { get; init; } = Array.Empty<SelfRunSnap>();
    /// <summary>How the lab's jobs turned out in this colony, as far as it knows.</summary>
    public IReadOnlyList<LuckSnap> Luck { get; init; } = Array.Empty<LuckSnap>();
    /// <summary>Results that wait to be read, the oldest first.</summary>
    public IReadOnlyList<LabNewsSnap> News { get; init; } = Array.Empty<LabNewsSnap>();
    public int Samples { get; init; }
    /// <summary>Samples aboard vehicles, handed in when they are back on a pad.</summary>
    public int SamplesAboard { get; init; }
    public int SamplesUsed { get; init; }
    public double Points { get; init; }
    public double PointsToMs { get; init; }
    /// <summary>Science labs standing.</summary>
    public int Labs { get; init; }
    /// <summary>The clean water an experiment may not take the tanks under, and the clean water now (kg).</summary>
    public double FloorKg { get; init; }
    public double CleanWaterKg { get; init; }
    /// <summary>The lab's last word, coded ("done:node:steel", "refused:exp:E-3:Floor", "started:...", "cancelled:...", "freed:...": the job a save came with is gone from the map).</summary>
    public string Note { get; init; } = "";
    /// <summary>The kinds of building whose life support check-up is done, in that order (data/steps.json stops).</summary>
    public IReadOnlyList<string> Checked { get; init; } = Array.Empty<string>();
    /// <summary>The build menu's tiers that are open (Data TierDef.Key).</summary>
    public IReadOnlySet<string> OpenTiers { get; init; } = new HashSet<string>();
    /// <summary>The scenario opened every node (the dev colonies).</summary>
    public bool AllOpen { get; init; }

    public TechNodeSnap? Node(string id) { foreach (var n in Nodes) if (n.Id == id) return n; return null; }
}
