using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// How the colonists feel (data/people.json, moved over from the old game's needs and morale). Three needs stand beside food, water and rest:
/// company, comfort and cleanness, a column each. Once an hour one pass over everyone moves those three, works out each pull on the mood and
/// moves the mood towards their sum. Nothing here runs per tick.
/// Mood changes one thing: how fast they build and research (<see cref="SpiritSpeed"/>). Repairs, plants, driving and patching never read it, and
/// nobody is harmed by it. Rest already slows all work directly (Rest.cs): on a site the slower of the two counts, never both.
/// </summary>
public sealed partial class Colony
{
    internal const int MoodTerms = (int)MoodTerm.Count;

    // ---- state (saved, copied by Clone), a column per need
    double[] _nCompany = Array.Empty<double>(), _nComfort = Array.Empty<double>(), _nClean = Array.Empty<double>();
    double[] _mood = Array.Empty<double>();
    float[] _moodPull = Array.Empty<float>();   // per colonist and MoodTerm: what it adds to where their mood is heading, as of the last hour
    byte[] _trait = Array.Empty<byte>();        // two per colonist: index in people.json traits + 1, 0 none
    double[] _lowS = Array.Empty<double>();     // how long they have been under bad_day_below without a break (s)
    double[] _badTill = Array.Empty<double>();  // a bad day: when it ends (sim s), 0 none
    double[] _badRest = Array.Empty<double>();  // no new one before this
    double[] _hereS = Array.Empty<double>();    // when they landed (sim s): nobody grieves for someone they never met
    int _badDays;                               // how many there have been
    long _moodHour = -1;
    [SaveMayLack] double[] _coop = Array.Empty<double>();   // skeleton 18b: how shut in the storm has made each of them, 0 to 1; an hour out there takes some of it off
    double _fever;                              // how shut in the storm has made everyone, 0 to 1
    // the colony's mood as of the last hour
    double _moodMean; int _moodLow; byte _moodCause; int _moodCauseN;

    [NotSaved] int[] _volFree = Array.Empty<int>(), _homeHeads = Array.Empty<int>();
    [NotSaved] double[] _tW = Array.Empty<double>(); // per trait: its weights for a pull down, then for a pull up (people.json)
    [NotSaved] double[] _mdWords = Array.Empty<double>();
    [NotSaved] double _mdNeutral, _mdLowSpeed, _mdHighSpeed;

    void InitPeople()
    {
        int n = _alive.Length;
        var p = M.Data.People;
        double start = p.Num("need_start");
        _nCompany = Enumerable.Repeat(start, n).ToArray(); _nComfort = (double[])_nCompany.Clone(); _nClean = (double[])_nCompany.Clone(); _nFit = new double[n]; _coop = new double[n];
        _mood = Enumerable.Repeat(p.Num("mood_start"), n).ToArray();
        _lowS = new double[n]; _badTill = new double[n]; _badRest = new double[n]; _hereS = new double[n];
        _moodPull = new float[n * MoodTerms]; _trait = new byte[2 * n];
        _moodMean = p.Num("mood_start"); _moodCause = (byte)MoodTerm.Count;
        PeopleNumbers();
    }

    void PeopleNumbers()
    {
        var p = M.Data.People;
        _mdNeutral = p.Num("mood_neutral"); _mdLowSpeed = p.Num("work_speed_low"); _mdHighSpeed = p.Num("work_speed_high");
        _mdWords = new[] { p.Num("low"), p.Num("so_so"), p.Num("fine"), p.Num("happy") };
        _tW = p.Traits.SelectMany(t => t.Weights.Concat(t.Weights.Select(w => t.DownOnly ? 1 : w))).ToArray();
    }

    void CopyPeople(Colony o)
    {
        _nCompany = (double[])o._nCompany.Clone(); _nComfort = (double[])o._nComfort.Clone(); _nClean = (double[])o._nClean.Clone(); _nFit = (double[])o._nFit.Clone(); _coop = (double[])o._coop.Clone();
        _mood = (double[])o._mood.Clone(); _moodPull = o._moodPull; _trait = o._trait; // replaced whole, never written in place
        _lowS = (double[])o._lowS.Clone(); _badTill = (double[])o._badTill.Clone(); _badRest = (double[])o._badRest.Clone(); _badDays = o._badDays; _hereS = (double[])o._hereS.Clone();
        _moodHour = o._moodHour; _fever = o._fever; _moodMean = o._moodMean; _moodLow = o._moodLow; _moodCause = o._moodCause; _moodCauseN = o._moodCauseN;
        _mdNeutral = o._mdNeutral; _mdLowSpeed = o._mdLowSpeed; _mdHighSpeed = o._mdHighSpeed; _mdWords = o._mdWords; _tW = o._tW;
    }

    void GrowPeople(int k)
    {
        var p = M.Data.People;
        double start = p.Num("need_start");
        _nCompany = Grow(_nCompany, k, start); _nComfort = Grow(_nComfort, k, start); _nClean = Grow(_nClean, k, start); _nFit = Grow(_nFit, k, 0.0); _coop = Grow(_coop, k, 0.0);
        _mood = Grow(_mood, k, p.Num("mood_start")); _moodPull = Grow(_moodPull, k * MoodTerms, 0f); _trait = Grow(_trait, 2 * k, (byte)0);
        _lowS = Grow(_lowS, k, 0.0); _badTill = Grow(_badTill, k, 0.0); _badRest = Grow(_badRest, k, 0.0); _hereS = Grow(_hereS, k, _time);
        DrawTraits(_mood.Length - k);
    }

    /// <summary>Who colonists from index i on are: one or two traits each, from the seed and their place in the colony's roll, so the same start
    /// gives the same people whatever else happens. Two that clash are never in one person.</summary>
    void DrawTraits(int from)
    {
        var p = M.Data.People;
        int T = p.Traits.Count;
        if (T == 0) return;
        for (int i = from; i < _mood.Length; i++)
        {
            bool mars = _bornS.Length > i && _bornS[i] >= 0;
            int a = Math.Min(T - 1, (int)(Draw(DrawPerson, i, 0) * T));
            if (mars && p.Traits[a].FromEarth) a = (a + 1) % T; // nobody born here misses Earth
            _trait[2 * i] = (byte)(a + 1); _trait[2 * i + 1] = 0;
            if (Draw(DrawPerson, i, 1) >= p.Num("two_traits_share")) continue;
            var others = Enumerable.Range(0, T).Where(b => b != a && !(mars && p.Traits[b].FromEarth) && !p.Traits[a].Clash.Contains(p.Traits[b].Id) && !p.Traits[b].Clash.Contains(p.Traits[a].Id)).ToArray();
            if (others.Length > 0) _trait[2 * i + 1] = (byte)(others[Math.Min(others.Length - 1, (int)(Draw(DrawPerson, i, 2) * others.Length))] + 1);
        }
    }

    /// <summary>A pull as colonist i feels it: times their traits' weights for it.</summary>
    double Felt(int i, int w, double pull)
    {
        int at = pull < 0 ? w : w + PeopleDef.WeightCount;
        for (int k = 0; k < 2; k++) if (_trait[2 * i + k] is var t && t > 0) pull *= _tW[(t - 1) * 2 * PeopleDef.WeightCount + at];
        return pull;
    }

    /// <summary>How fast colonist i works at a building site or a lab bench: their mood on top of their rest. A low mood and too little sleep do
    /// not add up, the slower of the two counts.</summary>
    double SpiritSpeed(int i)
    {
        double rest = WorkSpeed(i), m = _mood[i];
        double k = m >= _mdNeutral ? 1 + (_mdHighSpeed - 1) * (m - _mdNeutral) / (1 - _mdNeutral) : _mdLowSpeed + (1 - _mdLowSpeed) * m / _mdNeutral;
        return k > 1 ? rest * k : Math.Min(rest, k);
    }

    /// <summary>Colonist i has time for the others: indoors, awake, at a meal, off duty or sitting something out.</summary>
    bool FreeNow(int i, bool night) => _cJob[i] is JobNone or JobEat or JobRest or JobShelter or JobUse && _cPhase[i] == AtPlace && !_cOut[i] && !InBed(i, night);

    /// <summary>The apply phase's last word, once an hour: needs, pulls, moods, for everyone at once.</summary>
    void PeopleStep(double t)
    {
        long hour = (long)Math.Floor(t / 3600);
        if (hour == _moodHour) return;
        _moodHour = hour;
        BirthsStep(t);
        var m = M; var p = m.Data.People;
        int n = _alive.Length, V = m.VolumeCount;
        if (n == 0) return;
        const double dt = 3600;
        double sol = m.SolS;
        double K(string key) => 1 - Math.Exp(-dt / (p.Num(key) * sol));
        bool nightDay = IsNight(LocalHourAt(t)), nightLate = IsNight((LocalHourAt(t) - _nightShiftH + 24.0) % 24.0);   // bedtime, for each shift
        double ration = p.Num(Plan.StandardOf("food") switch { 0 => "ration_sparing", 2 => "ration_generous", _ => "ration_normal" });

        // the colony's own: storm fever, the last deaths and goals, fresh food per site
        double feverS = p.Num("storm_fever_sols") * sol;
        _fever = Math.Clamp(_fever + (StormOn ? dt : -2 * dt) / feverS, 0, 1);
        if (_coop.Length != n) { _coop = new double[n]; Array.Fill(_coop, _fever); }   // a save from before they each had their own
        double airS = p.Num("storm_air_h") * 3600;
        for (int i = 0; i < n; i++) _coop[i] = Math.Clamp(_coop[i] + (_cOut[i] ? -dt / airS : StormOn ? dt / feverS : -2 * dt / feverS), 0, 1);
        double griefS = p.Num("grief_sols") * sol; int alive = 0;
        for (int i = 0; i < n; i++)
            if (_alive[i]) alive++;
        double griefFor = double.NaN, grief = 0; // the same for everyone who landed together: worked out once a landing
        double Grief(double here)
        {
            double loss = 0;
            for (int j = 0; j < n; j++) if (!_alive[j] && _cDiedT[j] >= here) loss += Math.Max(0, 1 - (t - _cDiedT[j]) / griefS);
            return Math.Max(p.Num("grief_most"), p.Num("grief") * loss * Math.Min(1, p.Num("grief_circle") / Math.Max(1, alive)));
        }
        double goalS = p.Num("goal_fade_sols") * sol, joy = 0;
        for (int g = 0; g < _goalState.Length; g++) if (_goalState[g] == GoalMet) joy = Math.Max(joy, 1 - (t - _goalSol[g] * sol) / goalS);
        joy = p.Num("goal_met") * Math.Max(0, joy);
        var fresh = new bool[m.SiteId.Length];
        for (int c = 0; c < m.ConvCount; c++)
            if (_r.ConvRun[c] > 0) for (int k = 0; k < m.COutCount[c]; k++) if (m.COutNet[m.COutStart[c] + k] is var on && on >= 0 && m.NetRes[on] == m.ResFood) fresh[m.BSite[m.CBuilding[c]]] = true;

        // who is free to talk in each room, and how many live in each home
        if (_volFree.Length != V) _volFree = new int[V]; else Array.Clear(_volFree);
        if (_homeHeads.Length != m.BuildingCount) _homeHeads = new int[m.BuildingCount]; else Array.Clear(_homeHeads);
        for (int i = 0; i < n; i++)
        {
            if (!_alive[i]) continue;
            _homeHeads[HomeOf(i)]++;
            if (FreeNow(i, _cNight[i] ? nightLate : nightDay) && VolumeAt(i) is var v && v >= 0) _volFree[v]++;
        }

        double content = p.Num("content"), meet = 1 - Math.Exp(-dt / (p.Num("company_meet_h") * 3600)), fade = K("company_fade_sols"), comfortK = K("comfort_settle_sols"), cleanK = K("clean_settle_sols"), moodK = K("mood_settle_sols"), fitK = K("exercise_fade_sols"), fitPull = p.Num("exercise_high");
        double birth = BirthJoy(t);
        double noBunk = p.Num("no_bunk"), crowded = p.Num("crowded"), roomy = p.Num("roomy_m3"), tight = p.Num("crowded_m3"), coldHome = p.Num("cold_home"), coldK = p.Num("cold_home_k"), shutIn = p.Num("shut_in");
        double wipes = p.Num("clean_wipes"), dry = p.Num("clean_dry"), danger = p.Num("danger"), dangerAt = p.Num("danger_level"), feverMost = p.Num("storm_fever"), freshPull = p.Num("fresh_food");
        var span = new (double Low, double High)[] { Span("food"), Span("water"), Span("rest"), Span("comfort"), Span("company"), Span("clean") };
        (double, double) Span(string need) => (p.Num(need + "_low"), p.Num(need + "_high"));
        double Pull(int need, double level) => level < content ? span[need].Low * (content - level) / content : span[need].High * (level - content) / (1 - content);
        double lowAt = p.Num("so_so"), sayFrom = p.Num("say_from");

        CallsSettle(dt);
        double homePull = Lk == null ? 0 : _lkCalls < content ? p.Num("home_low") * (content - _lkCalls) / content : p.Num("home_high") * (_lkCalls - content) / (1 - content);

        double moodTop = MoodTop();

        var pulls = new float[n * MoodTerms];
        var sum = new double[MoodTerms]; var heads = new int[MoodTerms];
        double total = 0; _moodLow = 0;
        for (int i = 0; i < n; i++)
        {
            if (!_alive[i]) continue;
            int home = HomeOf(i), at = i * MoodTerms;
            // company: free time in a room with someone else who has some
            bool meets = FreeNow(i, _cNight[i] ? nightLate : nightDay) && VolumeAt(i) is var v && v >= 0 && _volFree[v] > 1;
            _nCompany[i] += meets ? (1 - _nCompany[i]) * meet : -_nCompany[i] * fade;
            // comfort: a bunk of their own, room to live in, a home that is warm
            double less1 = _bed[i] < 0 ? noBunk : 0;
            double m3 = m.BRoomM3[home] / Math.Max(1, _homeHeads[home]), less2 = crowded * Math.Clamp((roomy - m3) / (roomy - tight), 0, 1);
            double homeK = m.BVolume[home] is var hv && hv >= 0 ? _volT[hv] : coldK, less3 = coldHome * Math.Clamp((coldK - homeK) / (coldK - _coldHarmK), 0, 1);
            double less4 = shutIn * m.BShutIn[home];   // the view from its windows (Data/Outlook.cs)
            _nComfort[i] += (Math.Max(0, 1 - less1 - less2 - less3 - less4) - _nComfort[i]) * comfortK;
            _nFit[i] -= _nFit[i] * fitK;
            // cleanness: wipes at the bunk; a wash at a wash station lifts it when they have one (Leisure.cs)
            double cleanTo = _nWater[i] < content ? dry : wipes;
            _nClean[i] += (cleanTo - _nClean[i]) * cleanK;

            void Set(MoodTerm term, double x) { pulls[at + (int)term] = (float)x; }
            double comfort = Felt(i, 3, Pull(3, _nComfort[i])), less = less1 + less2 + less3 + less4;
            Set(MoodTerm.Food, Felt(i, 0, Pull(0, _nFood[i])));
            if (ration != 0) Set(MoodTerm.Ration, Felt(i, 0, ration));
            Set(MoodTerm.Water, Felt(i, 1, Pull(1, _nWater[i])));
            Set(MoodTerm.Rest, Felt(i, 2, Pull(2, _nSleep[i])) + PayMood(i));
            if (comfort >= 0 || less <= 0) Set(MoodTerm.Comfort, comfort);
            else { Set(MoodTerm.NoBunk, comfort * less1 / less); Set(MoodTerm.Crowded, comfort * less2 / less); Set(MoodTerm.ColdHome, comfort * less3 / less); Set(MoodTerm.ShutIn, comfort * less4 / less); }
            Set(MoodTerm.Company, Felt(i, 4, Pull(4, _nCompany[i])));
            if (_time / m.SolS >= CD.Out("wash_from_sol") || _nClean[i] > content) Set(MoodTerm.Clean, Felt(i, 5, Pull(5, _nClean[i])));   // just landed: nobody minds yet
            if (fresh[_home[i]] && _nFood[i] >= content) Set(MoodTerm.FreshFood, Felt(i, 0, freshPull));
            Set(MoodTerm.Storm, Felt(i, 6, feverMost * _coop[i]));
            if (_hereS[i] != griefFor) { griefFor = _hereS[i]; grief = Grief(griefFor); }
            if (homePull != 0) Set(MoodTerm.Home, Felt(i, 4, homePull));   // the homesick feel it by their weight for company
            Set(MoodTerm.Grief, grief);
            Set(MoodTerm.Exercise, fitPull * _nFit[i]);
            Set(MoodTerm.Goal, joy);
            Set(MoodTerm.Nice, NiceThings(i));
            Set(MoodTerm.Birth, birth);
            if (_nO2[i] < dangerAt || _nWarm[i] < dangerAt) Set(MoodTerm.Danger, danger);
            double nature = 0;
            for (int k = 0; k < 2; k++) if (_trait[2 * i + k] is var tr && tr > 0) nature += p.Traits[tr - 1].Mood;
            Set(MoodTerm.Nature, nature);

            double to = _mdNeutral;
            for (int k = 0; k < MoodTerms; k++)
            {
                double x = pulls[at + k];
                to += x; sum[k] += x;
                if (x <= -sayFrom) heads[k]++;
            }
            // tired people sink sooner than anything else moves a mood, and a day off is felt the same day (carry.json tired_mood_sols)
            double k2 = (PayMood(i) < -0.03 || _coop[i] > 0.3) && to < _mood[i] || DayOff(i) && to > _mood[i] ? 1 - Math.Exp(-dt / (CD.Out("tired_mood_sols") * m.SolS)) : moodK;
            _mood[i] = Math.Clamp(_mood[i] + (Math.Clamp(to, 0, moodTop) - _mood[i]) * k2, 0, 1);
            total += _mood[i];
            if (_mood[i] < lowAt) _moodLow++;
        }
        _moodPull = pulls;
        BadDays(t, dt, alive);
        _moodMean = alive > 0 ? total / alive : 0;
        // the biggest thing on everyone's mind: what pulls the colony down most, if it is worth a word
        int worst = 0;
        for (int k = 1; k < MoodTerms; k++) if (sum[k] < sum[worst]) worst = k;
        bool any = alive > 0 && heads[worst] > 0 && sum[worst] < 0;
        _moodCause = (byte)(any ? worst : (int)MoodTerm.Count); _moodCauseN = any ? heads[worst] : 0;
    }

    /// <summary>Having a bad day: off work, at home. Life support repairs and the player's own orders still come first.</summary>
    bool BadDay(int i) => _badTill[i] > 0;

    /// <summary>Who has been fed up too long downs tools for a sol; who has had their day off goes back, a little better for it.</summary>
    void BadDays(double t, double dt, int alive)
    {
        var p = M.Data.People;
        double below = p.Num("bad_day_below"), after = p.Num("bad_day_after_sols") * M.SolS, len = p.Num("bad_day_sols") * M.SolS;
        int on = 0, most = Math.Max(1, (int)(p.Num("bad_day_most_share") * alive));
        for (int i = 0; i < _mood.Length; i++)
        {
            if (!_alive[i] || Child(i)) { _badTill[i] = _lowS[i] = 0; continue; } // a child has no tools to down
            if (BadDay(i) && t >= _badTill[i])
            {
                _badTill[i] = 0; _badRest[i] = t + p.Num("bad_day_rest_sols") * M.SolS; _lowS[i] = 0;
                _mood[i] = Math.Min(1, _mood[i] + p.Num("bad_day_lift"));
            }
            if (BadDay(i)) { on++; continue; }
            _lowS[i] = _mood[i] < below ? _lowS[i] + dt : 0;
        }
        for (int i = 0; i < _mood.Length && on < most; i++)
        {
            if (!_alive[i] || BadDay(i) || _lowS[i] < after || t < _badRest[i] || Laden(i) || Ordered(i) || _cJob[i] is JobPatch or JobShelter or JobDrive) continue;
            _badTill[i] = t + len; _badDays++; on++;
            if (_cPhase[i] == AtPlace) _cNext[i] = Math.Min(_cNext[i], t); // they put it down now
        }
    }

    /// <summary>The word for a mood (people.json happy, fine, so_so, low).</summary>
    MoodWord WordOf(double mood)
    {
        int w = 0;
        while (w < _mdWords.Length && mood >= _mdWords[w]) w++;
        return (MoodWord)w;
    }

    /// <summary>How high a mood can climb now: nobody is fully satisfied without a decent line home (Ivo, 2027-01-01; people.json home_cap).</summary>
    double MoodTop() => Lk != null && !M.Data.OldDiggers && _lkCalls < M.Data.People.Num("content") && _time / M.SolS >= M.Data.People.Num("home_cap_from_sol") ? M.Data.People.Num("home_cap") : 1;

    /// <summary>Where colonist i's mood is heading: neutral and all the pulls on it.</summary>
    double MoodTo(int i)
    {
        double to = _mdNeutral;
        for (int k = 0; k < MoodTerms; k++) to += _moodPull[i * MoodTerms + k];
        return Math.Clamp(to, 0, MoodTop());
    }
}
