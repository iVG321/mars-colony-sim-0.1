using MarsColony.Data;

namespace MarsColony.Sim;

/// <summary>
/// The crew's day (ARCHITECTURE.md section 6): bed at night, three meals a sol at the home's table, work and idle time between.
/// A meal is behaviour only: the food itself is the home's Eating demand through the solver, as before. Each colonist's meal
/// times are shifted by a few minutes of their own, so a crowd never queues in one tick. Cheap: a colonist checks the clock only
/// when they think (a leg's end, a stay's end, their staggered rethink).
/// </summary>
public sealed partial class Colony
{
    const byte JobEat = 7;
    const int MealPick = 1000;   // _cPick: their seat at the home's table

    // ---- state (copied by Clone)
    int[] _cMeal = Array.Empty<int>();   // the last meal they sat down to: local day x 3 + meal, -1 none yet

    // ---- numbers (from crew.json)
    [NotSaved] double[] _mealH = Array.Empty<double>();
    [NotSaved] double _mealS, _mealSpreadH, _mealWindowH, _lunchHomeM;

    void InitRhythm(CrewDef crew)
    {
        _mealH = new[] { crew.Need("breakfast_h"), crew.Need("lunch_h"), crew.Need("dinner_h") };
        _mealS = crew.Need("meal_min") * 60;
        _mealSpreadH = crew.Need("meal_spread_min") / 60;
        _mealWindowH = crew.Need("meal_window_h");
        _lunchHomeM = crew.Need("lunch_home_m");
        // the start counts as after any meal already past today: nobody walks to breakfast at 08:00 on landing day
        _cMeal = new int[_alive.Length];
        for (int i = 0; i < _cMeal.Length; i++) _cMeal[i] = LastMealBefore(i, 0);
    }

    void CopyRhythm(Colony o)
    {
        _cMeal = (int[])o._cMeal.Clone();
        _mealH = o._mealH; _mealS = o._mealS; _mealSpreadH = o._mealSpreadH; _mealWindowH = o._mealWindowH; _lunchHomeM = o._lunchHomeM;
    }

    /// <summary>Colonist i's own shift on every meal time (h): spread over meal_spread_min, by their index.</summary>
    double MealShiftH(int i) => (i * 7 % 11) / 10.0 * _mealSpreadH;

    double LocalDayAt(double t) => Math.Floor((M.Data.Law("start_hour") + t / M.SolS * 24.0) / 24.0);

    /// <summary>The key of the latest meal whose time has come at t (local day x 3 + meal), -1 before the first.</summary>
    int LastMealBefore(int i, double t)
    {
        double day = LocalDayAt(t), hour = LocalHourAt(t);
        for (int k = _mealH.Length - 1; k >= 0; k--)
            if (hour >= _mealH[k] + MealShiftH(i)) return (int)day * 3 + k;
        return (int)day * 3 - 1;
    }

    /// <summary>A meal is due: its time has come, it is still within its window, and they have not sat down to it.</summary>
    int MealDue(int i, double t)
    {
        int key = LastMealBefore(i, t);
        if (key < 0 || key <= _cMeal[i]) return -1;
        double hour = LocalHourAt(t);
        int k = ((key % 3) + 3) % 3;
        return hour < _mealH[k] + MealShiftH(i) + _mealWindowH ? key : -1;
    }

    /// <summary>The midday meal comes along to a workplace this far from home: they eat it there and work on (at game pace a walk home for it took half the afternoon).</summary>
    bool LunchAtWork(int i, int key)
    {
        if (key % 3 != 1 || _cJob[i] != JobOperate || _cPhase[i] != AtPlace || _cAt[i] != _cFor[i]) return false;
        int home = HomeOf(i), b = _cFor[i];
        return Math.Abs(M.BX[home] - M.BX[b]) + Math.Abs(M.BY[home] - M.BY[b]) > _lunchHomeM;
    }

    /// <summary>The local hour of their next meal after t (for the card's "next" line).</summary>
    double NextMealH(int i, double t)
    {
        double hour = LocalHourAt(t);
        foreach (var h in _mealH)
            if (h + MealShiftH(i) > hour) return h + MealShiftH(i);
        return _mealH[0] + MealShiftH(i);
    }

    /// <summary>Off to eat: whatever they were on is put down (nothing in hand: a load is delivered first), the table is the goal.</summary>
    void GoEat(int i, int key)
    {
        int home = HomeOf(i);
        if (_cTask[i] >= 0) DropTask(i);
        else
        {
            if (_cJob[i] == JobOperate && _cFor[i] >= 0) _oCrew[M.BOperate[_cFor[i]]]--;
            _cMat[i] = -1;
        }
        _cJob[i] = JobEat; _cFor[i] = home; _cMeal[i] = key;
        _cGoal[i] = home; _cPick[i] = MealPick; _cStay[i] = double.PositiveInfinity;
    }
}
