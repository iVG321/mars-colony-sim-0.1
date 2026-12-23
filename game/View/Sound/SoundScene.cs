using System.Diagnostics;
using MarsColony.Advice;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// What one colony sounds like from where the camera is: reads snapshots, never writes. Every loop is one voice however many buildings make it
/// (their loudness summed, the near ones counting most), so the cost is one short pass over the buildings a few times a second.
/// A machine is heard only as far as it runs; a room hums only while it has power; a new line in the log or in Needs you makes its sound once.
/// </summary>
public sealed class SoundScene
{
    const double EveryS = 0.1, PaceS = 5;      // PaceS: a vehicle's speed is the way it made in these last seconds of the colony's clock
    const float TreadFrom = 8, TreadMost = 24;

    readonly SoundDesk _desk;
    readonly SoundBook _book;
    readonly float _ear2, _viewShare, _deaf, _closeM, _farM, _walls, _edgeM, _outOpen, _outInRoom, _outSlope, _outRoomSlope, _wallsSlope, _roomSlope, _paused, _menu, _fast, _fastGap, _bootsM, _strideS;
    readonly float _full, _fullMs;
    readonly int _bootsTop, _bootDust, _bootDeck, _lockOut, _lockIn, _spinUp, _spinDown;

    // per building, made again when the layout moves
    int _layout = int.MinValue, _count;
    int[] _sound = Array.Empty<int>();         // its loop, or -1
    ulong[] _powered = Array.Empty<ulong>();   // which of its parts take power
    float[] _run = Array.Empty<float>();       // how hard it ran when last looked at
    int[] _cycling = Array.Empty<int>();
    WorkDef?[] _bench = Array.Empty<WorkDef?>();   // the work done in it while it runs
    double[] _jobAt = Array.Empty<double>();   // the next job heard at it (real s), NaN: nobody at work
    int[] _jobLast = Array.Empty<int>();       // and the sound of the one before it
    readonly List<(AudioStreamPlayer3D Player, int Sound, string Site, float Level, double Until)> _jobs = new();
    double _jobsApart;
    // per sound, outside then inside: loudness squared, and that times its side
    readonly float[] _sum, _side, _pace;

    ColonySnapshot? _seen;
    double _then = double.PositiveInfinity, _thenAt;      // the colony's clock and the wall's when last looked at
    double _at = double.NegativeInfinity, _stepAt;
    double _logSol = double.NaN;
    readonly List<(int Crew, float D2)> _near = new();
    bool _otherFoot;
    float _tread;              // steps heard lately: a long walk sinks into the background

    readonly Dictionary<string, double> _rows = new(StringComparer.Ordinal);      // a need's key: when it was last on the list (real s)
    bool _rowsPrimed;
    int _again;
    double _againAt = double.PositiveInfinity;

    public SoundScene(SoundDesk desk)
    {
        _desk = desk; _book = desk.Book;
        float M(string k) => _book.Mix(k);
        _ear2 = M("ear_m") * M("ear_m"); _viewShare = M("view_share"); _deaf = M("deaf_m"); _closeM = M("close_view_m"); _farM = M("far_view_m");
        _walls = Mathf.DbToLinear(M("walls_db")); _edgeM = M("room_edge_m"); _outOpen = Mathf.DbToLinear(M("outside_db")); _outInRoom = Mathf.DbToLinear(M("outside_in_room_db"));
        _outSlope = M("outside_db_oct"); _outRoomSlope = M("outside_in_room_db_oct"); _wallsSlope = M("walls_db_oct"); _roomSlope = M("room_db_oct");
        _full = Mathf.DbToLinear(M("world_db")); _paused = _full * Mathf.DbToLinear(M("paused_db")); _menu = _full * Mathf.DbToLinear(M("menu_db")); _fast = Mathf.DbToLinear(M("fast_db")); _fastGap = M("fast_gap");
        _bootsM = M("boots_view_m"); _bootsTop = (int)M("boots_top_speed"); _strideS = M("stride_s");
        _bootDust = _book.Of("boot_dust"); _bootDeck = _book.Of("boot_deck"); _lockOut = _book.Of("lock_out"); _lockIn = _book.Of("lock_in"); _spinUp = _book.Of("spin_up"); _spinDown = _book.Of("spin_down");
        _sum = new float[_book.Sounds.Count * 2]; _side = new float[_sum.Length]; _pace = new float[_sum.Length]; _fullMs = M("full_m_s");
    }

    /// <summary>Every frame. focus: the spot the camera looks at (scene); view: how far off it stands; right: the camera's right on the ground;
    /// storm: how deep a dust storm is, 0 to 1; speed: the speed's step (0 paused); menu: under a menu or behind the start screen.</summary>
    public void Hear(ColonySnapshot s, double now, Vector3 focus, float view, Vector3 right, float storm, int speed, bool menu)
    {
        double wall = Time.GetTicksMsec() / 1000.0;
        bool fresh = !ReferenceEquals(s, _seen);
        if (wall - _at < EveryS) { if (speed > 0 && !menu) Boots(s, now, focus, view, right, speed, wall); return; }
        long t0 = Stopwatch.GetTimestamp();
        _at = wall;
        bool first = _seen == null;
        _seen = s;
        if (s.LayoutVersion != _layout || s.Buildings.Count != _count) { Lay(s); }

        float near = 1 - Mathf.SmoothStep(_closeM, _farM, view);      // 1 in among them, 0 from above
        float off2 = view * _viewShare * view * _viewShare;
        float fast = speed > 1 ? Mathf.Pow(_fast, speed - 1) : 1, gap = 1 + _fastGap * Math.Max(0, speed - 1);
        float walls = Mathf.Lerp(_walls, 1, near);
        Array.Clear(_sum); Array.Clear(_side); Array.Clear(_pace);
        float roomAt = float.MaxValue, roomRun = 0;
        (int B, float Gain, float Pan) stopped = (-1, 0, 0), started = (-1, 0, 0);
        double fx = focus.X, fy = -focus.Z;
        for (int b = 0; b < _count; b++)
        {
            var q = s.Buildings[b];
            float dx = (float)(q.X - fx), dy = (float)(q.Y - fy);
            float run = _sound[b] >= 0 || _bench[b] != null || q.Indoor ? Running(q, _powered[b]) : 0;
            float was = _run[b];
            _run[b] = run;
            if (dx > _deaf || dx < -_deaf || dy > _deaf || dy < -_deaf) { if (q.Lock is { } far) _cycling[b] = far.Cycling; continue; }
            if (q.Indoor && q.Work == null)
            {
                float ex = Mathf.Max(0, Mathf.Abs(dx) - (float)q.HalfX), ey = Mathf.Max(0, Mathf.Abs(dy) - (float)q.HalfY), e = ex * ex + ey * ey;
                if (e < roomAt) { roomAt = e; roomRun = run; }
            }
            int sound = q.Work == null ? _sound[b] : -1;
            var mending = q.Work == null ? Mending(q) : default;
            var bench = q.Work == null ? _bench[b] : null;
            if (sound < 0 && q.Lock == null && q.Work == null && mending.Crew == 0 && bench == null && double.IsNaN(_jobAt[b])) continue;
            float g = Loud(dx * dx + dy * dy + off2), pan = Side(dx, dy, right, view);
            if (q.Indoor && q.Work == null) g *= walls;      // a site is worked on from outside, whatever it will be
            if (q.Work is { } site) { Work(b, q, _book.Site, site.Crew, site.Done, false, g * fast, pan, gap, speed > 0 && !menu, wall); continue; }
            if (mending.Crew > 0 || bench == null) Work(b, q, _book.Repair, mending.Crew, mending.Done, q.Indoor, g * fast, pan, gap, speed > 0 && !menu, wall);
            else Work(b, q, bench, run > 0.02f ? Math.Max(1, q.Operating) : 0, 0, q.Indoor, g * fast, pan, gap, speed > 0 && !menu, wall);
            if (sound >= 0)
            {
                if (run > 0.02f) Add(sound, q.Indoor, g * Mathf.Sqrt(run), pan);
                if (!first)
                {
                    if (was > 0.15f && run <= 0.02f && g > stopped.Gain) stopped = (b, g, pan);
                    if (was <= 0.02f && run > 0.15f && g > started.Gain) started = (b, g, pan);
                }
            }
            if (q.Lock is { } lk)
            {
                if (lk.Cycling > _cycling[b] && !first) _desk.Shot(ComingIn(s, q.Id) ? _lockIn : _lockOut, g * fast, pan, true, gap);
                _cycling[b] = lk.Cycling;
            }
        }
        foreach (var v in s.Vehicles)
        {
            if (!v.Moving) continue;
            var at = v.PoseAt(now);
            float dx = (float)(at.X - fx), dy = (float)(at.Y - fy);
            int sound = _book.OfVehicle(v.Kind);
            float g = Loud(dx * dx + dy * dy + off2);
            Add(sound, false, g, Side(dx, dy, right, view));
            var before = v.PoseAt(now - PaceS);
            _pace[sound * 2] += g * g * Mathf.Min(1, (float)Math.Sqrt((at.X - before.X) * (at.X - before.X) + (at.Y - before.Y) * (at.Y - before.Y)) / (float)PaceS / _fullMs);
        }
        foreach (var h in s.Holes)
        {
            if (h.Phase != HolePhase.Open) continue;
            float dx = (float)(h.X - fx), dy = (float)(h.Y - fy);
            Add(_book.Hole, true, Loud(dx * dx + dy * dy + off2) * walls, Side(dx, dy, right, view));
        }
        // a ship is heard before it stands: the sound starts so that its legs touch when the ship does, at any speed
        if (speed > 0 && !menu && now > _then && s.Earth is { } earth && wall - _thenAt < 1)
        {
            double rate = (now - _then) / (wall - _thenAt), lead = _book.Sounds[_book.Ship].LeadS * rate;
            foreach (var ship in earth.Ships)
                if (!ship.CargoDown && ship.LandSol * s.SolS - now is var left and > 0 && left <= lead && left > lead - 0.5 * rate) _desk.Shot(_book.Ship, 1, 0, null);
        }
        _then = now; _thenAt = wall;
        if (stopped.B >= 0) _desk.Shot(_spinDown, stopped.Gain * fast, stopped.Pan, s.Buildings[stopped.B].Indoor, gap);
        if (started.B >= 0) _desk.Shot(_spinUp, started.Gain * fast, started.Pan, s.Buildings[started.B].Indoor, gap);

        // in a room: the wind goes behind the wall and the room's own hum takes over, if it has power
        float inRoom = near * Mathf.Clamp(1 - Mathf.Sqrt(roomAt) / _edgeM, 0, 1);
        _desk.Clear();
        for (int i = 0; i < _sum.Length; i++)
        {
            if (_sum[i] <= 0) continue;
            float g = Mathf.Sqrt(_sum[i]), sat = g / Mathf.Pow(1 + g * g * g * g, 0.25f);      // a hundred fans are louder than one, never a hundred times
            _desk.Loop(i / 2, i % 2 == 1, sat * fast, _side[i] / _sum[i], pace: _pace[i] / _sum[i]);
        }
        storm = Mathf.Clamp(storm, 0, 1);
        _desk.Loop(_book.Wind, false, (1 - 0.7f * storm) * Mathf.Lerp(1, 0.6f, inRoom), 0, bed: true);
        _desk.Loop(_book.Storm, false, Mathf.Sqrt(storm) * Mathf.Lerp(1, 0.75f, inRoom), 0, bed: true);
        _desk.Loop(_book.Room, true, inRoom * roomRun, 0, bed: true);
        _desk.World(menu ? _menu : speed == 0 ? _paused : _full, Mathf.Lerp(_outSlope, _outRoomSlope, inRoom), Mathf.Lerp(_wallsSlope, _roomSlope, near), Mathf.Lerp(_outOpen, _outInRoom, inRoom));

        if (fresh) Log(s, fast, gap);
        if (speed > 0 && !menu) FindWalkers(s, now, focus, view, speed); else _near.Clear();
        _desk.Spent((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
    }

    /// <summary>The rows of Needs you as they stand (a few times a second): a new warning or alarm is heard once; an alarm left standing comes back
    /// a couple of times, quieter, then lets the player be.</summary>
    public void Needs(IReadOnlyList<Need> needs, bool running)
    {
        double wall = Time.GetTicksMsec() / 1000.0;
        Tone worst = Tone.Calm, news = Tone.Calm;
        foreach (var n in needs)
        {
            if (_book.OfNeed(n.Tone) < 0) continue;
            string key = (n.BuildingId ?? n.Cell) + "|" + n.Tone;
            if (_rowsPrimed && (!_rows.TryGetValue(key, out double last) || wall - last > _book.QuietS) && n.Tone > news) news = n.Tone;
            _rows[key] = wall;
            if (n.Tone > worst) worst = n.Tone;
        }
        bool first = !_rowsPrimed;
        _rowsPrimed = true;
        if (first) return;      // a loaded game: old troubles are not news
        if (news > Tone.Calm)
        {
            _desk.Shot(_book.OfNeed(news), 1, 0, null);
            if (news == Tone.Critical) { _again = 0; _againAt = wall + Wait(0); }
        }
        if (worst < Tone.Critical) { _againAt = double.PositiveInfinity; return; }
        if (!running) { if (_againAt < wall + 5) _againAt = wall + 5; return; }      // the clock stands: the player is on it
        if (wall < _againAt) return;
        _again++;
        _desk.Shot(_book.OfNeed(Tone.Critical), Mathf.Pow(_book.AgainGain, _again), 0, null);
        _againAt = wall + Wait(_again);
    }

    /// <summary>People at work: they take one job after another, drawn by the weights of this kind of work and how far it is, with pauses that
    /// shorten the more of them there are.</summary>
    void Work(int b, BuildingSnap q, WorkDef work, int crew, double done, bool inside, float gain, float pan, float gap, bool running, double wall)
    {
        gain *= work.Gain;
        for (int i = _jobs.Count - 1; i >= 0; i--)
        {
            var j = _jobs[i];
            if (wall >= j.Until) _jobs.RemoveAt(i);
            else if (j.Site == q.Id) _desk.Steer(j.Player, j.Sound, gain * j.Level, pan);
        }
        if (crew == 0) { _jobAt[b] = double.NaN; return; }
        float busy = Mathf.Pow(crew, work.Busy);
        double Pause() => Mathf.Lerp(work.PauseFrom, work.PauseTo, Random.Shared.NextSingle());
        // The first job comes soon at any speed: work that starts is heard, and no two places start in step.
        if (double.IsNaN(_jobAt[b])) _jobAt[b] = wall + Pause() * Random.Shared.NextDouble() / busy;
        if (!running) { _jobAt[b] = Math.Max(_jobAt[b], wall + 0.5); return; }
        if (wall < _jobAt[b]) return;
        if (_jobs.Count >= _book.MostJobs || wall < _jobsApart) { _jobAt[b] = wall + _book.ApartS * (1 + 2 * Random.Shared.NextDouble()); return; }
        float all = 0;
        float Weight(int i) => Mathf.Lerp(work.Jobs[i].Early, work.Jobs[i].Late, (float)done) * (work.Jobs[i].Sound == _jobLast[b] ? work.Again : 1);
        for (int i = 0; i < work.Jobs.Length; i++) all += Weight(i);
        float draw = Random.Shared.NextSingle() * all;
        int job = 0;
        while (job < work.Jobs.Length - 1 && (draw -= Weight(job)) > 0) job++;
        int sound = work.Jobs[job].Sound;
        float level = Mathf.DbToLinear(work.LevelDb * (Random.Shared.NextSingle() - 1));
        double lasts = 0;
        if (_desk.Begin(sound, gain * level, pan, inside) is { } play)
        {
            lasts = play.Seconds;
            _jobs.Add((play.Player, sound, q.Id, level, wall + lasts));
            _jobLast[b] = sound; _jobsApart = wall + _book.ApartS;
        }
        _jobAt[b] = wall + (lasts + Pause() * gap) / busy;
    }

    /// <summary>How many are at the machine now, mending it, and how far they are.</summary>
    static (int Crew, double Done) Mending(BuildingSnap q)
    {
        for (int i = 0; i < q.Wear.Count; i++) if (q.Wear[i].Repair is { Working: > 0 } r) return (r.Working, r.Done);
        return default;
    }

    double Wait(int i) => i < _book.AgainS.Length ? _book.AgainS[i] : double.PositiveInfinity;

    void Lay(ColonySnapshot s)
    {
        bool same = s.Buildings.Count == _count;
        _layout = s.LayoutVersion; _count = s.Buildings.Count;
        if (!same) { _sound = new int[_count]; _bench = new WorkDef?[_count]; _powered = new ulong[_count]; _run = new float[_count]; _cycling = new int[_count]; _jobAt = new double[_count]; _jobLast = new int[_count]; Array.Fill(_jobAt, double.NaN); Array.Fill(_jobLast, -1); }
        for (int b = 0; b < _count; b++)
        {
            var q = s.Buildings[b];
            _sound[b] = _book.OfBuilding(q.Kind); _bench[b] = _book.OfBench(q.Kind);
            ulong mask = 0;
            for (int p = 0; p < q.Parts.Count && p < 64; p++)
                foreach (var (res, _) in q.Parts[p].In) if (res == "power") mask |= 1ul << p;
            _powered[b] = mask;
            _run[b] = Running(q, mask);      // a new layout is no news: nothing starts or stops by it
            _cycling[b] = q.Lock?.Cycling ?? 0;
        }
    }

    /// <summary>How hard it runs now, 0 to 1: its busiest part that takes power (a valve makes no noise), or for a power source whether it gives any.</summary>
    static float Running(BuildingSnap q, ulong powered)
    {
        if (powered == 0)
        {
            for (int f = 0; f < q.Flows.Count; f++) if (q.Flows[f].PerS > 1 && q.Flows[f].Resource == "power") return 1;
            return 0;
        }
        double run = 0;
        for (int p = 0; p < q.Parts.Count && p < 64; p++) if ((powered >> p & 1) != 0 && q.Parts[p].Run > run) run = q.Parts[p].Run;
        return (float)Math.Min(1, run);
    }

    float Loud(float d2) => d2 >= _deaf * _deaf ? 0 : 1 / Mathf.Sqrt(1 + d2 / _ear2 * (1 + d2 / (_ear2 * 6))) * (1 - d2 / (_deaf * _deaf));

    static float Side(float dx, float dy, Vector3 right, float view) => Mathf.Clamp((dx * right.X - dy * right.Z) / (0.7f * view + 4), -1, 1);

    void Add(int sound, bool inside, float g, float pan)
    {
        int i = sound * 2 + (inside ? 1 : 0);
        _sum[i] += g * g; _side[i] += g * g * pan;
    }

    /// <summary>The last to reach that lock came from the outside.</summary>
    static bool ComingIn(ColonySnapshot s, string lockId)
    {
        double latest = double.NegativeInfinity; bool outside = false;
        foreach (var c in s.Colonists)
            if (c.Doing == CrewDoing.WaitingLock && c.T1 > latest && c.AtId == lockId) { latest = c.T1; outside = c.Outside; }
        return outside;
    }

    void Log(ColonySnapshot s, float fast, float gap)
    {
        if (s.Log.Count == 0) { if (double.IsNaN(_logSol)) _logSol = s.Sol; return; }
        double newest = s.Log[^1].Sol;
        if (double.IsNaN(_logSol)) { _logSol = newest; return; }      // a loaded game's past
        if (newest <= _logSol) return;
        for (int i = s.Log.Count - 1; i >= 0 && s.Log[i].Sol > _logSol; i--)
            if (_book.OfEvent(s.Log[i].Kind) is var e and >= 0) _desk.Shot(e, _book.Sounds[e].Bus == "world" ? fast : 1, 0, null, gap);
        _logSol = newest;
    }

    // ---- boots: the two walkers nearest the spot looked at, close up, up to a speed where steps still make sense
    void FindWalkers(ColonySnapshot s, double now, Vector3 focus, float view, int speed)
    {
        _near.Clear();
        if (view > _bootsM || speed > _bootsTop) return;
        float reach = view * 0.5f; reach *= reach;
        for (int i = 0; i < s.Colonists.Count; i++)
        {
            var c = s.Colonists[i];
            if (!c.Alive || now <= c.T0 || now >= c.T1 || (c.X0 == c.X1 && c.Y0 == c.Y1)) continue;
            var (x, y) = c.At(now);
            float dx = (float)x - focus.X, dy = (float)y + focus.Z, d2 = dx * dx + dy * dy;
            if (d2 > reach) continue;
            if (_near.Count < 2) _near.Add((i, d2));
            else { int worse = _near[0].D2 > _near[1].D2 ? 0 : 1; if (d2 < _near[worse].D2) _near[worse] = (i, d2); }
        }
    }

    void Boots(ColonySnapshot s, double now, Vector3 focus, float view, Vector3 right, int speed, double wall)
    {
        if (wall < _stepAt) return;
        if (_near.Count == 0) { _tread = Mathf.Max(0, _tread - 1); _stepAt = wall + _strideS; return; }
        _tread = Mathf.Min(_tread + 1, TreadMost);
        _otherFoot = !_otherFoot;
        var c = s.Colonists[Math.Min(_near[_otherFoot && _near.Count > 1 ? 1 : 0].Crew, s.Colonists.Count - 1)];
        _stepAt = wall + _strideS / _near.Count * (0.92 + 0.16 * Random.Shared.NextDouble()) / (speed > 1 ? 1.25 : 1);
        if (now >= c.T1) return;      // there
        var (x, y) = c.At(now);
        float dx = (float)x - focus.X, dy = (float)y + focus.Z;
        float g = Loud(dx * dx + dy * dy + view * _viewShare * view * _viewShare) * (0.75f + 0.25f * Random.Shared.NextSingle()) * (1 - 0.6f * Mathf.SmoothStep(TreadFrom, TreadMost, _tread));
        _desk.Shot(c.Outside ? _bootDust : _bootDeck, g, Side(dx, dy, right, view), !c.Outside);
    }
}
