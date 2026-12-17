using MarsColony.Data;
using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>
/// The player's word to one colonist (Plan's CrewOrder and RestOrder) and each colonist's work priorities (Plan's PriorityOrder).
/// An order is taken at the colonist's next think, at once (a walk is cut where they stand; a load in hand is delivered first).
/// It is one job, then their own day again. It moves only the colonist: what the job gets (kit, power, spares) is still the
/// solver's grant in the job's own band. The priorities pick which work a colonist takes first; the band still orders it within.
/// </summary>
public sealed partial class Colony
{
    const byte JobGo = 8, JobRest = 9;
    const byte OrderNone = 0, OrderDo = 1, OrderRest = 2;

    // ---- state (copied by Clone)
    int[] _cOrder = Array.Empty<int>();        // the building the player sent them to, waiting for their next think, -1 none
    byte[] _cOrderKind = Array.Empty<byte>();  // OrderNone, OrderDo, OrderRest
    int[] _cByYou = Array.Empty<int>();        // the building of the job the player gave them, -1 while it is their own pick
    double[] _cRestTill = Array.Empty<double>();

    // ---- from the plan (rebuilt when it changes): per colonist and kind of work, its level (WorkKind.Never..Last)
    [NotSaved] byte[] _cPrio = Array.Empty<byte>();
    [NotSaved] bool[] _cPrioPlain = Array.Empty<bool>(); // every level normal: one pass, as before priorities
    [NotSaved] int _prioVersion = -1;
    [NotSaved] double _restS, _stintS;

    void InitOrders(CrewDef crew)
    {
        int n = _alive.Length;
        _cOrder = Enumerable.Repeat(-1, n).ToArray(); _cOrderKind = new byte[n];
        _cByYou = Enumerable.Repeat(-1, n).ToArray(); _cRestTill = new double[n];
        OrderNumbers(crew);
    }

    void OrderNumbers(CrewDef crew) { _restS = crew.Need("rest_order_h") * 3600; _stintS = crew.Need("order_stint_h") * 3600; _prioVersion = -1; }

    void CopyOrders(Colony o)
    {
        _cOrder = (int[])o._cOrder.Clone(); _cOrderKind = (byte[])o._cOrderKind.Clone();
        _cByYou = (int[])o._cByYou.Clone(); _cRestTill = (double[])o._cRestTill.Clone();
        _restS = o._restS; _stintS = o._stintS; _prioVersion = -1;
    }

    void GrowOrders(int k, double t)
    {
        _cOrder = Grow(_cOrder, k, -1); _cOrderKind = Grow(_cOrderKind, k, OrderNone);
        _cByYou = Grow(_cByYou, k, -1); _cRestTill = Grow(_cRestTill, k, 0.0);
        _cMeal = Grow(_cMeal, k, 0);
        for (int i = _cMeal.Length - k; i < _cMeal.Length; i++) _cMeal[i] = LastMealBefore(i, t); // a landing crew eats from their next meal on
        _prioVersion = -1;
    }

    /// <summary>Inputs phase: a crew order waits on the colonist; they think this tick.</summary>
    void CrewOrderTaken(Order o)
    {
        var m = M;
        int i; int b = -1; byte kind;
        if (o is CrewOrder co) { i = co.Colonist; b = Array.IndexOf(m.BId, co.BuildingId); kind = OrderDo; if (b < 0) return; }
        else if (o is RestOrder ro) { i = ro.Colonist; kind = OrderRest; }
        else return;
        if (i < 0 || i >= _alive.Length || !_alive[i]) return;
        _cOrder[i] = b; _cOrderKind[i] = kind;
        _cNext[i] = Math.Min(_cNext[i], _time);
    }

    /// <summary>The plan's priorities as a flat array, when the plan changed or the crew grew.</summary>
    void PrioritiesFromPlan()
    {
        int n = _alive.Length, W = WorkKind.Names.Length;
        if (Plan.Version == _prioVersion && _cPrio.Length == n * W) return;
        _prioVersion = Plan.Version;
        _cPrio = new byte[n * W]; _cPrioPlain = new bool[n];
        bool any = Plan.AnyPriority;
        for (int i = 0; i < n; i++)
        {
            bool plain = true;
            for (int w = 0; w < W; w++)
            {
                int v = any ? Plan.PriorityOf(i, WorkKind.Names[w]) : WorkKind.Normal;
                _cPrio[i * W + w] = (byte)v;
                plain &= v == WorkKind.Normal;
            }
            _cPrioPlain[i] = plain;
        }
    }

    /// <summary>Which kinds of work colonist i takes at this level (a bit per Work index).</summary>
    int WorkMask(int i, int level)
    {
        int W = WorkKind.Names.Length, mask = 0;
        for (int w = 0; w < W; w++) if (_cPrio[i * W + w] == level) mask |= 1 << w;
        return mask;
    }

    bool Does(int i, int work) => _cPrio.Length == 0 || _cPrio[i * WorkKind.Names.Length + work] != WorkKind.Never;

    /// <summary>The colony's work for colonist i: their first level, then normal, then last; within a level, as before (band, then age).</summary>
    (byte Job, int For) PickJobByPriority(int i, int ownO)
    {
        const int all = (1 << 5) - 1;
        if (_cPrioPlain.Length == 0 || _cPrioPlain[i]) return PickJob(i, ownO, all);
        for (int level = WorkKind.First; level <= WorkKind.Last; level++)
        {
            int mask = WorkMask(i, level);
            if (mask == 0) continue;
            var pick = PickJob(i, ownO, mask);
            if (pick.Job != JobNone) return pick;
        }
        return (JobNone, -1);
    }

    /// <summary>The order waiting on colonist i, taken now: what they were on is put down, the job at the building is theirs.</summary>
    void TakeOrder(int i, double t)
    {
        var m = M;
        int home = m.SiteHome[_home[i]];
        byte kind = _cOrderKind[i];
        int b = _cOrder[i];
        _cOrderKind[i] = OrderNone; _cOrder[i] = -1;
        // put down the job they were on (nothing is in their hands here: a load is delivered before an order is taken)
        if (_cTask[i] >= 0) DropTask(i);
        else if (_cJob[i] == JobOperate && _cFor[i] >= 0) _oCrew[m.BOperate[_cFor[i]]]--;
        _cJob[i] = JobNone; _cFor[i] = -1; _cMat[i] = -1;
        _cPick[i] = -1;
        _cStay[i] = double.PositiveInfinity; // set on arrival
        if (kind == OrderRest)
        {
            _cJob[i] = JobRest; _cFor[i] = home; _cByYou[i] = home;
            _cRestTill[i] = t + _restS;
            _cGoal[i] = home;
            _cPick[i] = (int)(Next01() * IndoorSpots);
            return;
        }
        var (job, f) = JobAt(i, b);
        _cJob[i] = job; _cFor[i] = f; _cByYou[i] = f;
    }

    /// <summary>The one job at building b for colonist i: build its site, carry a load for it (or, at the pad or a store, for the oldest
    /// site that wants one from there), run its plant, fit its spares, tend it; none: just go there and look (JobGo).</summary>
    (byte Job, int For) JobAt(int i, int b)
    {
        var m = M;
        int w = m.BWork[b];
        if (w >= 0)
        {
            if (CanProgress(w)) { _wBuilders[w]++; return (JobBuild, b); }
            if (!m.WDown[w] && HaulPick(w, -1) is var q and >= 0) { _mHaulers[q]++; _cMat[i] = q; return (JobHaul, b); }
        }
        // a source of site materials (the cargo pad's kits, a store): the oldest site that wants a load from it
        for (int ww = 0; ww < m.WorkCount; ww++)
        {
            if (m.WDown[ww]) continue;
            int q = HaulPick(ww, b);
            if (q < 0) continue;
            _mHaulers[q]++; _cMat[i] = q;
            return (JobHaul, m.WBuilding[ww]);
        }
        int o = m.BOperate[b];
        if (o >= 0 && PlantReady(o)) { _oCrew[o]++; return (JobOperate, b); }
        // a worn part or a dusty panel here: fit spares (fetching them first) or clean
        int site = m.BSite[b];
        for (int k = m.SiteJobStart[site]; k < m.SiteJobStart[site + 1]; k++)
        {
            int j = m.SiteJobList[k];
            if (m.JBuilding[j] != b || !JobOpen(j)) continue;
            bool fetch = SparesShort(j) > KitEps;
            if (fetch && (m.SiteSparesPad[site] < 0 || NetLevelNow(m.SiteNet[site, m.ResSpares]) <= KitEps)) continue;
            _jCrew[j]++; _cTask[i] = j;
            return (fetch ? JobSpares : JobRepair, b);
        }
        if (m.BTend[b] >= 0) return (JobTend, b);
        return (JobGo, b);
    }

    /// <summary>A load for site work w that its source has and its store has room for (the material furthest behind), only from source
    /// building `from` if given; -1 if none.</summary>
    int HaulPick(int w, int from)
    {
        var m = M;
        int pick = -1; double pickFrac = double.MaxValue;
        for (int q = m.WMatStart[w]; q < m.WMatEnd[w]; q++)
        {
            if (m.MSource[q] < 0 || (from >= 0 && m.MSource[q] != from) || (m.MIsKit[q] && !_mKitOk[q])) continue;
            double crate = m.MCrate[q], going = (_mHaulers[q] + _mWaiting[q]) * crate;
            double load = Math.Min(crate, MatRoom(q) - going);
            if (load <= KitEps || NetLevelNow(m.MNet[q]) < going + load - KitEps) continue;
            double frac = (_mHave[q] + _mInflight[q] + going) / m.MCap[q];
            if (frac < pickFrac) { pick = q; pickFrac = frac; }
        }
        return pick;
    }

    /// <summary>When a stay starts on arrival: a meal, an ordered rest, an ordered stint at a plant, a chore.</summary>
    double StayFrom(int i, double t) => _cJob[i] switch
    {
        JobEat => t + _mealS,
        JobRest => Math.Max(t, _cRestTill[i]),
        JobOperate => t + _stintS,
        _ => t + _choreS * (0.5 + Next01()),
    };
}
