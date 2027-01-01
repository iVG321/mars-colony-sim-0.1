using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The tech map and the science lab (data/tech.json, journal docs/journal/tech-map.md; ported from the old game's tech map, rules only).
/// - A kind on a tier (tech.json tiers) can be placed once its tier is open: something of the tier below stands and has made something. An opened tier
///   stays open (kept in _tMade beside the nodes made here, so the save needs nothing new), and a standing building of a tier opens it too.
/// - A node is open when a tier of one of its kinds is (a node with no kind on a tier: when its parents are all lit), lit when it is open and one of its kinds (or a lit_by kind) stands. Worked out again only
///   when the layout or the research changes (a key compared on read), never per tick per node, never per colonist.
/// - A kind is placed (and its kit put on a manifest) only while its node is open; a kind built from Mars-made material also needs the node
///   researched. The first such kind that stands marks the node made on Mars.
/// - The lab runs one job for the colony: a node's research (bench time, samples used up at the start) or an experiment (bench time, clean
///   water through the wet bench and the fume hood, points and Mission Support once its result is home, Comms.cs). Nothing here cuts: the job
///   sets how hard the lab's converters want to run, the solver fills them in the research band (under the water's research floor), and the
///   job moves as far as the bench ran.
/// </summary>
public sealed partial class Colony
{
    internal const byte HeldIdle = 10, HeldWaits = 11;
    /// <summary>How often the closed tiers are looked at (ticks): a building starts, it does not matter to the minute when its tier hears of it.</summary>
    const int TierLookTicks = 10;

    // ---- state (saved, copied by Clone)
    bool _techAll;                                   // the scenario opened every node (the dev colonies)
    string[] _tDone = Array.Empty<string>();         // nodes researched, in the order they finished
    string[] _tMade = Array.Empty<string>();         // nodes made on Mars
    string[] _xDone = Array.Empty<string>();         // experiments that paid
    string _labJob = "";                             // "node:<id>", "exp:<id>" or "" (none)
    double _labDoneS, _labDrawnKg, _labBurnedKg;     // the job's bench seconds done, its water back to the dirty tank and burned so far
    double _labRate;                                 // bench seconds a second, last tick (the time left reads it)
    byte _labHeld;                                   // why it ran short last tick: LabHeld (0 ran, 1 nobody at the bench, 2 power, 3 water at its floor)
    int _samples, _samplesUsed;
    double _points;                                  // points experiments paid so far
    bool[] _hintDone = Array.Empty<bool>(); // per orbital hint: its survey stop's sample is taken
    int[] _vSamples = Array.Empty<int>();            // per vehicle: samples aboard, handed in at a pad
    string _labNote = "";                            // the lab's last word (a job done, refused, cancelled)
    double _labNoteSol = -1;

    // ---- derived from the layout and the research (rebuilt on read when they change)
    [NotSaved] bool[] _tLit = Array.Empty<bool>(), _tOpen = Array.Empty<bool>(), _tRes = Array.Empty<bool>(), _tMadeB = Array.Empty<bool>();
    [NotSaved] readonly HashSet<string> _tStanding = new(StringComparer.Ordinal);
    [NotSaved] (int Layout, int Done, int Made) _tKey = (-1, -1, -1);
    [NotSaved] TechSnap? _techSnap;
    [NotSaved] (int Layout, int Done, int Made, string Job, int Samples, int XDone, int Needs) _techSnapKey;

    TechDef Tk => M.Data.Tech;

    void InitTech(bool all)
    {
        _techAll = all;
        _samples = Tk.SamplesStart;
        if (all) _tDone = Tk.Nodes.Where(n => n.Research != null).Select(n => n.Id).ToArray();
        else if (M.Data.OldDiggers) TechFromBefore(true);   // a start on the old rules knows them from the first day, as its saves do
    }

    void CopyTech(Colony o)
    {
        _techAll = o._techAll;
        _tDone = o._tDone; _tMade = o._tMade; _xDone = o._xDone;   // replaced whole on a change, never written in place
        _labJob = o._labJob; _labDoneS = o._labDoneS; _labDrawnKg = o._labDrawnKg; _labBurnedKg = o._labBurnedKg; _labRate = o._labRate; _labHeld = o._labHeld;
        _samples = o._samples; _samplesUsed = o._samplesUsed; _points = o._points;
        _vSamples = (int[])o._vSamples.Clone(); _hintDone = (bool[])o._hintDone.Clone();
        _labNote = o._labNote; _labNoteSol = o._labNoteSol;
    }

    // =============================================================================================
    // the map: open, lit, researched
    // =============================================================================================

    void TechRefresh()
    {
        var key = (_layoutVersion, _tDone.Length, _tMade.Length);
        if (key == _tKey && _tLit.Length == Tk.Nodes.Count) return;
        _tKey = key;
        var nodes = Tk.Nodes;
        int n = nodes.Count;
        if (_tLit.Length != n) { _tLit = new bool[n]; _tOpen = new bool[n]; _tRes = new bool[n]; _tMadeB = new bool[n]; }
        _tStanding.Clear();
        // a step up counts as what it was built over: an upgraded base still lights what the base lit
        for (int i = 0; i < _lKind.Length; i++)
            if (_lState[i] == LayoutEntry.Standing)
                for (string? k = _lKind[i]; k != null && _tStanding.Add(k);) k = M.Data.Buildings.TryGetValue(k, out var d) ? d.Upgrades : null;
        foreach (var u in FittedNow()) _tStanding.Add(u.JobKind(u.Fits[0]));   // an upgrade fitted anywhere lights its node
        Array.Clear(_tRes); Array.Clear(_tMadeB);
        foreach (var id in _tDone) if (Tk.Index.TryGetValue(id, out int k)) _tRes[k] = true;
        foreach (var id in _tMade) if (Tk.Index.TryGetValue(id, out int k)) _tMadeB[k] = true;
        for (int i = 0; i < n; i++)   // parents come first in the data's order
        {
            var node = nodes[i];
            bool open = true, tiered = false, reached = false;
            foreach (var k in node.Kinds) if (Tk.TierOf(k) is { } kt) { tiered = true; reached |= TierOpen(kt); }
            foreach (var p in node.Parents)
            {
                int pi = Tk.Index[p];
                if (!_tLit[pi]) open = false;
            }
            _tOpen[i] = (tiered ? reached : open) || _techAll;
            bool stands = false;
            foreach (var k in node.Kinds) if (_tStanding.Contains(k)) { stands = true; break; }
            if (!stands) foreach (var k in node.LitBy) if (_tStanding.Contains(k)) { stands = true; break; }
            _tLit[i] = _tOpen[i] && stands;
        }
    }

    /// <summary>The tier is open: it always was, it opened once, or a building of it (or of one above) stands. Read while _tStanding is fresh.</summary>
    bool TierOpen(TierDef t)
    {
        if (t.Tier == 1 || _techAll || Array.IndexOf(_tMade, t.Key) >= 0) return true;
        foreach (var o in Tk.Tiers) if (o.Group == t.Group && o.Tier >= t.Tier) foreach (var k in o.Kinds) if (_tStanding.Contains(k)) return true;
        return false;
    }

    /// <summary>Has something of this been made here since the landing ("parts|spares": either).</summary>
    bool WasMade(string res) { foreach (var r in res.Split('|')) if (Array.IndexOf(M.ResId, r) is var i and >= 0 && i < _made.Length && _made[i] > KitEps) return true; return false; }

    /// <summary>A standing building of one of these kinds runs right now.</summary>
    bool Runs(IReadOnlyList<string> kinds)
    {
        var m = M;
        for (int c = 0; c < Math.Min(m.ConvCount, _r.ConvRun.Length); c++) if (_r.ConvRun[c] > 0 && kinds.Contains(m.BKind[m.CBuilding[c]]) && m.BState[m.CBuilding[c]] == LayoutEntry.Standing) return true;
        for (int g = 0; g < Math.Min(m.GBuilding.Length, _genWBy.Length); g++) if (_genWBy[g] > 0 && kinds.Contains(m.BKind[m.GBuilding[g]]) && m.BState[m.GBuilding[g]] == LayoutEntry.Standing) return true;
        return false;
    }

    /// <summary>Opens every tier whose time has come. A few looks every TierLookTicks, hardly any once all are open.</summary>
    void TiersOpen()
    {
        if (!Tk.On || _techAll) return;
        TechRefresh();
        foreach (var t in Tk.Tiers)
        {
            if (TierOpen(t)) continue;
            bool due = _time / M.SolS >= t.BySol;
            if (!due) due = (t.From.Count == 0 || t.From.Any(_tStanding.Contains)) && t.Made.All(WasMade) && (!t.Ran || Runs(t.From));
            if (due) _tMade = _tMade.Append(t.Key).ToArray();
        }
        TechRefresh();
    }

    /// <summary>What a kind's tier, or the kind itself, still waits for; null: nothing.</summary>
    KindLockSnap? TierLock(string kind, string node)
    {
        KindLockSnap Held(int tier, string group, IReadOnlyList<string> from, IReadOnlyList<string> made)
            => new(kind, node, false, Array.Empty<string>()) { Group = group, Tier = tier, Wants = from.Any(_tStanding.Contains) ? Array.Empty<string>() : from.ToArray(), Makes = made.Where(r => !WasMade(r)).ToArray() };
        var t = Tk.TierOf(kind);
        if (t != null && !TierOpen(t)) return Held(t.Tier, t.Group, t.From, t.Made);
        if (Tk.KindNeeds.TryGetValue(kind, out var n) && !_tStanding.Contains(kind) && Held(0, t?.Group ?? "", n.From, n.Made) is var own && own.Wants.Length + own.Makes.Length > 0) return own;
        if (n?.Research is { } rn && !_tStanding.Contains(kind) && Tk.Index.TryGetValue(rn, out int rk) && !_tRes[rk]) return new KindLockSnap(kind, rn, true, Array.Empty<string>()) { Kit = true };
        return null;
    }

    /// <summary>Why a kind cannot be placed (or its kit ordered) yet, or null when it can. Research counts for placing a
    /// Mars-made kind; an Earth kit waits for it only on a node whose research says for_kits (then placing and ordering both).</summary>
    KindLockSnap? KindLock(string kind, bool placing = true)
    {
        if (!Tk.On || _techAll) return null;
        int at = Tk.NodeOf(kind);
        TechRefresh();
        if (TierLock(kind, at < 0 ? "" : Tk.Nodes[at].Id) is { } held) return held;
        if (at < 0) return null;
        var node = Tk.Nodes[at];
        if (M.Data.Buildings.TryGetValue(kind, out var mark) && mark.Marked) return null;   // nothing to research about a spot on the ground
        if (!_tOpen[at])
        {
            var dark = node.Parents.Where(p => !_tLit[Tk.Index[p]]).ToArray();
            return new KindLockSnap(kind, node.Id, false, dark);
        }
        if (!_tRes[at] && M.Data.Buildings.TryGetValue(kind, out var def) && Tk.KitNeedsResearch(def) is var kit && (kit || placing && Tk.MadeOnMars(def)))
            return new KindLockSnap(kind, node.Id, true, Array.Empty<string>()) { Kit = kit };
        return null;
    }

    /// <summary>A site that stands: built from Mars-made material, it marks its node made on Mars (the box from Earth flipped).</summary>
    void TechBuilt(string kind)
    {
        if (!Tk.On || !M.Data.Buildings.TryGetValue(kind, out var def) || !Tk.MadeOnMars(def)) return;
        int at = Tk.NodeOf(kind);
        if (at < 0 || _tMade.Contains(Tk.Nodes[at].Id)) return;
        _tMade = _tMade.Append(Tk.Nodes[at].Id).ToArray();
    }

    // =============================================================================================
    // the lab's job
    // =============================================================================================

    ExperimentDef? Exp(string id) => Tk.Experiments.FirstOrDefault(e => e.Id == id) is { } e ? AsDrawn(e) : null;

    /// <summary>The clean water an experiment may not take the tanks under: floor_sols of the living crew's drinking, or what the spine keeps
    /// from research for everybody here if that is more (the wet bench cannot draw under it, so a job started there would only wait).</summary>
    double LabFloorKg
    {
        get
        {
            var m = M;
            double crew = Tk.FloorSols * AliveCount * m.CrewWater * m.SolS, spine = 0;
            int r = Array.IndexOf(m.ResId, "water_clean"), band = m.Spine.BandIndex("research");
            if (r >= 0)
                for (int n = 0; n < m.NetCount; n++)
                    if (m.NetRes[n] == r && m.NetFinite[n]) spine += KeptForCrewKg(n, band);
            return Math.Max(crew, spine);
        }
    }

    double CleanWaterKg()
    {
        var m = M; double sum = 0;
        int r = Array.IndexOf(m.ResId, "water_clean");
        if (r < 0) return 0;
        for (int n = 0; n < m.NetCount; n++) if (m.NetRes[n] == r && m.NetFinite[n] && m.NetOwner[n] < 0) sum += NetLevelNow(n);
        return sum;
    }

    bool RequirementStands(string q)
    {
        if (Tk.Index.TryGetValue(q, out int k)) { foreach (var kind in Tk.Nodes[k].Kinds) if (_tStanding.Contains(kind)) return true; return false; }
        return _tStanding.Contains(q);
    }

    /// <summary>Whether a node has a kind that waits for its research (Mars-made, or an Earth kit it opens): all its research changes.</summary>
    bool ResearchGains(TechNodeDef n) { if (n.Id is "steel" or "cells" or "suits" || Tk.Tree.Any(x => x.After.Contains("node:" + n.Id))) return true; foreach (var kn in Tk.KindNeeds.Values) if (kn.Research == n.Id) return true; foreach (var kind in n.Kinds) if (Tk.NeedsResearch(M.Data.Buildings[kind])) return true; return false; }

    /// <summary>Why a lab job cannot start now, or LabWhy.Ok.</summary>
    LabWhy StartWhy(string job, out string[] missing)
    {
        missing = Array.Empty<string>();
        TechRefresh();
        // the tree: what comes before it has to be known (what an old save has done already stays done)
        bool early = false;
        if (!_techAll && Tk.StepOf.TryGetValue(job, out var step))
            foreach (var a in step.After) if (!Known(a)) { early = true; missing = step.After.Where(x => !Known(x)).ToArray(); break; }
        if (job.StartsWith("node:", StringComparison.Ordinal))
        {
            if (!Tk.Index.TryGetValue(job[5..], out int k)) return LabWhy.Unknown;
            var n = Tk.Nodes[k];
            if (n.Future) return LabWhy.Future;
            if (n.Research is not { } r) return LabWhy.NothingToResearch;
            if (_tRes[k]) return LabWhy.Done;
            if (!ResearchGains(n)) return LabWhy.NoGain;   // research only matters for Mars-made kinds: never spend samples on a label
            if (_labJob == job) return LabWhy.Running;
            if (early) return LabWhy.Locked;
            if (M.LabBench.Length == 0) return LabWhy.NoLab;
            if (_labJob.Length > 0) return LabWhy.Busy;
            if (_samples < r.Samples) return LabWhy.Samples;
            return LabWhy.Ok;
        }
        if (job.StartsWith("exp:", StringComparison.Ordinal))
        {
            if (Exp(job[4..]) is not { } e) return LabWhy.Unknown;
            if (e.Hidden) return LabWhy.Hidden;
            if (_xDone.Contains(e.Id)) return LabWhy.Done;
            if (_rsWhat.Contains(e.Id)) return LabWhy.Sending;   // one of a kind in the queue at a time
            if (_labJob == job || Selfs().Exists(x => x.Id == e.Id)) return LabWhy.Running;
            if (early) return LabWhy.Locked;
            missing = e.Requires.Where(q => !RequirementStands(q)).ToArray();
            if (missing.Length > 0) return LabWhy.Missing;
            if (M.LabBench.Length == 0) return LabWhy.NoLab;
            if (e.Sols > 0 && Selfs().Count + (_labJob.StartsWith("exp:", StringComparison.Ordinal) && Exp(_labJob[4..]) is { Sols: > 0 } ? 1 : 0) >= Tk.SelfMost) return LabWhy.Full;
            if (_labJob.Length > 0 && e.LabS > 0) return LabWhy.Busy;
            if (e.Core && CoreAsksLab) return LabWhy.Core;   // it starts by itself when the core is in
            if (_samples < e.Samples) return LabWhy.Samples;
            if (e.WaterKg > 0 && CleanWaterKg() - e.WaterKg < LabFloorKg) return LabWhy.Floor;
            return LabWhy.Ok;
        }
        return LabWhy.Unknown;
    }

    /// <summary>The lab has done this job (one that can be done again: once at least).</summary>
    bool Known(string job) => job.StartsWith("node:", StringComparison.Ordinal) ? Array.IndexOf(_tDone, job[5..]) >= 0
        : job.StartsWith("exp:", StringComparison.Ordinal) && (Array.IndexOf(_xDone, job[4..]) >= 0 || Array.IndexOf(_tMade, OnceMark + job[4..]) >= 0);

    /// <summary>An experiment that can be done again was done (kept in _tMade beside the core marks, so the save needs nothing new).</summary>
    const string OnceMark = "once:";

    string JobLabel(string job) => job.StartsWith("node:", StringComparison.Ordinal) && Tk.Index.TryGetValue(job[5..], out int k) ? Tk.Nodes[k].Research?.Name ?? Tk.Nodes[k].Label
        : job.StartsWith("exp:", StringComparison.Ordinal) && Exp(job[4..]) is { } e ? e.Label : job;

    double JobNeedS(string job) => job.StartsWith("node:", StringComparison.Ordinal) && GoneWrong(job) && _luck.TryGetValue(job, out var o) ? o.Def.MoreS : job.StartsWith("node:", StringComparison.Ordinal) && Tk.Index.TryGetValue(job[5..], out int k) ? Tk.Nodes[k].Research?.LabS ?? 0
        : job.StartsWith("exp:", StringComparison.Ordinal) && Exp(job[4..]) is { } e ? e.LabS : 0;

    /// <summary>A colony from before the short experiments (1 Jan): what it had found out already counts for the small steps that now come first, and nothing it could build is taken away.</summary>
    void TechFromBefore(bool old)
    {
        void Knows(string id) { if (Tk.Index.ContainsKey(id) && Array.IndexOf(_tDone, id) < 0) _tDone = [.. _tDone, id]; }
        if (Array.IndexOf(_tDone, "steel") >= 0) Knows("heat");
        if (Array.IndexOf(_tDone, "safe") >= 0 || Array.IndexOf(_tDone, "plastic") >= 0) Knows("bottle");
        if (old) { Knows("brick"); Knows("glass"); }
    }

    /// <summary>After a load: a job the map no longer has (a box whose research was taken out, 12-23) would hold the lab for good. It is let go, and the lab says so.</summary>
    void FreeGoneJob()
    {
        if (_labJob.Length == 0 || JobNeedS(_labJob) > 0) return;
        SetLabNote($"freed:{_labJob}");
        _labJob = ""; _labDoneS = _labDrawnKg = _labBurnedKg = _labRate = 0;
    }

    void SetLabNote(string text) { _labNote = text; _labNoteSol = _time / M.SolS; }

    /// <summary>The inputs phase: a lab order. Empty job: cancel the running one (its samples stay spent, its water stays used).</summary>
    void LabOrderTaken(LabOrder o)
    {
        if (o.Job.Length == 0)
        {
            if (_labJob.Length == 0) return;
            SetLabNote($"cancelled:{_labJob}");
            _labJob = ""; _labDoneS = _labDrawnKg = _labBurnedKg = 0;
            return;
        }
        var why = StartWhy(o.Job, out _);
        if (why != LabWhy.Ok) { SetLabNote($"refused:{o.Job}:{why}"); return; }
        if (o.Job.StartsWith("node:", StringComparison.Ordinal))
        {
            int need = Tk.Nodes[Tk.Index[o.Job[5..]]].Research!.Samples;
            _samples -= need; _samplesUsed += need;
        }
        else if (Exp(o.Job[4..]) is { Sols: > 0, LabS: <= 0 } self) { SelfStart(self); SetLabNote($"started:{o.Job}"); return; }   // nobody has to sit by it: the bench stays free
        else if (Exp(o.Job[4..]) is { Samples: > 0 } x) { _samples -= x.Samples; _samplesUsed += x.Samples; }
        _labJob = o.Job; _labDoneS = _labDrawnKg = _labBurnedKg = 0;
        SetLabNote($"started:{o.Job}");
        if (o.Who >= 0) FetchSend(o.Who);
    }

    /// <summary>The pose: how hard a lab converter wants to run for the job (the term that holds it, or 1 for none). The bench runs while a
    /// job runs; the wet bench and the fume hood at the experiment's own water rate for the crew at the bench, until its water is drawn.</summary>
    double LabWant(int c, out byte held)
    {
        held = HeldIdle;
        var m = M;
        if (_labJob.Length == 0 || FetchWaits() != null) return 0;
        if (m.CLab[c] == 1) { held = HeldNone; return 1; }
        if (!_labJob.StartsWith("exp:", StringComparison.Ordinal) || Exp(_labJob[4..]) is not { } e || e.WaterKg <= 0 || e.LabS <= 0) return 0;
        int l = m.CLab[c] == 2 ? Array.IndexOf(m.LabDraw, c) : Array.IndexOf(m.LabBurn, c);
        if (l < 0) return 0;
        double crew = LabCrewShare(l);
        if (crew <= 0) { held = HeldCrew; return 0; }
        double kg = m.CLab[c] == 2 ? e.WaterKg - e.LostKg : e.LostKg;
        double left = kg - (m.CLab[c] == 2 ? _labDrawnKg : _labBurnedKg);
        double rate = m.CInRate[m.CInStart[c]];   // its water in, kg/s at full run
        if (kg <= 0 || left <= 1e-12 || rate <= 0) return 0;
        double want = crew * kg / e.LabS * m.LabSeats[l] / rate;
        held = HeldNone;
        return Math.Min(want, left / (rate * m.Dt));
    }

    /// <summary>Who sits at a lab bench now, or -1.</summary>
    int AtBench() { foreach (int cb in M.LabBench) if (AtJob(JobOperate, M.CBuilding[cb]) is var i and >= 0) return i; return -1; }

    /// <summary>The share of lab l's bench seats with a colonist at them this tick, by how fast they work.</summary>
    double LabCrewShare(int l)
    {
        var m = M;
        int b = m.CBuilding[m.LabBench[l]], o = m.BOperate[b];
        return o < 0 ? 1 : SeatShare(o);
    }

    /// <summary>The apply phase, after the converters ran: the job moves as far as the benches ran (power, crew, wear) and the water let it.</summary>
    void LabApply(double dt)
    {
        var m = M;
        _labRate = 0; _labHeld = 0;
        if (_labJob.Length == 0 || m.LabBench.Length == 0) return;
        if (FetchWaits() != null) { _labHeld = (byte)LabHeld.Fetch; return; }
        double doneS = 0;
        byte held = 1;
        for (int l = 0; l < m.LabBench.Length; l++)
        {
            int cb = m.LabBench[l];
            double crew = LabCrewShare(l);
            if (crew <= 0) continue;
            double share = Math.Min(1, _r.ConvRun[cb] / crew);
            byte why = share < 1 - 1e-6 ? (byte)2 : (byte)0;
            foreach (int cw in new[] { m.LabDraw[l], m.LabBurn[l] })
            {
                if (cw < 0) continue;
                double ran = _r.ConvRun[cw] * m.CInRate[m.CInStart[cw]] * dt;
                if (m.CLab[cw] == 2) _labDrawnKg += ran; else _labBurnedKg += ran;
                double want = _p.ConvWant[cw];
                if (want > 1e-12 && _r.ConvRun[cw] / want < share - 1e-6) { share = _r.ConvRun[cw] / want; why = 3; }
            }
            held = Math.Min(held, why);
            doneS += crew * m.LabSeats[l] * share * dt;
        }
        _labDoneS += doneS;
        _labRate = doneS / dt;
        _labHeld = held;
        double need = JobNeedS(_labJob);
        if (need <= 0 || _labDoneS < need) return;
        string job = _labJob;
        if (!(job.StartsWith("exp:", StringComparison.Ordinal) && Exp(job[4..]) is { Sols: > 0 }) && GoesAgain(job)) { _labDoneS = _labDrawnKg = _labBurnedKg = 0; return; }   // whoever sits there goes on with it
        _labJob = ""; _labDoneS = _labDrawnKg = _labBurnedKg = 0; _labRate = 0;
        if (job.StartsWith("node:", StringComparison.Ordinal)) { _tDone = _tDone.Append(job[5..]).ToArray(); TechFromBefore(false); NoteBy(LogKind.Researched, Tk.Index.TryGetValue(job[5..], out int at) ? Tk.Nodes[at].Label : job[5..], AtBench()); }
        else if (Exp(job[4..]) is { Sols: > 0 } self) SelfStart(self);
        else if (Exp(job[4..]) is { } e)
        {
            if (!e.Repeat) _xDone = _xDone.Append(e.Id).ToArray();
            else if (!Known(job)) _tMade = _tMade.Append(OnceMark + e.Id).ToArray();
            NoteBy(LogKind.Experiment, e.Label, AtBench());
            ResultDone(e);   // it pays once it is home (Comms.cs)
            if (e.Core) CoresCleared();
        }
        if (Known(job)) News(job);
        LabTakesUp();
        SetLabNote($"done:{job}");
    }

    // =============================================================================================
    // samples
    // =============================================================================================

    /// <summary>A deposit a colonist's survey found: they bring its cores in.</summary>
    void SamplesFromSurvey() { if (Tk.On) _samples += Tk.SamplesPerSurveyFind; }

    const string CoreMark = "core:";

    const string CheckMark = "check:";

    /// <summary>Somebody the player sent has been at building b: a life support check-up is done if it is one of its stops (data/steps.json), while that list lasts
    /// (kept in _tMade like the cores).</summary>
    void Checked(int b)
    {
        WarmChecked(b);
        var steps = M.Data.Steps;
        if (!Tk.On || _time / M.SolS > steps.UntilSol) return;
        for (string? k = M.BKind[b]; k != null; k = M.Data.Buildings.TryGetValue(k, out var d) ? d.Upgrades : null)
            if (steps.CheckKinds.ContainsKey(k) && Array.IndexOf(_tMade, CheckMark + k) < 0) _tMade = _tMade.Append(CheckMark + k).ToArray();
    }

    /// <summary>What somebody sent to building b looks over there ("the water"); null: it is no stop of a check-up, or was done.</summary>
    string? CheckAt(int b)
    {
        if (Warms().Count > 0 && WarmOf(b) != null) return "the reactor";
        var steps = M.Data.Steps;
        if (!Tk.On || _time / M.SolS > steps.UntilSol) return null;
        for (string? k = M.BKind[b]; k != null; k = M.Data.Buildings.TryGetValue(k, out var d) ? d.Upgrades : null)
            if (steps.CheckKinds.TryGetValue(k, out string? what) && Array.IndexOf(_tMade, CheckMark + k) < 0) return what;
        return null;
    }

    /// <summary>Somebody sent to icy ground beside the base has stood on it as long as a survey takes: the first core from that patch comes in with them
    /// (kept in _tMade, so the save needs nothing new).</summary>
    void CoreIn(double x, double y, int who)
    {
        if (!Tk.On || Scout.NearPatchW > 0) return;   // a colony that hunts for its ice: CoreNear (Survey.cs)
        foreach (var g in _sites.Ground)
        {
            if (Math.Abs(x - g.X) > g.W / 2 || Math.Abs(y - g.Y) > g.D / 2 || Array.IndexOf(_tMade, CoreMark + g.Id) >= 0) continue;
            _tMade = _tMade.Append(CoreMark + g.Id).ToArray();
            SamplesFromSurvey();
            NoteBy(LogKind.Found, M.Data.Ground.TryGetValue(g.Kind, out var gd) ? gd.Name : g.Kind, who);
        }
    }

    /// <summary>Deposit k, found by vehicle v's radar: its samples ride aboard until it is back on a pad. They are its hint's too.</summary>
    void SamplesFromRadar(int v, int k)
    {
        if (!Tk.On || v < 0) return;
        Aboard(v, Tk.SamplesPerRadarFind);
        var hints = Scout.Hints;
        if (_hintDone.Length < hints.Count) Array.Resize(ref _hintDone, hints.Count);
        for (int h = 0; h < hints.Count; h++) if (hints[h].DepositIndex == k) _hintDone[h] = true;
    }

    /// <summary>The driver picks up rock at every orbital hint the radar has been round (hints.json survey_radar_done_share of its circle),
    /// ice or no ice, once a hint: the old game's survey stop.</summary>
    void SamplesFromStop(int v, double x, double y)
    {
        if (!Tk.On || Tk.SamplesPerSurveyStop <= 0) return;
        var sc = Scout;
        var hints = sc.Hints;
        if (_hintDone.Length < hints.Count) Array.Resize(ref _hintDone, hints.Count);
        for (int h = 0; h < hints.Count; h++)
        {
            var q = hints[h];
            if (_hintDone[h] || (q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y) > q.RadiusM * q.RadiusM) continue;
            if (sc.HintSurveyed(_fogRadar, q) < M.Data.Hints.SurveyRadarDoneShare) continue;
            _hintDone[h] = true;
            Aboard(v, Tk.SamplesPerSurveyStop);
        }
    }

    /// <summary>A load of dug ground tipped at the base brings its cores to the lab (the old game's dig trip).</summary>
    void SamplesFromDigTrip() { if (Tk.On) _samples += Tk.SamplesPerDigTrip; }

    void Aboard(int v, int n)
    {
        if (_vSamples.Length <= v) Array.Resize(ref _vSamples, VehicleCount);
        _vSamples[v] += n;
    }

    /// <summary>Vehicle v stands on a pad: the samples aboard go to the lab.</summary>
    void SamplesHandedIn(int v)
    {
        if (v < 0 || v >= _vSamples.Length || _vSamples[v] == 0) return;
        _samples += _vSamples[v]; _vSamples[v] = 0;
    }

    // =============================================================================================
    // the picture
    // =============================================================================================

    TechSnap? TechPicture()
    {
        if (!Tk.On) return null;
        TechRefresh();
        var key = (_tKey.Layout, _tKey.Done, _tKey.Made, _labJob, _samples, _xDone.Length, Tk.KindNeeds.Values.Sum(n => n.Made.Count(WasMade)));
        List<TechNodeSnap> nodes;
        Dictionary<string, KindLockSnap> locks;
        if (_techSnap != null && key == _techSnapKey) { nodes = (List<TechNodeSnap>)_techSnap.Nodes; locks = (Dictionary<string, KindLockSnap>)_techSnap.Locks; }
        else
        {
            nodes = new List<TechNodeSnap>(Tk.Nodes.Count);
            for (int i = 0; i < Tk.Nodes.Count; i++)
            {
                var n = Tk.Nodes[i];
                var stage = !_tOpen[i] ? TechStage.Locked : _tMadeB[i] ? TechStage.MadeOnMars : _tRes[i] && n.Research != null ? TechStage.Researched : _tLit[i] ? TechStage.FromEarth : TechStage.Open;
                var kinds = n.Kinds.Select(k => new TechKindSnap(k, M.Data.Buildings[k] is { Fit: not null } fit ? fit.Name + " (upgrade)" : M.Data.Buildings[k].Name, _tStanding.Contains(k), Tk.MadeOnMars(M.Data.Buildings[k]), Tk.KitNeedsResearch(M.Data.Buildings[k]))).ToArray();
                string job = "node:" + n.Id;
                var why = n.Research == null ? (n.Future ? LabWhy.Future : LabWhy.NothingToResearch) : StartWhy(job, out _);
                nodes.Add(new TechNodeSnap(n.Id, n.Label, n.Parents.ToArray(), n.Words, stage, _tLit[i], n.Future,
                    n.Research == null ? 0 : JobNeedS(job), n.Research?.Samples ?? 0, kinds, why)
                { Known = _tRes[i], ResearchName = n.Research?.Name ?? "", ResearchDoes = n.Research?.Does ?? "", DarkParents = n.Kinds.Any(k => Tk.TierOf(k) != null) ? Array.Empty<string>() : n.Parents.Where(p => !_tLit[Tk.Index[p]]).ToArray() });
            }
            locks = new Dictionary<string, KindLockSnap>(StringComparer.Ordinal);
            foreach (var def in M.Data.Buildings.Values)
                if ((def.Menu != null || def.Fit != null) && KindLock(def.Id) is { } lk) locks[def.Id] = lk;
        }
        var exps = new List<ExperimentSnap>(Tk.Experiments.Count);
        foreach (var plain in Tk.Experiments)
        {
            var e = AsDrawn(plain);
            if (e.Hidden) continue;   // old rule: hidden from the lab while its plant is not in the data
            var why = StartWhy("exp:" + e.Id, out var miss);
            exps.Add(new ExperimentSnap(e.Id, e.Label, e.LabS, e.WaterKg, e.LostKg, e.Points, why, miss) { ResultGb = e.ResultGb, Samples = e.Samples, Repeat = e.Repeat, Known = Known("exp:" + e.Id), Sols = e.Sols, FetchKg = e.FetchKg > 0 && FetchAt(e, out _) != FetchIn && !SoilIn ? e.FetchKg : 0 });
        }
        LabJobSnap? jobSnap = null;
        if (_labJob.Length > 0)
        {
            bool isNode = _labJob.StartsWith("node:", StringComparison.Ordinal);
            var e = isNode ? null : Exp(_labJob[4..]);
            jobSnap = new LabJobSnap(_labJob, JobLabel(_labJob), isNode, _labDoneS, JobNeedS(_labJob), _labRate, e?.WaterKg ?? 0, _labDrawnKg + _labBurnedKg, _labBurnedKg)
                { Held = (LabHeld)_labHeld, Fetch = FetchSnapshot() };
        }
        int aboard = 0; foreach (int s in _vSamples) aboard += s;
        var snap = new TechSnap
        {
            Nodes = nodes, Locks = locks, Experiments = exps, Job = jobSnap, Luck = LuckPicture(), News = NewsPicture(), Selfs = Selfs().Count == 0 ? Array.Empty<SelfRunSnap>() : Selfs().Select(x => Exp(x.Id) is { } e ? new SelfRunSnap("exp:" + e.Id, e.Label, Math.Clamp((_time - x.StartS) / (e.Sols * M.SolS), 0, 1), Math.Max(0, e.Sols - (_time - x.StartS) / M.SolS)) : null).OfType<SelfRunSnap>().ToArray(), Samples = _samples, SamplesAboard = aboard, SamplesUsed = _samplesUsed, Points = _points,
            Labs = M.LabBench.Length, FloorKg = LabFloorKg, CleanWaterKg = CleanWaterKg(), Note = _labNote, AllOpen = _techAll,
            PointsToMs = Tk.PointsToMs, Checked = _tMade.Where(m => m.StartsWith(CheckMark, StringComparison.Ordinal)).Select(m => m[CheckMark.Length..]).ToList(), OpenTiers = _techSnap != null && key == _techSnapKey ? _techSnap.OpenTiers : new HashSet<string>(Tk.Tiers.Where(TierOpen).Select(t => t.Key), StringComparer.Ordinal),
        };
        _techSnap = snap; _techSnapKey = key;
        return snap;
    }
}
