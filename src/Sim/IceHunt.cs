using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18b: the hunt for the first ice without the clicking. The player's order (Plan.IceHuntOrder) stands: once ("they go at first light, or as soon as
/// somebody is free"), or going on by itself till the ice is proved. Whoever is free, rested and not on a word of the player's walks out between the core hours.
/// Each hole says something: the drill wants clean ice, and the ice is thickest at one place in the circle that nobody knows. Near it a hole counts for more, so
/// a player who reads the holes and aims (IceAimOrder) needs about half of them; left to themselves people work outwards from the middle.
/// </summary>
public sealed partial class Colony
{
    const string BoreMark = "bore:";   // "bore:<deposit>:<x>:<y>:<worth>" in _tMade: the save needs nothing new

    [NotSaved] string[]? _boreRead;
    [NotSaved] readonly List<(int Dep, double X, double Y, int Worth)> _bores = new();

    List<(int Dep, double X, double Y, int Worth)> Bores()
    {
        if (ReferenceEquals(_boreRead, _tMade)) return _bores;
        _boreRead = _tMade; _bores.Clear();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var x in _tMade)
            if (x.StartsWith(BoreMark, StringComparison.Ordinal) && x.Split(':') is { Length: 5 } p)
                _bores.Add((int.Parse(p[1], inv), double.Parse(p[2], inv), double.Parse(p[3], inv), int.Parse(p[4], inv)));
        return _bores;
    }

    /// <summary>Where the ice of deposit k lies thickest: hidden, the same for the same map.</summary>
    (double X, double Y) ThickestAt(int k)
    {
        ulong rng = _worldSeed ^ (0x9E3779B97F4A7C15UL * (ulong)(k + 7));
        double a = Next01(ref rng) * 2 * Math.PI, r = 0.3 + 0.4 * Next01(ref rng);
        var d = Scout.Deposits[k];
        return (d.X + Math.Cos(a) * r * d.RadiusM, d.Y + Math.Sin(a) * r * d.RadiusM);
    }

    /// <summary>What a hole at (x, y) is worth to the drill: 3 clean ice, 2 frost all through, 1 a little frost, 0 dust; and dust where somebody has drilled already.</summary>
    int BoreWorth(int k, double x, double y)
    {
        if (Scout.Deposits[k].Type == MarsColony.World.Scouting.DarkRock) return 0;
        foreach (var b in Bores()) if (b.Dep == k && (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) < CD.HoleApartM * CD.HoleApartM * 0.5) return 0;
        var (tx, ty) = ThickestAt(k);
        double f = Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)) / Math.Max(1, Scout.Deposits[k].RadiusM);
        return f < 0.24 ? 3 : f < 0.45 ? 2 : f < 0.85 ? 1 : 0;
    }

    void Bored(int k, double x, double y, int worth)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        _tMade = [.. _tMade, $"{BoreMark}{k}:{x.ToString("0.0", inv)}:{y.ToString("0.0", inv)}:{worth}"];
    }

    /// <summary>The next spot to drill: outwards from where the player aimed, or from the middle of the circle over all of it, clear of the holes there are and of whoever is on the way to one.</summary>
    (double X, double Y) NextBore(int k)
    {
        var d = Scout.Deposits[k];
        double cx = d.X, cy = d.Y, step = 0.85 * d.RadiusM / Math.Sqrt(Math.Max(1, HolesWanted(k))), apart = CD.HoleApartM;
        if ((DarkPatch(k) ? Plan.SandAim : Plan.IceAim) is { } aim && aim.Deposit == k) (cx, cy, step) = (aim.X, aim.Y, apart * 1.05);
        else if (Bores().Where(b => b.Dep == k).ToList() is { Count: > 1 } had && had[^1].Worth == 0 && had.MaxBy(b => b.Worth) is { Worth: > 0 } best) (cx, cy, step) = (best.X, best.Y, apart * 1.05);   // dust: anybody walks back to where the ice was good
        for (int n = 0; n < 60; n++)
        {
            double a = n * 2.39996, r = step * Math.Sqrt(n), x = cx + Math.Cos(a) * r, y = cy + Math.Sin(a) * r;
            if ((x - d.X) * (x - d.X) + (y - d.Y) * (y - d.Y) > d.RadiusM * d.RadiusM) continue;
            bool free = true;
            foreach (var b in Bores()) free &= b.Dep != k || (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) >= apart * apart * 0.6;
            for (int i = 0; i < _alive.Length && free; i++) if (_alive[i] && OnBore(i, k)) free = (_cGoX[i] - x) * (_cGoX[i] - x) + (_cGoY[i] - y) * (_cGoY[i] - y) >= apart * apart * 0.6;
            if (free) return (x, y);
        }
        return (cx, cy);
    }

    /// <summary>On their way to a hole on deposit k, or at it.</summary>
    bool OnBore(int i, int k)
    {
        if (!(_cSpot[i] && _cJob[i] == JobGo || _cOrderKind[i] == OrderGo)) return false;
        var d = Scout.Deposits[k]; double r = d.RadiusM + 5;
        return (_cGoX[i] - d.X) * (_cGoX[i] - d.X) + (_cGoY[i] - d.Y) * (_cGoY[i] - d.Y) <= r * r;
    }

    /// <summary>The inputs phase, after the orders: sends the next ones out.</summary>
    void IceHuntStep() { HuntStep(Plan.IceHunt, false); HuntStep(Plan.SandHunt, true); }

    void HuntStep((int Deposit, bool Keep)? order, bool sand)
    {
        if (order is not { } hunt) return;
        int k = hunt.Deposit;
        if (k < 0 || k >= _depFound.Length || _depFound[k] || sand && RockAt(k)) { Plan.Give(new IceHuntOrder(k, false, false) { Sand = sand }); return; }
        if (sand && Plan.IceHunt is { } ice && !RidersOnHoles(ice.Deposit))   // the ice first: its people are out there, or the black sand waits
        {
            bool out2 = false;
            for (int i = 0; i < _alive.Length; i++) out2 |= _alive[i] && OnBore(i, ice.Deposit);
            if (!out2) return;
        }
        var (from, to) = M.Data.Steps.CoreHours;
        double hour = LocalHour;
        if (hour < from || hour > to || _tripsHold || _outsideHold || FlareHold || !_posed) return;
        int want = Math.Max(1, M.Data.Steps.CorePeople);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && OnBore(i, k)) want--;
        if (RidersOnHoles(k)) return;   // they are out with a rover: that is this trip
        int rover = want >= Math.Max(1, M.Data.Steps.CorePeople) ? HoleRover(k, out double rx, out double ry) : (int)(rx = ry = -1); var riders = new List<int>();
        if (rover < 0 && want >= Math.Max(1, M.Data.Steps.CorePeople) && HoleRoverSoon(k) >= 0) return;   // SKELETON 18d: 185 m on foot because the rover comes home in an hour is nobody's idea of a plan
        bool sent = false;
        for (; want > 0; want--)
        {
            int best = -1; double most = CD.Out("send_rested");
            for (int i = 0; i < _alive.Length; i++)
                if (FetchFree(i) && !riders.Contains(i) && !Child(i) && _cPhase[i] != Riding && SeatOf(i) < 0 && _cSite[i] < 0 && _cJob[i] is not (JobRepair or JobSpares or JobUse) && !NightFor(i, _time) && RestedOf(i) > most) (best, most) = (i, RestedOf(i));
            if (best < 0) break;
            if (rover >= 0 && riders.Count < KindOf(rover).Seats) { riders.Add(best); sent = true; continue; }   // far ice: together, by rover (HoleRide.cs)
            var (x, y) = NextBore(k);
            CrewOrderTaken(new GoOrder(best, x, y));
            sent = true;
        }
        if (riders.Count > 0) RideOut(rover, k, rx, ry, riders);
        if (sent && !hunt.Keep) Plan.Give(new IceHuntOrder(k, false, false) { Sand = sand });
    }

    IReadOnlyList<BoreSnap> BoresOf(int k) => Bores().Where(b => b.Dep == k).Select(b => new BoreSnap(b.X, b.Y, b.Worth)).ToList();
}
