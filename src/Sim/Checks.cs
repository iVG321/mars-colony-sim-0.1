using MarsColony.Plan;

namespace MarsColony.Sim;

/// <summary>What Earth is asked about: the seats on the manifest, a crew ship's landing, one more child.</summary>
public enum CheckKind : byte { Seats, Landing, Birth }

/// <summary>A question for Earth: Which is how many seats, or which ship. The answer is taken in the tick that reaches AnswerS.</summary>
public readonly record struct CheckAsk(CheckKind Kind, int Which, double AnswerS);

/// <summary>
/// Earth's word: a forecast on a copy says whether the colony could keep more people. The run is long (seconds, with 1,000 people), so it is
/// asked for earth.json check_ahead_h before the answer is needed, the host runs it on another thread, and the answer is an order
/// (VerdictOrder) taken at a game time fixed when it was asked: early or late on the wall clock, every run gives the same colony.
/// </summary>
public sealed partial class Colony
{
    /// <summary>The questions open before the next step, but for those whose answer already waits in the plan (a save made while Earth was thinking).</summary>
    public void ChecksWanted(List<CheckAsk> into)
    {
        double t = _time + M.Dt, soon = t + _e.CheckAheadS;
        // the seats: by the launch, unless a word from its last sol holds for this seat count
        double launch = LaunchS(_window);
        if (soon >= launch && ManifestSeats is var seats and > 0 && !LaunchHeldByParked && (_seatFor != seats || _seatAtS < launch - M.SolS))
            Want(CheckKind.Seats, seats, launch);
        // the landings: by touchdown, or when the last word runs out. A ship in orbit whose bunks have just come free hears a little later
        for (int s = 0; s < _shState.Length; s++)
        {
            if (_shState[s] == ShipDown || _shSeats[s] == 0) continue;
            double due = _shVerAt[s] < 0 ? _shLandS[s] : Math.Max(_shLandS[s], _shVerAt[s] + _e.LandingRecheckS);
            if (soon < due || NoBunks(0, _shSeats[s]) != null) continue;
            if (due < t) due = _shState[s] == ShipParked ? Math.Min(soon, _shParkS[s] + _e.OrbitSuppliesS) : t;
            Want(CheckKind.Landing, s, due);
        }
        // one more child: nobody waits for it before the next sol
        if (_birthAsk) Want(CheckKind.Birth, 0, soon);

        void Want(CheckKind kind, int which, double at)
        {
            if (!Plan.Waits(o => kind == CheckKind.Seats ? o is SeatVerdictOrder sv && sv.Seats == which
                : kind == CheckKind.Landing ? o is LandVerdictOrder lv && lv.Ship == which : o is BirthVerdictOrder)) into.Add(new CheckAsk(kind, which, at));
        }
    }

    void VerdictTaken(VerdictOrder o)
    {
        if (o.AtS > _time + M.Dt) { Plan.Give(o); return; }   // not yet: it waits in the plan
        switch (o)
        {
            // a word on another seat count (the manifest changed since) settles nothing
            case SeatVerdictOrder v when v.Seats == ManifestSeats: _seatFor = v.Seats; _seatOk = v.Ok; _seatWhy = v.Why; _seatAtS = _time; break;
            case LandVerdictOrder v when v.Ship >= 0 && v.Ship < _shState.Length: _shVerOk[v.Ship] = v.Ok; _shVerWhy[v.Ship] = v.Why; _shVerAt[v.Ship] = _time; break;
            case BirthVerdictOrder v: _birthAsk = false; _birthVerAt = _time; _birthVerOk = v.Ok; _birthVerWhy = v.Why; break;
        }
    }
}
