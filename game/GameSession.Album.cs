using System.IO;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// HALE-9's photo album (data/album.json): notices the moments worth a picture, waits for the light and for people to walk into it, and has
/// the hidden camera (View/Album/PhotoEye) take it. The player's own view never moves. Everything here only reads snapshots.
/// </summary>
public partial class GameSession
{
    /// <summary>A moment that has come and waits for its picture. E: its log line; Event: the building it names.</summary>
    sealed class Waiting
    {
        public required MomentDef M;
        public LogSnap? E;
        public string? Event;
        public double Since, NotBefore;
        public int Tries, Turn;
        public float Best;
        public int Looks;        // for --album-log: how often it was framed, and the slowest of those
        public double WorstMs;
    }

    PhotoBook? _book;               // null: no album (the start menu's backdrop, card pictures, frame timing)
    PhotoEye _eye = null!;
    readonly PhotoCast _cast = new();
    readonly Composer _composer = new();
    List<Print> _prints = new();    // of this colony as it has lived so far, oldest first
    readonly List<Waiting> _waiting = new();
    HashSet<string> _standing = new(StringComparer.Ordinal);
    LogSnap? _logSeen;
    double _albumSol, _albumLookAt;
    bool _sunWas, _goneWas;
    int _albumTurn, _warm;
    Vector3[] _folkAt = Array.Empty<Vector3>();

    AlbumRules AlbumGoes => _data.Album.Rules;
    /// <summary>The colony's hours in a sol.</summary>
    double HourSols => 3600 / _live.Latest.SolS;

    void OpenAlbum(ColonySnapshot s)
    {
        if (_backdrop || _thumbOnly || _autosavePath == null || _data.Album.Moments.Count == 0 || _args.ContainsKey("frame-times")) return;
        _book = new PhotoBook(Path.Combine(Path.GetDirectoryName(_autosavePath)!, "albums"), $"{_host.Scenario.Name}-{_host.WorldSeed}", AlbumGoes.MostPrints, AlbumGoes.MostAlbums);
        AddChild(_eye = new PhotoEye(AlbumGoes, _args.TryGetValue("album-sharp", out var sh) ? double.Parse(sh, Inv) : AlbumGoes.Sharp) { WindowOff = AlbumCheck });
        AddChild(_cast);
        _prints = _book.Of(s);
        AlbumScreens();
        _albumSol = s.Sol;
        _sunWas = s.Link?.SunBetween == true;
        _goneWas = !AlbumCheck && Deck.ColonyLost(s);
        // what stands already and is in the log already is no news; a colony's very first line is
        _logSeen = s.Log.Count == 0 ? null : AlbumCheck ? s.Log.Count > 1 ? s.Log[^2] : null : s.Sol < NewColonySols ? null : s.Log[^1];
        foreach (var b in s.Buildings) if (b.Work == null) _standing.Add(b.Id);
        if (AlbumCheck && s.Log[^1] is { Kind: LogKind.Built } last && s.Buildings.LastOrDefault(b => b.Work == null && KindName(b) == last.What) is { } fresh) _standing.Remove(fresh.Id);
        if (_args.TryGetValue("album-moment", out var forced))
            foreach (var m in _data.Album.Moments.Where(m => forced.Split(',').Contains(m.Id))) Wait(m, s, s.Log.Count > 0 ? s.Log[^1] : null, null);
        else AlbumSee(s);
    }
    const double NewColonySols = 0.05;
    string KindName(BuildingSnap b) => _data.Buildings.TryGetValue(b.Kind, out var d) ? d.Name : b.Name;

    /// <summary>A new snapshot: has anything happened that is worth a picture?</summary>
    void AlbumSee(ColonySnapshot s)
    {
        if (_book == null) return;
        double was = _albumSol;
        _albumSol = s.Sol;
        int from = s.Log.Count;
        if (from > 0 && s.Log[^1] != _logSeen)
        {
            while (from > 0 && s.Log[from - 1] != _logSeen) from--;
            _logSeen = s.Log[^1];
        }
        for (int i = from; i < s.Log.Count; i++)
        {
            var e = s.Log[i];
            string kind = e.Kind == LogKind.Built ? s.Buildings.FirstOrDefault(b => b.Work == null && !_standing.Contains(b.Id) && KindName(b) == e.What)?.Id ?? "" : "";
            string goal = e.Kind == LogKind.Goal ? "goal:" + _data.Earth.Goals.FirstOrDefault(g => g.Label == e.What)?.Id : "";
            string built = e.Kind == LogKind.Built ? "built:" + _data.Buildings.Values.FirstOrDefault(d => d.Name == e.What)?.Id : "";
            string line = "log:" + e.Kind;
            // one line, one picture: the first moment that wants it
            foreach (var m in _data.Album.Moments)
                if (m.When.Any(a => a == line || a == goal || a == built) && Due(m, s, e)) { Wait(m, s, e, e.Kind == LogKind.Hole ? s.Holes.FirstOrDefault(h => h.Name == e.What)?.BuildingId : kind); break; }
        }
        if (from < s.Log.Count) { _standing.Clear(); foreach (var b in s.Buildings) if (b.Work == null) _standing.Add(b.Id); }

        bool sun = s.Link?.SunBetween == true, gone = Deck.ColonyLost(s);
        double quiet = s.Sol - (_prints.Count > 0 ? _prints[^1].Sol : 0);
        foreach (var m in _data.Album.Moments)
            foreach (var a in m.When)
            {
                double n = a.IndexOf(':') is var c and > 0 && double.TryParse(a[(c + 1)..], System.Globalization.NumberStyles.Float, Inv, out var got) ? got : 0;
                bool now = a == "sun_between" ? sun && !_sunWas
                    : a == "descent" ? s.Earth?.Ships.Any(x => x.ComingDown) == true
                    : a == "lost" ? gone && !_goneWas
                    : a.StartsWith("sol:", StringComparison.Ordinal) ? was < n && s.Sol >= n
                    : a.StartsWith("quiet:", StringComparison.Ordinal) ? quiet >= n && _waiting.Count == 0
                    : a.StartsWith("away:", StringComparison.Ordinal) && s.Vehicles.Any(v => v.Aboard && AwayKm(v) >= n);
                if (now && Due(m, s, null)) { Wait(m, s, null, null); break; }
            }
        _sunWas = sun; _goneWas = gone;
    }

    static double AwayKm(VehicleSnap v) => CrewMemberSnap.Length(v.X, v.Y, v.HomeX, v.HomeY, null) / 1000;

    bool Due(MomentDef m, ColonySnapshot s, LogSnap? e)
    {
        if (_waiting.Any(w => w.M == m)) return false;
        var last = _prints.LastOrDefault(p => p.Moment == m.Id);
        return last == null || m.GapSols >= 0 && s.Sol - last.Sol >= m.GapSols && (e == null || last.LogSol != e.Sol);
    }

    void Wait(MomentDef m, ColonySnapshot s, LogSnap? e, string? building) =>
        _waiting.Add(new Waiting { M = m, E = e, Event = building, Since = s.Sol, NotBefore = s.Sol });

    /// <summary>The end of a frame: one waiting moment gets a look round, and its picture if there is a good one now.</summary>
    void AlbumLook(ColonySnapshot s, double now)
    {
        if (_book == null || _eye.Busy) return;
        if (_framing is { } done)
        {
            if (!done.Best.IsCompleted) return;
            _framing = null;
            if (done.Best.Exception is { } broke) { GD.PushError("album: " + broke.InnerException); _waiting.Remove(done.W); return; }   // a picture is never worth the game
            if (_waiting.Contains(done.W)) Framed(done.W, done.It, done.Best.Result, s, now);
            return;
        }
        if (_waiting.Count == 0) return;
        if (AlbumCheck && _warm++ < 3) { _eye.Aim(new CamPose(Vector3.Up * 5, 40, _warm * 90, 10, 50), 0); _eye.Warm(); return; }   // the window has drawn nothing yet: no sky light
        double wall = Time.GetTicksMsec() / 1000.0;
        bool lost = _endShown;   // the clock has stopped for good: the last picture is taken as things are
        if (!AlbumCheck && (wall - _albumLookAt < AlbumGoes.LookEveryS || _frozen || _speedIndex == 0 && !lost)) return;
        if (AlbumHands) return;
        _albumLookAt = wall;
        for (int i = _waiting.Count - 1; i >= 0; i--)
            if (s.Sol - _waiting[i].Since > _waiting[i].M.WaitH * HourSols) { AlbumSays($"{_waiting[i].M.Id}: no good picture in {_waiting[i].M.WaitH:0} h, let go (best {_waiting[i].Best:0.00}, {_waiting[i].Looks} looks, the slowest {_waiting[i].WorstMs:0.0} ms)"); _waiting.RemoveAt(i); }
        var urgent = _waiting.FirstOrDefault(x => x.M.WaitH < AlbumGoes.GapH);   // a ship on its engines does not wait its turn
        if (_waiting.Count == 0 || !lost && urgent == null && _prints.Count > 0 && s.Sol - _prints[^1].Sol < AlbumGoes.GapH * HourSols) return;
        var w = urgent ?? _waiting[_albumTurn++ % _waiting.Count];
        if (s.Sol < w.NotBefore) return;
        float dust = _world.Storm, sun = (float)s.SunElevationDeg;
        var shot = w.M.Shot;
        if (sun < shot.SunLow || sun > shot.SunHigh || dust > shot.Dust || dust < shot.LeastDust) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var framing = Frame(w, s, now);
        if (framing is { } f)
        {
            if (AlbumCheck) f.Best.Wait();   // no player to keep waiting, and the same picture every time
            _framing = f;
        }
        w.WorstMs = Math.Max(w.WorstMs, (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        w.Looks++;
    }
    (Waiting W, Sitter It, Task<Framing?> Best)? _framing;   // the walk round a subject, on another thread

    /// <summary>The player is in the middle of something: the ice view paints the ground, placing marks it out, an overlay colours the buildings.</summary>
    bool AlbumHands => _scout.IceView || _placing != null || _overlay != null || _opening is { Playing: true };

    /// <summary>The walk round is done, a frame or a few after it began: good enough, and it is taken.</summary>
    void Framed(Waiting w, Sitter it, Framing? best, ColonySnapshot s, double now)
    {
        if (best is not { } f || AlbumHands) return;
        double need = Mathf.Lerp(AlbumGoes.Good, AlbumGoes.Enough, Math.Clamp((s.Sol - w.Since) / (w.M.WaitH * HourSols), 0, 1));
        w.Best = Math.Max(w.Best, f.Score);
        if (f.Score < need && !_endShown) return;
        // somebody on foot or in a rover has gone on a step meanwhile
        if (it.Moved?.Invoke(now) is { } step) f = f with { Pose = f.Pose with { Focus = f.Pose.Focus + step } };
        TakePhoto(w, f, s, now);
    }

    /// <summary>Starts the walk round for the best picture of a moment from where everything stands now, or null. A second try takes the next best side.</summary>
    (Waiting, Sitter, Task<Framing?> Best)? Frame(Waiting w, ColonySnapshot s, double now)
    {
        var shot = w.M.Shot;
        if (SitterOf(w, s, now) is not { } it) return null;
        var line = w.M.Posed is { } who ? Posers(who, w, s) : null;
        if (line != null && !line.Any(i => i >= 0)) return null;   // nobody left to stand there
        float aspect = (float)AlbumGoes.Width / AlbumGoes.Height;
        if (_folkAt.Length != s.Colonists.Count) _folkAt = new Vector3[s.Colonists.Count];
        for (int i = 0; i < _folkAt.Length; i++)
        {
            var c = s.Colonists[i];
            bool there = i < _crew.Drawn.Length && c.Doing != CrewDoing.Driving && !_locks.Hidden(c) && !Rooms.OtherDeck(c);
            _folkAt[i] = there ? _crew.Drawn[i] : new Vector3(float.NaN, 0, 0);
        }
        _composer.Look(s, _buildings, shot, it.At, it.Radius * 2 + 70, _folkAt, aspect, nobody: w.M.Posed != null, now);
        var first = w.M.Series ? _prints.FirstOrDefault(p => p.Moment == w.M.Id) : null;
        int tries = w.Tries, most = Math.Max(AlbumGoes.Tries, AlbumGoes.Angles);
        double good = AlbumGoes.Good, slack = AlbumGoes.AngleSlack;
        ulong seed = _host.WorldSeed;
        return (w, it, Task.Run<Framing?>(() =>
        {
            if (first != null)
                return _composer.Again(new CamPose(new Vector3(first.X, first.Y, first.Z), first.Distance, first.YawDeg, first.PitchDeg, first.FovDeg), it) is { } again ? again with { Score = 1 } : null;
            var all = line != null ? _composer.LinedUp(it, line, most) : _composer.Round(it, most);
            // the sides about as good as the best: the colony's seed says which, so two colonies do not get the same picture
            int alike = all.Count(f => f.Score >= good && f.Score >= all[0].Score - slack);
            if (Deck.PhotoPick(seed, w.M.Id + "/side", alike) is > 0 and var side) { var f = all[side]; all.RemoveAt(side); all.Insert(0, f); }
            return all.Count > tries ? all[tries] : all.Count > 0 && tries > 0 ? all[^1] : null;
        }));
    }

    /// <summary>Who lines up: everybody (up to what a picture holds, those here longest), each in the place they always had, -1 for one who died.</summary>
    static List<int> Posers(string who, Waiting w, ColonySnapshot s)
    {
        var list = new List<int>();
        for (int i = 0; i < s.Colonists.Count && list.Count < MostPosers; i++)
        {
            var c = s.Colonists[i];
            if (c.Child || who == "newcomers" && Math.Abs(c.LandedSol - (w.E?.Sol ?? s.Sol)) > 0.2) continue;
            list.Add(c.Alive ? i : who == "crew" ? -1 : i);
        }
        return list;
    }
    const int MostPosers = 24;

    Sitter? SitterOf(Waiting w, ColonySnapshot s, double now)
    {
        foreach (var about in w.M.About)
        {
            Sitter? it = about switch
            {
                "event" => s.Buildings.FirstOrDefault(b => b.Id == w.Event) is { } b ? OfBuilding(s, b) : null,
                "ship" => Composer.Landers(s).OrderByDescending(x => x.LandSol).FirstOrDefault() is { } sh ? new Sitter(new Vector3((float)sh.X, OnLand.At(sh.X, sh.Y), (float)-sh.Y), Composer.LanderR, Composer.LanderH) { Box = Composer.LanderId - sh.Index, Front = 0 } : null,
                "descending" => OfDescent(),
                "base" => OfBase(s),
                "sun" => s.Buildings.LastOrDefault(b => b.Kind == "comms_mast" && b.Work == null) is { } mast ? OfBuilding(s, mast) : OfBase(s),
                "patcher" => s.Holes.FirstOrDefault(h => h.AtWall && h.BuildingId == w.Event) is { } h ? OfPerson(s, h.PatcherIndex) : null,
                "rover" => s.Vehicles.Where(v => v.Aboard && AwayKm(v) > 0.05).OrderByDescending(AwayKm).FirstOrDefault() is { } v ? OfRover(v, now) : null,
                "walker" => OfWalker(s, w),
                _ => about.StartsWith("kind:", StringComparison.Ordinal) && s.Buildings.LastOrDefault(b => b.Kind == about[5..] && b.Work == null) is { } k ? OfBuilding(s, k) : null,
            };
            if (it != null) return it;
        }
        return null;
    }

    Sitter OfBuilding(ColonySnapshot s, BuildingSnap b)
    {
        var at = BuildingLayer.WorldOf(b);
        int box = 0;
        while (box < s.Buildings.Count && s.Buildings[box].Id != b.Id) box++;
        return new Sitter(at.Origin, new Vector2((float)b.HalfX, (float)b.HalfY).Length() * 0.92f, _buildings.HeightOfKind(b.Kind)) { Box = box, Front = Mathf.Atan2(at.Basis.Z.X, at.Basis.Z.Z) };
    }

    /// <summary>The rooms people live in and what stands among them; not the far panels.</summary>
    static Sitter? OfBase(ColonySnapshot s)
    {
        double x0 = double.MaxValue, y0 = x0, x1 = double.MinValue, y1 = x1;
        BuildingSnap? first = null;
        foreach (var b in s.Buildings)
        {
            if (!b.Indoor || b.Work != null) continue;
            first ??= b;
            if (Math.Abs(b.X - first.X) > BaseReachM || Math.Abs(b.Y - first.Y) > BaseReachM) continue;
            x0 = Math.Min(x0, b.X - b.HalfX); x1 = Math.Max(x1, b.X + b.HalfX); y0 = Math.Min(y0, b.Y - b.HalfY); y1 = Math.Max(y1, b.Y + b.HalfY);
        }
        if (first == null) return null;
        double x = (x0 + x1) / 2, y = (y0 + y1) / 2;
        return new Sitter(new Vector3((float)x, OnLand.At(x, y), (float)-y), Math.Max(11, (float)Math.Max(x1 - x0, y1 - y0) / 2), 5) { Box = Composer.AnyBox };
    }
    const double BaseReachM = 32;

    Sitter? OfPerson(ColonySnapshot s, int index)
    {
        for (int i = 0; i < s.Colonists.Count && i < _crew.Drawn.Length; i++)
            if (s.Colonists[i].Index == index) return OnFoot(i);
        return null;
    }

    /// <summary>The next of the people out on foot, one a look.</summary>
    Sitter? OfWalker(ColonySnapshot s, Waiting w)
    {
        int n = Math.Min(s.Colonists.Count, _crew.Drawn.Length);
        for (int k = 0; k < n; k++)
        {
            int i = w.Turn++ % n;
            var c = s.Colonists[i];
            if (c.Alive && c.Outside && c.Doing != CrewDoing.Driving && !_locks.Hidden(c)) return OnFoot(i);
        }
        return null;
    }

    Sitter OnFoot(int i)
    {
        var at = _crew.Drawn[i];
        return new Sitter(at, 1.1f, 1.8f) { Who = i, Moved = _ => i < _crew.Drawn.Length ? _crew.Drawn[i] - at : Vector3.Zero };
    }

    /// <summary>A ship on its engines, the ground under it in the picture too; null while it is still high up.</summary>
    Sitter? OfDescent()
    {
        if (_ships.Coming is not { } c) return null;
        var foot = ShipLayer.WorldOf(c.Ship).Origin;
        float high = c.At.Y - foot.Y;
        return high is < DescentLowM or > DescentHighM ? null : new Sitter(foot with { X = c.At.X }, Composer.LanderR, high + Composer.LanderH) { Front = 0 };
    }
    const float DescentLowM = 6, DescentHighM = 28;

    static Sitter OfRover(VehicleSnap v, double now)
    {
        var at = VehicleLayer.WorldOf(v, now);
        return new Sitter(at.Origin, (float)v.LengthM * 0.6f, 2.2f) { Front = Mathf.Atan2(at.Basis.X.X, at.Basis.X.Z), Moved = then => VehicleLayer.WorldOf(v, then).Origin - at.Origin };
    }

    /// <summary>
    /// The picture. Within this one frame the scene is set for the hidden camera (its own haze, shadows and roofs, everybody near it drawn in full,
    /// the player's marks put away), drawn once off the screen, and put back; the window is drawn after this as ever.
    /// </summary>
    void TakePhoto(Waiting w, Framing f, ColonySnapshot s, double now)
    {
        var shot = w.M.Shot;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        var away = new List<Node3D> { _scout, _siteMarks, _marker, _marks, _ghost, _nameTag }.Where(n => n.Visible).ToList();
        foreach (var n in away) n.Visible = false;
        bool cut = _buildings.Cutaway;
        var cam = _rig.Camera;
        var (stood, lens) = (cam.GlobalTransform, cam.Fov);
        float seenFrom = f.Pose.Distance * Mathf.Tan(Mathf.DegToRad(f.Pose.FovDeg) / 2) / Mathf.Tan(Mathf.DegToRad(CameraRig.FreeFovDeg) / 2);

        _eye.Aim(f.Pose, (float)shot.Blur);
        (cam.GlobalTransform, cam.Fov) = (_eye.Camera.GlobalTransform, f.Pose.FovDeg);   // the layers ask it who is near
        if (cut) { _buildings.SetCutaway(false); _banks.Cut(false); _locks.SetCutaway(false); }
        _roofs.Hold(true);
        SceneFor(_eye.Camera, f.Pose.Focus, seenFrom, null);
        if (f.Posed is { } line) { _cast.Stand(line, s.Colonists); _crew.Visible = false; }

        string file = string.Create(Inv, $"{s.Sol:0000.000}-{w.M.Id}.jpg");
        var print = Describe(w, f, s, file);
        w.Tries++;
        long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
        _eye.Take(Path.Combine(_book!.Folder, file), wrong => Developed(w, print, wrong));
        long t2 = System.Diagnostics.Stopwatch.GetTimestamp();

        _cast.Visible = false; _crew.Visible = true;
        (cam.GlobalTransform, cam.Fov) = (stood, lens);
        if (cut) { _buildings.SetCutaway(true); _banks.Cut(true); _locks.SetCutaway(true); }
        _roofs.Hold(false);
        SceneFor(cam, _rig.Focus, _rig.ViewDistance, PickedVehicle);
        foreach (var n in away) n.Visible = true;
        AlbumSays(string.Format(Inv, "{0}: taken at sol {1:0.000}, {2:00.0} h, score {3:0.00}, sun {4:0}, {5} in it, {6:0.0} ms and {9:0.0} drawing it; {7} looks, the slowest {8:0.0} ms", w.M.Id, s.Sol, s.LocalHour, f.Score, s.SunElevationDeg, print.People.Count,
            (System.Diagnostics.Stopwatch.GetTimestamp() - t2 + t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, w.Looks, w.WorstMs, (t2 - t1) * 1000.0 / System.Diagnostics.Stopwatch.Frequency));

        void SceneFor(Camera3D from, Vector3 focus, float viewM, string? picked)
        {
            _world.Haze(viewM);
            _world.ShadowReach(from, from.GlobalPosition.Y - focus.Y, viewM);
            SeenMesh.Look(from, _world.ShadowPerM);
            _buildings.See(); _locks.See(); _upgradeMarks.See(0, _buildings.Cutaway); _roofs.See();
            _crew.Draw(s.Colonists, now, _buildings.IndoorFloorY, focus, viewM, _world.Night, _roofs, 0);
            _vehicles.Draw(s, now, 0, picked, picked != null ? _route : null, picked != null ? _routeCost : null);
            Settle(_vehicles); Settle(_ships);
        }
        // where a node stands reaches the card at the end of a frame: these are wanted in the middle of one
        static void Settle(Node n) { foreach (var c in n.GetChildren()) { if (c is Node3D at) at.ForceUpdateTransform(); Settle(c); } }
    }

    /// <summary>What goes under the print: who is in it, HALE-9's words, and where the camera stood.</summary>
    Print Describe(Waiting w, Framing f, ColonySnapshot s, string file)
    {
        var people = f.People.Select(i => s.Colonists[i].Name).ToList();
        var rover = w.M.About.Contains("rover") ? s.Vehicles.Where(v => v.Aboard).OrderByDescending(AwayKm).FirstOrDefault() : null;
        if (rover?.DriverName is { } at) people = new List<string> { at }.Concat(rover.RiderNames).Distinct().ToList();
        var words = Deck.PhotoWords(s, w.M, new PhotoFacts(people, s.Buildings.FirstOrDefault(b => b.Id == w.Event)?.Name ?? "", w.E?.What ?? "",
            w.E is { Kind: LogKind.Death } d ? d.What : "", w.M.Posed == "newcomers" ? w.E?.N ?? people.Count : s.Colonists.Count(c => c.Alive), rover != null ? AwayKm(rover) : 0), _prints.Count(p => p.Moment == w.M.Id), _host.WorldSeed);
        var last = s.Log.Count > 0 ? s.Log[^1] : null;
        return new Print(file, w.M.Id, s.Sol, Deck.PhotoWhen(s), words.Title, words.Line, people, w.M.Keep,
            f.Pose.Focus.X, f.Pose.Focus.Y, f.Pose.Focus.Z, f.Pose.Distance, f.Pose.YawDeg, f.Pose.PitchDeg, f.Pose.FovDeg)
        {
            LogKind = w.E != null ? (int)w.E.Kind : -1, LogSol = w.E?.Sol ?? -1, LastKind = last != null ? (int)last.Kind : -1, LastSol = last?.Sol ?? -1,
        };
    }

    void Developed(Waiting w, Print print, string? wrong)
    {
        if (!IsInstanceValid(this) || _book == null || !IsInsideTree()) return;   // the colony has gone meanwhile
        if (wrong != null)
        {
            // another side, or the same moment in another light
            AlbumSays($"{w.M.Id}: thrown away, {wrong}");
            if (w.Tries >= AlbumGoes.Tries) { w.Tries = 0; w.NotBefore = _live.Latest.Sol + AlbumGoes.GapH * HourSols; }
            return;
        }
        AlbumSays($"{print.File}: kept: {print.Line}");
        _waiting.Remove(w);
        _book.Add(print, _live.Latest);
        _prints = _book.Of(_live.Latest);
        PrintArrived(print);
    }

    void AlbumSays(string line) { if (AlbumCheck || _args.ContainsKey("album-log")) GD.Print("album: " + line); }

    // ---- --album-check DIR (Main): the colony is run on by hand until its newest log line has its picture; the window itself is not drawn
    bool AlbumCheck => _args.ContainsKey("album-check");
    /// <summary>Does a colony's newest log line start a moment?</summary>
    public static bool AlbumWorth(ColonyHost host)
    {
        var s = host.Snapshot();
        if (s.Log.Count == 0) return false;
        var e = s.Log[^1];
        string line = "log:" + e.Kind, of = e.Kind == LogKind.Goal ? "goal:" + host.Data.Earth.Goals.FirstOrDefault(g => g.Label == e.What)?.Id
            : e.Kind == LogKind.Built && s.Log.Count(x => x.Kind == e.Kind && x.What == e.What) == 1 ? "built:" + host.Data.Buildings.Values.FirstOrDefault(d => d.Name == e.What)?.Id : line;
        return host.Data.Album.Moments.Any(m => m.When.Any(a => a == line || a == of));
    }
    public bool AlbumIdle => _book == null || _waiting.Count == 0 && _framing == null && !_eye.Busy;
    public void AlbumStep(double sols) { if (!_eye.Busy && _framing == null) _live.SkipTo(_live.Latest.Sol + sols); }
    public string AlbumWaits => string.Join(", ", _waiting.Select(w => w.M.Id));

    // ---- the album to look at: the screen (F2), the print that slides in, the way back to where one was taken
    readonly PrintShelf _shelf = new();
    AlbumScreen? _album;
    PrintCard? _printCard;
    PrintRow? _endPrints;

    void AlbumScreens()
    {
        var under = new CanvasLayer { Layer = 4 };
        AddChild(under);
        under.AddChild(_printCard = new PrintCard(_shelf));
        _printCard.Picked += p => AlbumOpen(p.File);
        var over = new CanvasLayer { Layer = 31 };   // over the end screen too
        AddChild(over);
        var theme = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = MetalPaint.ConsoleTheme(14) };
        theme.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        over.AddChild(theme);
        theme.AddChild(_album = new AlbumScreen(_shelf));
        _album.CloseWanted += AlbumShut;
        _album.GoWanted += AlbumGo;
        _end.Prints = _endPrints = new PrintRow(_shelf);
        _endPrints.Picked += p => AlbumOpen(p.File);
        _end.AlbumPressed += () => AlbumOpen(null);
        _hud.PhotoOf = e => _prints.FirstOrDefault(p => p.LogKind == (int)e.Kind && p.LogSol == e.Sol) is { } p ? "press:album:" + p.File : null;
        _hud.PrintCount = _prints.Count;
        if (!_hud.Visible) _printCard.Modulate = Colors.Transparent;   // --no-hud
    }

    void PrintArrived(Print p)
    {
        _hud.PrintCount = _prints.Count;
        _hudDirty = true;
        if (_endShown) { AlbumOnEnd(_live.Latest); return; }   // it joins the row on the end screen
        if (_album?.Open == true) return;
        _printCard?.Show(p, _book!.FileOf(p), AlbumGoes.CardS);
        SoundDesk.Current?.Ui("click", 0.5f);
    }

    void AlbumOnEnd(ColonySnapshot s) { if (_book != null) _endPrints?.Show(_prints = _book.Of(s), _book.FileOf); }

    /// <summary>Open it, at a print (its file) or the newest; F2 again closes it.</summary>
    void AlbumOpen(string? at)
    {
        if (_book == null || _album == null) return;
        if (_album.Open) { AlbumShut(); return; }
        StopPlacing();
        _hud.Tech.Close();
        if (_printCard != null) _printCard.Visible = false;
        _prints = _book.Of(_live.Latest);
        _album.Show(_prints, _book.FileOf, at);
        _rig.Frozen = true;   // the arrows turn pages now
    }

    void AlbumShut() { _album?.Close(); _rig.Frozen = _frozen; _hudDirty = true; }

    bool AlbumKey(Key k)
    {
        if (_album?.Open != true) return false;
        if (k is Key.Escape or Key.F2) { AlbumShut(); return true; }
        return _album.Key(k);
    }

    // the camera on its way to where a print was taken: from, to, how far
    (Vector3 Focus, float Dist, float Yaw, float Pitch) _flyFrom, _flyTo;
    double _fly = 1;
    const double FlyS = 1.4;

    void AlbumGo(Print p)
    {
        AlbumShut();
        _end.Visible = false;
        _rig.Follow = null;
        _rig.Lens(p.FovDeg);
        float Deg(float rad) => Mathf.RadToDeg(rad);
        _flyFrom = (_rig.Focus, _rig.Distance, Deg(_rig.Yaw), Deg(_rig.Pitch));
        float yaw = _flyFrom.Yaw + Deg(Mathf.AngleDifference(_rig.Yaw, Mathf.DegToRad(p.YawDeg)));   // the short way round
        _flyTo = (new Vector3(p.X, p.Y - OnLand.At(p.X, -p.Z), p.Z), p.Distance, yaw, p.PitchDeg);   // the rig rides on the ground itself
        _fly = 0;
    }

    void AlbumFly(double delta)
    {
        if (_fly >= 1) return;
        _fly = Math.Min(1, _fly + Math.Min(delta, 0.1) / FlyS);
        float k = Mathf.SmoothStep(0, 1, (float)_fly);
        _rig.Glide(_flyFrom.Focus.Lerp(_flyTo.Focus, k), _flyFrom.Dist * Mathf.Pow(_flyTo.Dist / _flyFrom.Dist, k), Mathf.Lerp(_flyFrom.Yaw, _flyTo.Yaw, k), Mathf.Lerp(_flyFrom.Pitch, _flyTo.Pitch, k));
    }
}
