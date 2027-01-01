using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// SKELETON 18p. Two things that belong to every ride to work (Ivo, 1 Jan 2027).
///
/// One rule for a far job outside (data/carry.json rover ride_from_m): it takes a rover if one can go, now or once it is back or charged, and people walk only when none can
/// (NoRover). A building site and its kit go by it (FieldWork.cs), a load for a tray (TrayHaul.cs), and the ice hunt's holes (HoleRide.cs, with a rule for the hour of its own).
///
/// And where the rover stops for work its people climb out: they carry between it and the site, stand at the site to build, and walk back to its door before it drives off. They
/// stay its crew all along (phase Riding), so nobody else takes their work and nobody is left behind. On foot they breathe and tire as on foot; its tank still fills their suits.
/// Whoever levels ground with the blade stays seated: that is driving.
/// </summary>
public sealed partial class Colony
{
    /// <summary>Why no rover can go to a far job now: 1 the storm (or a flare), 2 no daylight left, 3 flat with nothing to charge it, 4 none here, 5 it could not get there. 0: one can,
    /// or will once it is back or charged, and then the job waits for it. Cargo: it takes one that carries loads.</summary>
    byte NoRover(int site, bool cargo)
    {
        if (StormHold || _tripsHold) return 1;
        byte why = 4;
        for (int v = 0; v < VehicleCount; v++)
        {
            var def = KindOf(v);
            if (_vSite[v] != site || def.Seat == null || (cargo ? def.Cargo == null : def.HasCabin && def.Cargo == null)) continue;
            if (TrayTrip(v)) return 0;
            if (LateBlocked(v, _time)) why = 5;
            else if (_vCharge[v] < CD.WalkFlat * BatteryJ(def) && !Charging(v)) why = 3;
            else if (IsNight(LocalHour) || ToDarkS(_time) < CD.WalkDarkH * 3600) why = 2;
            else return 0;
        }
        return why;
    }

    /// <summary>Why people walk out to far site b now (NoRover); 0: they do not, it is a ride. Too late in the day is no reason: it waits for the morning. Nor does anybody carry a heavy kit out there.</summary>
    byte WalksFar(int b)
    {
        bool kit = KitThere(b);
        if (!kit && M.BDef[b].Cost.KitKg >= CD.RoverFromKg) return 0;
        byte why = NoRover(M.BSite[b], !kit);
        return why == 2 ? (byte)0 : why;
    }

    // ---------------------------------------------------------------- out of the seat

    /// <summary>Vehicle v stands where its people load, unload or build.</summary>
    bool WorksAfoot(int v) => _vMode[v] == VOut && _vTrip[v] == TripHaul && _vHaul[v] is HaulLoad or HaulTip or HaulPack or HaulUnload or HaulSite && !KindOf(v).HasCabin;

    /// <summary>Colonist i came with a rover and is out of it now: at work beside it, or on the last steps back to its door.</summary>
    bool Afoot(int i) => _cPhase[i] == Riding && i < _cRide.Length && _cRide[i] is var v && v >= 0 && v < VehicleCount
        && (WorksAfoot(v) ? _cT1[i] > _cT0[i] || Away(i, v) > 0.5 : _vMode[v] == VDriving && _time < _cT1[i]);

    double Away(int i, int v) => Math.Sqrt((_cX1[i] - _vX[v]) * (_cX1[i] - _vX[v]) + (_cY1[i] - _vY[v]) * (_cY1[i] - _vY[v]));

    /// <summary>The building they work at or carry to and from.</summary>
    int AfootAt(int v) => Array.IndexOf(M.BId, _vHaul[v] is HaulLoad or HaulPack ? _vHaulFrom[v] : _vHaulTo[v]);

    /// <summary>The building colonist i is at, for who looks: the one they work at, where they came by rover.</summary>
    int AtOf(int i) => Afoot(i) && AfootAt(_cRide[i]) is var b and >= 0 ? b : _cAt[i];

    /// <summary>A place beside the vehicle, this far back from its seat: its door, or the tail where the load is.</summary>
    (double X, double Y) BesideV(int v, double back)
    {
        var (x, y) = Door(v);
        return (x - Math.Cos(_vH[v]) * back, y - Math.Sin(_vH[v]) * back);
    }

    /// <summary>Where the h-th of vehicle v's people stands at building b: along the wall that faces the rover.</summary>
    (double X, double Y) FaceOf(int v, int b, int h)
    {
        var box = M.BBox[b];
        var (lx, ly) = box.In(_vX[v] - M.BX[b], _vY[v] - M.BY[b]);
        double aside = (h % 2 == 0 ? 1 : -1) * (0.9 + 1.4 * (h / 2)), step = _standOutM;
        return Math.Abs(lx) - box.Hx >= Math.Abs(ly) - box.Hy
            ? box.World(Math.Sign(lx == 0 ? 1 : lx) * (box.Hx + step), Math.Clamp(ly + aside, -Math.Max(box.Hy, 1.5), Math.Max(box.Hy, 1.5)))
            : box.World(Math.Clamp(lx + aside, -Math.Max(box.Hx, 1.5), Math.Max(box.Hx, 1.5)), Math.Sign(ly == 0 ? 1 : ly) * (box.Hy + step));
    }

    /// <summary>Each tick at work: whoever has reached where they were going goes on. With a load to move that is to and fro between the tail and the site; building, they stay at the site.</summary>
    void WorkAfoot(int v, double t)
    {
        if (!WorksAfoot(v) || AfootAt(v) is not (var b and >= 0)) return;
        bool builds = _vHaul[v] == HaulSite;
        for (int h = HandsOf(v) - 1; h >= 0; h--)
        {
            int i = _hands[h];
            if (_cT1[i] > t) continue;
            var face = FaceOf(v, b, h);
            var tail = BesideV(v, KindOf(v).FootprintD * 0.5 + 1.5 + 0.9 * h);
            bool fresh = Away(i, v) < 0.5, atFace = Math.Abs(_cX1[i] - face.X) + Math.Abs(_cY1[i] - face.Y) < 0.1;
            if (builds && atFace) continue;
            if (fresh) { var (dx, dy) = BesideV(v, 0.9 * h); Leg(i, dx, dy, builds ? face : tail, t); }   // out of the seat
            else Leg(i, _cX1[i], _cY1[i], builds || !atFace ? face : tail, t);
        }
    }

    /// <summary>The rover is about to drive off: everybody walks back to its door. How long that takes (s); 0: they are in their seats.</summary>
    double BackIn(int v, double t)
    {
        if (_vMode[v] != VOut || KindOf(v).HasCabin) return 0;
        double longest = 0;
        for (int h = HandsOf(v) - 1; h >= 0; h--)
        {
            int i = _hands[h];
            if (_cT1[i] <= t && Away(i, v) < 0.5) continue;
            var (x, y) = PositionAt(i, t);
            Leg(i, x, y, BesideV(v, 0.9 * h), t);
            longest = Math.Max(longest, _cT1[i] - t);
        }
        return longest;
    }

    void Leg(int i, double x, double y, (double X, double Y) to, double t)
    {
        (_cX0[i], _cY0[i], _cX1[i], _cY1[i], _cViaN[i]) = (x, y, to.X, to.Y, 0);
        _cT0[i] = t; _cT1[i] = t + Math.Sqrt((to.X - x) * (to.X - x) + (to.Y - y) * (to.Y - y)) / _walkSpeed;
    }

    /// <summary>What somebody out of their seat is seen doing.</summary>
    CrewDoing AfootDoing(int i)
    {
        int v = _cRide[i];
        if (!WorksAfoot(v)) return CrewDoing.Walking;
        if (_vHaul[v] != HaulSite) return CrewDoing.Hauling;
        return _time < _cT1[i] ? CrewDoing.Walking : AfootAt(v) is var b and >= 0 && M.BWork[b] >= 0 ? CrewDoing.Building : CrewDoing.Repairing;
    }

    /// <summary>What they have in their arms on the way: only on the way that has something to carry (kg).</summary>
    double AfootKg(int i)
    {
        int v = _cRide[i];
        if (!WorksAfoot(v) || _vHaul[v] == HaulSite || _time >= _cT1[i]) return 0;
        bool toRover = Away(i, v) < Math.Sqrt((_cX0[i] - _vX[v]) * (_cX0[i] - _vX[v]) + (_cY0[i] - _vY[v]) * (_cY0[i] - _vY[v]));
        return toRover == _vHaul[v] is HaulLoad or HaulPack ? Math.Min(CD.ArmKg, CargoKg(v) + TrayAboard(v)) : 0;
    }
}
