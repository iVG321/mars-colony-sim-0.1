using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Mars-born children (the old game's births block). Once a sol every grown-up has a small chance to be expecting, while the crew are content,
/// a bunk is free and a forecast on a copy with one more mouth in it runs out of nothing (BirthVerdictOrder: the check a crew ship's landing
/// takes, given by the host). A child is a colonist like any other in every column: they eat, drink, breathe and sleep, never work and take
/// no orders to, until they are grown. Every forecast copy bears the babies that are due in it.
/// </summary>
public sealed partial class Colony
{
    const ulong DrawBirth = 5;

    double[] _bornS = Array.Empty<double>();   // when a Mars-born colonist was born (sim s), -1 for who came from Earth
    double[] _dueS = Array.Empty<double>();    // when the baby they expect is due (sim s), 0 none
    long _birthSol = -1; int _bornN; double _birthJoyS = -1e18; bool _birthFirst;
    bool _birthAsk; double _birthVerAt = -1; bool _birthVerOk; string _birthVerWhy = "";

    void InitBirths() { _bornS = Enumerable.Repeat(-1.0, _alive.Length).ToArray(); _dueS = new double[_alive.Length]; }

    void CopyBirths(Colony o)
    {
        _bornS = (double[])o._bornS.Clone(); _dueS = (double[])o._dueS.Clone(); _birthSol = o._birthSol; _bornN = o._bornN; _birthJoyS = o._birthJoyS; _birthFirst = o._birthFirst;
        _birthVerAt = o._birthVerAt; _birthVerOk = o._birthVerOk; _birthVerWhy = o._birthVerWhy; _birthAsk = o._birthAsk;
    }

    void GrowBirths(int k) { _bornS = Grow(_bornS, k, -1.0); _dueS = Grow(_dueS, k, 0.0); }

    double ChildhoodS => M.Data.People.Num("childhood_sols") * M.SolS;

    /// <summary>Too young to work.</summary>
    bool Child(int i) => _bornS[i] >= 0 && _time < _bornS[i] + ChildhoodS;

    /// <summary>Babies due at a site within so long: their bunks are spoken for.</summary>
    int DueWithin(int site, double s)
    {
        int n = 0;
        for (int i = 0; i < _dueS.Length; i++) if (_dueS[i] > 0 && _alive[i] && _home[i] == site && _dueS[i] - _time <= s) n++;
        return n;
    }

    /// <summary>Built bunks at a site nobody has and no baby due soon needs.</summary>
    int BunksFreeOn(int site) => Math.Max(0, BunksOn(site) - _siteAlive[site] - DueWithin(site, M.Data.People.Num("birth_bunk_hold_sols") * M.SolS));

    /// <summary>A couple would have a child: the host asks a forecast copy whether the colony could keep one more.</summary>
    public bool BirthVerdictDue => _birthAsk;
    /// <summary>Everyone that check lands: the child, and every baby already on the way.</summary>
    public int BirthHeads { get { int n = 1; for (int i = 0; i < _dueS.Length; i++) if (_alive[i] && _dueS[i] > 0) n++; return n; } }

    void TakeBirthVerdict(BirthVerdictOrder v) { _birthAsk = false; _birthVerAt = _time; _birthVerOk = v.Ok; _birthVerWhy = v.Why; }

    /// <summary>Once an hour, with the moods: births that are due, children who are grown; once a sol, who is expecting from now on.</summary>
    void BirthsStep(double t, double dt)
    {
        var m = M; var p = m.Data.People;
        for (int i = 0, n = _alive.Length; i < n; i++)
        {
            if (_bornS[i] >= 0 && t >= _bornS[i] + ChildhoodS && t < _bornS[i] + ChildhoodS + dt) _prioVersion = -1; // grown: the work is theirs to pick
            if (_dueS[i] <= 0) continue;
            if (!_alive[i]) { _dueS[i] = 0; continue; }
            if (t >= _dueS[i]) { _dueS[i] = 0; Born(i, t); }
        }
        long sol = (long)Math.Floor(t / m.SolS);
        if (sol == _birthSol) return;
        _birthSol = sol;
        if (p.Num("births") <= 0 || _moodMean < p.Num("birth_mood_min")) return;
        int alive = 0, young = 0;
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) { alive++; if (Child(i)) young++; if (_dueS[i] > 0) young++; }
        double chance = p.Num("couple_share") * p.Num("trying_share") * p.Num("fecundability") / 2 / (p.Num("cycle_days") * 86400 / m.SolS); // either of the two may be the one expecting
        bool fresh = _birthVerAt >= 0 && t - _birthVerAt < p.Num("birth_check_hold_sols") * m.SolS;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _dueS[i] > 0 || _bornS[i] >= 0 && Child(i) || Draw(DrawBirth, i, (ulong)sol) >= chance) continue;
            if (young + 1 > p.Num("max_child_share") * alive || BunksFreeOn(_home[i]) - BirthsFar(_home[i]) - SeatsFlying(_home[i]) < 1) return;
            if (!fresh) { _birthAsk = true; return; } // Earth's word first: whoever would be next in the sols it holds
            if (!_birthVerOk) return;
            _dueS[i] = t + p.Num("gestation_days") * 86400; young++;
        }
    }

    int BirthsFar(int site) => DueWithin(site, double.PositiveInfinity) - DueWithin(site, M.Data.People.Num("birth_bunk_hold_sols") * M.SolS);

    int SeatsFlying(int site)
    {
        int n = 0;
        if (site == 0) for (int s = 0; s < _shState.Length; s++) if (_shState[s] != ShipDown) n += _shSeats[s];
        return n;
    }

    /// <summary>What keeps anyone from having a child now, in the order it is asked.</summary>
    BirthHold BirthHeldBy(out string why)
    {
        var p = M.Data.People;
        why = "";
        if (p.Num("births") <= 0) return BirthHold.Off;
        if (_moodMean < p.Num("birth_mood_min")) return BirthHold.Mood;
        int alive = 0, young = 0; bool bunk = false;
        var due = new int[M.SiteId.Length]; // one pass over everyone, then the sites
        for (int i = 0; i < _alive.Length; i++) if (_alive[i]) { alive++; if (Child(i)) young++; if (_dueS[i] > 0) { young++; due[_home[i]]++; } }
        if (young + 1 > p.Num("max_child_share") * alive) return BirthHold.Share;
        for (int s = 0; s < M.SiteId.Length && !bunk; s++) bunk = M.SiteHome[s] >= 0 && BunksOn(s) - _siteAlive[s] - due[s] - SeatsFlying(s) >= 1;
        if (!bunk) return BirthHold.Bunk;
        if (_birthVerAt >= 0 && _time - _birthVerAt < p.Num("birth_check_hold_sols") * M.SolS && !_birthVerOk) { why = _birthVerWhy; return BirthHold.Room; }
        return BirthHold.None;
    }

    /// <summary>Colonist who's baby is here: a new colonist at their home, asleep or awake with the rest, the first free bunk theirs.</summary>
    void Born(int who, double t)
    {
        var m = M; var p = m.Data.People;
        int i = _alive.Length, site = _home[who], home = HomeOf(who);
        GrowCrew(1, site, t);
        string family = _name[who][(_name[who].LastIndexOf(' ') + 1)..];
        _name[i] = $"{(_bornN < p.BornNames.Count ? p.BornNames[_bornN] : $"{p.BornNames[_bornN % Math.Max(1, p.BornNames.Count)]} {_bornN / Math.Max(1, p.BornNames.Count) + 1}")} {family}";
        int slot = 0;
        for (int j = 0; j < i; j++) if (_home[j] == site) slot++;
        _slot[i] = slot; _siteAlive[site]++;
        Note(LogKind.Birth, _name[i], 0, t);
        _bornS[i] = t; _birthFirst = _bornN == 0; _bornN++; _birthJoyS = t;
        _cOut[i] = false; _cAt[i] = _cGoal[i] = home;
        AssignBeds();
        // no bunk beside the parent, but room for two where the baby's is: they move in with it
        int nb = _bed[i];
        if (nb >= 0 && _bed[who] != nb && m.BPlace[nb] is var np && _placeTaken[np] < (int)Math.Round(m.PSeats[np]))
        {
            int bunk = 0;
            for (int j = 0; j <= i; j++) if (_alive[j] && _bed[j] == nb && _bedSlot[j] == bunk) { bunk++; j = -1; }
            if (_bed[who] >= 0) _placeTaken[m.BPlace[_bed[who]]]--;
            _bed[who] = nb; _bedSlot[who] = bunk; _placeTaken[np]++;
        }
        _cAt[i] = _cGoal[i] = HomeOf(i);
        var (x, y) = Spot(i, _cAt[i], false);
        Stand(i, x, y, t);
        DrawTraits(i);
    }

    /// <summary>What a birth does for everyone's mood now: most the first time, fading over some sols.</summary>
    double BirthJoy(double t)
    {
        var p = M.Data.People;
        double x = 1 - (t - _birthJoyS) / (p.Num(_birthFirst ? "first_birth_sols" : "birth_sols") * M.SolS);
        return x <= 0 ? 0 : x * p.Num(_birthFirst ? "first_birth" : "birth");
    }
}
