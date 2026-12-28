using MarsColony.Data;

namespace MarsColony.Sim;

/// <summary>
/// Homes (habitats, 12-21). Every colonist has a bed in one home of their site (a building with a sleep place): they sleep, eat and rest
/// there, and their body warms the room they stand in. A colonist with no bed (more crew than bunks: a crowded landing) lives in the site's
/// first home until a bed frees up. The air is one pool per site (every room of a site docks to the others), so a colonist walking between
/// homes never leaves the air they breathe; heat and warmth are per room.
/// Cheap per tick: one pass over the colonists to count bodies per room and beds taken per home, one pass over the rooms and homes.
/// The dose: each colonist keeps the galactic cosmic ray dose they took, at the rate of the building they stand in (its shield part)
/// or the open ground's outside; shown on the cards, it harms nobody yet.
/// </summary>
public sealed partial class Colony
{
    // ---- state (saved, copied by Clone)
    int[] _bed = Array.Empty<int>();         // per colonist: the home building their bed is in, -1 none (the site's first home)
    int[] _bedSlot = Array.Empty<int>();     // per colonist: their bunk's place in that home (fixed while they keep the bed)
    double[] _doseMsv = Array.Empty<double>(); // per colonist: GCR dose taken since they landed (mSv)

    // ---- scratch: rebuilt each tick from the colonists, never state
    [NotSaved] int[] _placeTaken = Array.Empty<int>();   // per place: beds taken
    [NotSaved] int[] _volBodies = Array.Empty<int>();    // per volume: colonists standing inside it now
    [NotSaved] int[] _volBeds = Array.Empty<int>();      // per volume: colonists whose bed is in it
    [NotSaved] double[] _volDWarm = Array.Empty<double>();

    /// <summary>The building colonist i lives in: their bed's home, or the site's first home with no bed.</summary>
    int HomeOf(int i) => _bed[i] >= 0 ? _bed[i] : M.SiteHome[_home[i]];

    void InitHomes()
    {
        int n = _alive.Length;
        _bed = Enumerable.Repeat(-1, n).ToArray(); _bedSlot = new int[n]; _doseMsv = new double[n];
        InitRest();
        HomesScratch(M);
        AssignBeds();
    }

    void CopyHomes(Colony o)
    {
        _bed = (int[])o._bed.Clone(); _bedSlot = (int[])o._bedSlot.Clone(); _doseMsv = (double[])o._doseMsv.Clone();
        CopyRest(o);
        CopyPeople(o);
        CopyBirths(o);
    }

    void GrowHomes(int k)
    {
        _bed = Grow(_bed, k, -1); _bedSlot = Grow(_bedSlot, k, 0); _doseMsv = Grow(_doseMsv, k, 0.0);
        GrowRest(k);
        GrowPeople(k);
        GrowBirths(k);
        GrowFlare(k);
    }

    void HomesScratch(Model m)
    {
        _placeTaken = new int[m.PBuilding.Length]; _volBodies = new int[m.VolumeCount]; _volBeds = new int[m.VolumeCount];
        _placeRest = new double[m.PBuilding.Length]; _volDWarm = new double[m.VolumeCount];
    }

    /// <summary>Every living colonist without a bed takes the first free bunk at their site, homes in layout order. Beds are never taken
    /// away from someone who has one, so a new home fills with the crew who had none (or the next landing) and nobody moves house, but for a home
    /// the player switched off: its crew move to free bunks elsewhere on the site, and once it is empty it is shut down (the old game's rule).
    /// Cheap: a count per home, then one pass over the colonists; it changes nothing when everyone has a bed.</summary>
    void AssignBeds()
    {
        var m = M;
        Array.Clear(_placeTaken);
        bool anyWithout = false;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) { _bed[i] = -1; continue; }
            int p = _bed[i] >= 0 ? m.BPlace[_bed[i]] : -1;
            if (p >= 0 && m.PSite[p] == _home[i] && !Holed(m.PBuilding[p]) && !(SwitchedOff(m.PBuilding[p]) && BunkElsewhere(_home[i]))) _placeTaken[p]++; else { _bed[i] = -1; anyWithout = true; }
        }
        if (!anyWithout) return;
        bool[]? slots = null;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i] || _bed[i] >= 0) continue;
            int s = _home[i];
            for (int k = m.SitePlaceStart[s]; k < m.SitePlaceStart[s + 1]; k++)
            {
                int p = m.SitePlaceList[k];
                int seats = (int)Math.Round(m.PSeats[p]);
                if (_placeTaken[p] >= seats || SwitchedOff(m.PBuilding[p]) || Holed(m.PBuilding[p])) continue;
                // a home still warming up (a new room starts at the ground's or the air's temperature) takes nobody until its heaters have it
                // over the life support floor: till then a newcomer sleeps crowded in the site's first home (HALE-9: a move must not chill anyone)
                int pv = m.PVolume[p];
                if (pv >= 0 && _volT != null && pv < _volT.Length && _volT[pv] < m.Spine.Heat.LifeSupportFloorK) continue;   // (at the start, before the rooms have temperatures, every home takes)
                // the lowest bunk nobody in that home holds
                if (slots == null || slots.Length < seats) slots = new bool[Math.Max(seats, 8)];
                Array.Clear(slots, 0, seats);
                for (int j = 0; j < _alive.Length; j++)
                    if (_alive[j] && _bed[j] == m.PBuilding[p] && _bedSlot[j] < seats) slots[_bedSlot[j]] = true;
                int slot = 0;
                while (slot < seats - 1 && slots[slot]) slot++;
                _bed[i] = m.PBuilding[p]; _bedSlot[i] = slot; _placeTaken[p]++;
                break;
            }
        }
    }

    /// <summary>The bunks taken per home, counted and nothing given out: a colony just loaded has not ticked yet, and a paused one stood there with "0 of 4 taken".</summary>
    void CountBunks()
    {
        Array.Clear(_placeTaken);
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _bed[i] >= 0 && M.BPlace[_bed[i]] is var p and >= 0) _placeTaken[p]++;
    }

    /// <summary>For the cards: who lives in each building (HomeOf). Those without a bunk of their own live in the site's first home, so that one can be over full.</summary>
    int[] LivingIn()
    {
        var n = new int[M.BuildingCount];
        for (int i = 0; i < _alive.Length; i++) if (_alive[i] && HomeOf(i) is var b and >= 0) n[b]++;
        return n;
    }

    /// <summary>The volume colonist i is in now: the room they stand in if inside, else -1 (suited outside, in a vehicle).</summary>
    int VolumeAt(int i)
    {
        if (_cOut[i] || _cPhase[i] == Riding) return -1;
        int b = _cAt[i];
        return b >= 0 ? M.BStandVolume[b] : -1;
    }

    /// <summary>Nobody stands in room v and nobody's bed is in it: an empty room (a home just built, still warming up).</summary>
    bool RoomEmpty(int v) => v < _volBodies.Length && _volBodies[v] == 0 && _volBeds[v] == 0;

    /// <summary>The colonists standing in each room now, and whose beds are in each (scratch: the heat pose counts them afresh each tick, so a loaded save heats as the
    /// run that never saved).</summary>
    void CountBodies()
    {
        Array.Clear(_volBodies); Array.Clear(_volBeds);
        var m = M;
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            int v = VolumeAt(i);
            if (v >= 0) _volBodies[v]++;
            int p = _bed[i] >= 0 ? m.BPlace[_bed[i]] : -1, bv = p >= 0 ? m.PVolume[p] : -1;
            if (bv >= 0) _volBeds[bv]++;
        }
    }

    /// <summary>The apply phase's homes step, before the needs: beds for anyone without one, bodies per room, and what a bunk in each home
    /// and an hour in each room does to rest and warmth.</summary>
    void HomesTick(double dt)
    {
        var m = M;
        AssignBeds();
        CountBodies();
        PlacesRest(); // sleep: what each home's bunks restore (Rest.cs)
        // warmth: each room's air past the cold or hot harm line drains it, inside them it recovers
        for (int v = 0; v < m.VolumeCount; v++)
        {
            double t = _volT[v];
            double past = t < _coldHarmK ? _coldHarmK - t : t > _hotHarmK ? t - _hotHarmK : 0;
            _volDWarm[v] = past > 0 ? -dt * (past / _tempBandK) / _tempEmptyS : dt / _tempEmptyS;
        }
    }

    /// <summary>The player's switch as this tick reads it (none is off before the first).</summary>
    bool SwitchedOff(int b) => _bOff != null && b < _bOff.Length && _bOff[b];

    /// <summary>A bunk is free at the site in a home that is on and warm enough to take someone.</summary>
    bool BunkElsewhere(int site)
    {
        var m = M;
        int free = 0;
        for (int k = m.SitePlaceStart[site]; k < m.SitePlaceStart[site + 1]; k++)
        {
            int p = m.SitePlaceList[k], v = m.PVolume[p];
            if (SwitchedOff(m.PBuilding[p]) || Holed(m.PBuilding[p]) || (v >= 0 && _volT != null && v < _volT.Length && _volT[v] < m.Spine.Heat.LifeSupportFloorK)) continue;
            free += (int)Math.Round(m.PSeats[p]);
            for (int i = 0; i < _alive.Length; i++) if (_alive[i] && _bed[i] == m.PBuilding[p]) free--;
        }
        return free > 0;
    }

    /// <summary>A home switched off with nobody's bunk in it and nobody inside: shut down. No heat, no repairs, no bunks to land a crew on. (One
    /// somebody still lives in keeps its heat: a switch must not freeze anyone, HALE-9.) The site's first home never is: it takes whoever has no bunk.</summary>
    bool ShutDown(int b) => SwitchedOff(b) && M.BPlace[b] >= 0 && M.BVolume[b] is var v && v >= 0 && RoomEmpty(v) && M.SiteHome[M.BSite[b]] != b;

    /// <summary>The bunks at a site a crew could sleep in: those of its homes that are switched on.</summary>
    int BunksOn(int site)
    {
        var m = M;
        double n = 0;
        for (int k = m.SitePlaceStart[site]; k < m.SitePlaceStart[site + 1]; k++)
        {
            int p = m.SitePlaceList[k];
            // (a home shut for a hole still counts: it is open again in hours, and HALE-9 would buy another house for a ship weeks out)
            if (!SwitchedOff(m.PBuilding[p]) || (p < _placeTaken.Length && _placeTaken[p] > 0)) n += m.PSeats[p];
        }
        return (int)Math.Round(n);
    }

    /// <summary>Colonist i's warmth change this tick: the room they stand in, or their home's when outside (the suit keeps them, the night
    /// is spent at home).</summary>
    double WarmDelta(int i)
    {
        int v = VolumeAt(i);
        if (v < 0) v = M.BVolume[HomeOf(i)];
        return v >= 0 ? _volDWarm[v] : 0;
    }

    /// <summary>The room whose air a colonist's warmth reads (for the cause of a death by cold or heat).</summary>
    int WarmVolumeOf(int i)
    {
        int v = VolumeAt(i);
        return v >= 0 ? v : M.BVolume[HomeOf(i)];
    }

    /// <summary>Crew body heat into a volume (W): the colonists standing in it.</summary>
    double BodiesW(int v) => v < _volBodies.Length ? _volBodies[v] * M.CrewHeatW + UseHeatW(v) : 0;

    /// <summary>The share of a flare's dose that reaches a colonist where they are: the room's, a driving rover cabin's, else all of it.</summary>
    double FlareShareOn(int i)
    {
        if (_cPhase[i] == Riding)
            return _cRide[i] >= 0 && _vMode[_cRide[i]] == VDriving && KindOf(_cRide[i]) is { HasCabin: true } k ? Rates.FlareShare(M.Data, k.CabinGcm2) : 1;
        return _cOut[i] || _cAt[i] < 0 ? 1 : M.BFlareShare[_cAt[i]];
    }

    /// <summary>The dose each living colonist takes this tick: the building they stand in, or the open ground's.</summary>
    void DoseTick(double dt)
    {
        var m = M;
        double perS = 1.0 / m.Data.Law("earth_year"), open = m.OpenDoseMsvYr * perS * dt;
        double flare = _flPhase == FlareOn ? FlareMsvYr(_time + dt / 2) * perS * dt : 0;   // a solar flare on top (Flare.cs)
        for (int i = 0; i < _alive.Length; i++)
        {
            if (!_alive[i]) continue;
            int b = _cAt[i];
            bool bare = _cOut[i] || _cPhase[i] == Riding || b < 0;
            _doseMsv[i] += bare ? open : m.BDoseMsvYr[b] * perS * dt;
            if (flare > 0) { double f = flare * FlareShareOn(i); _doseMsv[i] += f; _cFlare[i] += f; }
        }
    }
}
