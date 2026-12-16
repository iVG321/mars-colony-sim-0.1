using System.Diagnostics;
using System.Globalization;
using System.IO;
using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// One running game (ARCHITECTURE.md section 1, the View): reads snapshots through the Host and sends orders to Plan. The colony
/// runs on its own thread (LiveColony); this node only draws the newest snapshot and places the colonists between ticks. The
/// screen is the mission control console (Hud): it refreshes a few times a second from the snapshot, the forecast and Advice.
/// Main makes one per game (and a frozen one behind the start menu) and frees it when the game ends.
///
/// Switches it reads (after --): --skip-to SOL, --speed 0-4, --select ID (a building id, or crew:N), --order bump:ID:+1 (up) or
/// -1 (down),off:ID, --cam base|wide|top|colony|block, --roofs on|off, --overlay power|air, --tab colony|needs|goals, --more, --perf on|off.
/// </summary>
public partial class GameSession : Node3D
{
    /// <summary>Esc with nothing to close: the pause menu.</summary>
    public event Action? MenuWanted;
    /// <summary>A line for the toast ("Slowed to 1x: ...").</summary>
    public event Action<string>? Said;

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly double[] Ladder = { 0, 1, 3, 6, 10 };
    static readonly string[] Cams = { "base", "wide", "top", "colony" };
    const double TicksPerSecondAt1x = 1.0; // 1x: one 60 s tick per real second, a sol in about 25 minutes
    const double HudEveryS = 0.25;         // the console's words refresh this often (the clock every snapshot)

    readonly ColonyHost _host;
    readonly Dictionary<string, string> _args;
    readonly string? _autosavePath;
    readonly bool _backdrop;
    LiveColony _live = null!;
    GameData _data = null!;
    WorldLayer _world = null!;
    BuildingLayer _buildings = null!;
    CrewLayer _crew = null!;
    CameraRig _rig = null!;
    Hud _hud = null!;
    Node3D _marker = null!;
    Label3D _nameTag = null!;
    ColonySnapshot? _shown;
    Rect2 _rect;
    int _speedIndex = 1, _lastRunning = 1, _cam;
    string? _selected;           // building id, or "crew:N"
    string? _overlay;            // power, air
    bool _moreOpen;
    double _horizon, _hudAt = double.NegativeInfinity;
    bool _hudDirty = true;
    HashSet<string>? _warned;   // the warning and critical rows already seen, for auto-slow
    bool _frozen;
    double _autosaveSeen = -1;
    double _viewMs, _frameMsAvg, _hudMs;
    Vector2 _pressAt;
    bool _roofsPinned;
    const float RoofsOffBelowM = 60f;

    /// <param name="backdrop">Behind the start menu: no console, no sim thread.</param>
    public GameSession(ColonyHost host, Dictionary<string, string> args, string? autosavePath, int speedIndex, bool backdrop = false)
    {
        _host = host; _args = args; _autosavePath = autosavePath; _speedIndex = speedIndex; _backdrop = backdrop;
        _lastRunning = Math.Max(1, speedIndex);
    }

    public LiveColony Live => _live;
    public int SpeedIndex => _speedIndex;

    /// <summary>Under a menu: hears no keys or clicks, the camera holds still.</summary>
    public bool Frozen
    {
        get => _frozen;
        set { _frozen = value; if (_rig != null) _rig.Frozen = value; }
    }

    public override void _Ready()
    {
        var args = _args;
        var host = _host;
        _data = host.Data;
        _horizon = host.CrewCount > 50 ? 2 : 30;
        _live = new LiveColony(host, TicksPerSecondAt1x, _horizon, autosavePath: _autosavePath);
        if (args.TryGetValue("skip-to", out var skip)) _live.SkipTo(double.Parse(skip, Inv));
        if (args.TryGetValue("order", out var orders))
            foreach (var o in orders.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = o.Split(':');
                // bump:ID:+1 is one band up (higher priority), like the card's Band up; the order counts in band steps down
                if (p[0] == "bump") _live.Order(new BumpOrder(p[1], -int.Parse(p[2], Inv)));
                else if (p[0] == "off") _live.Order(new SwitchOrder(p[1], false));
                else if (p[0] == "eva") _live.Order(new EvaOrder(p[1]));
            }
        _selected = args.TryGetValue("select", out var sel) ? sel : null;
        if (args.TryGetValue("overlay", out var ov) && ov is "power" or "air") _overlay = ov;
        _moreOpen = args.ContainsKey("more");

        var s = _live.Latest;
        _rect = Bounds(s);
        _world = new WorldLayer();
        AddChild(_world);
        _world.Build(_rect);
        _buildings = new BuildingLayer();
        AddChild(_buildings);
        _buildings.RememberHeights(_data);
        _buildings.Build(s, _data);
        if (args.TryGetValue("roofs", out var roofs)) { _roofsPinned = true; _buildings.SetCutaway(roofs == "off"); }
        _crew = new CrewLayer();
        AddChild(_crew);
        _rig = new CameraRig();
        AddChild(_rig);
        string cam = args.TryGetValue("cam", out var cm) ? cm : "base";
        _cam = Math.Max(0, Array.IndexOf(Cams, cam));
        Frame(cam);
        _rig.MaxDistance = Mathf.Max(2500f, Mathf.Max(_rect.Size.X, _rect.Size.Y) * 2);
        _marker = Marker();
        AddChild(_marker);
        _nameTag = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = 0.008f, OutlineSize = 10, NoDepthTest = true, Visible = false, Modulate = new Color(1, 0.95f, 0.7f) };
        AddChild(_nameTag);

        _hud = new Hud();
        _hud.Setup(_data);
        AddChild(_hud);
        _hud.PerfShown = args.TryGetValue("perf", out var perf) ? perf != "off" : host.CrewCount > 50;
        if (args.TryGetValue("tab", out var tab) && tab is "colony" or "needs" or "goals") _hud.SetTab(tab);
        _hud.SpeedPicked += i => SetSpeed(i);
        _hud.KeyPressed += Press;
        _hud.NeedPicked += id => Select(id);
        _hud.MapPicked += xy => _rig.Focus = new Vector3(xy.X, 0, -xy.Y);
        _rig.Frozen = _frozen;
        if (_backdrop)
        {
            _hud.Visible = false;
            _speedIndex = 0;
        }
        SetSpeed(_speedIndex);
        if (!_backdrop) _live.Start();
    }

    void Frame(string cam)
    {
        if (cam == "wide") _rig.Frame(new Vector3(3, 0, -6), 75, -28, 40);
        else if (cam == "colony") _rig.Frame(new Vector3(_rect.GetCenter().X, 0, -_rect.GetCenter().Y), Mathf.Max(_rect.Size.X, _rect.Size.Y) * 0.75f + 80, -20, 50);
        else if (cam == "block") _rig.Frame(new Vector3(60, 0, -60), 210, -25, 38);
        else if (cam == "menu") _rig.Frame(new Vector3(36, 0, 12), 80, -28, 32);   // the start menu: the base left of the menu card
        else if (cam == "top") _rig.Frame(new Vector3(2, 0, -10), 95, 0, 80);
        else _rig.Frame(new Vector3(0, 0, -3), 38, -32, 34);
    }

    public void SetSpeed(int i)
    {
        _speedIndex = i;
        if (i > 0) _lastRunning = i;
        _live.Speed = Ladder[i];
        _hud?.Speed(i);
    }

    /// <summary>A keycap, a lever or its hotkey.</summary>
    void Press(string id)
    {
        var s = _live.Latest;
        var b = _selected != null && !_selected.StartsWith("crew:", StringComparison.Ordinal) ? s.Buildings.FirstOrDefault(x => x.Id == _selected) : null;
        var sel = SelectionOf(s);
        switch (id)
        {
            case "up": if (b != null && sel.CanUp) _live.Order(new BumpOrder(b.Id, -1)); break;
            case "down": if (b != null && sel.CanDown) _live.Order(new BumpOrder(b.Id, +1)); break;
            case "switch": if (b != null && b.Switchable) _live.Order(new SwitchOrder(b.Id, b.Off)); break;
            case "more": if (!sel.None) _moreOpen = !_moreOpen; break;
            case "home": if (sel.Colonist is { } c) Select(c.HomeId); break;
            case "power": case "air": _overlay = _overlay == id ? null : id; _shown = null; break;
            case "roofs": _roofsPinned = true; _buildings.SetCutaway(!_buildings.Cutaway); break;
            case "camera": _cam = (_cam + 1) % Cams.Length; Frame(Cams[_cam]); break;
            case "fit": Frame("colony"); break;
            case "build": break;   // a disabled slot until building exists
            default:
                if (id.StartsWith("tab:", StringComparison.Ordinal)) { _selected = null; _moreOpen = false; _hud.SetTab(id[4..]); }
                break;
        }
        _hudDirty = true;
    }

    public override void _Process(double delta)
    {
        long t0 = Stopwatch.GetTimestamp();
        var s = _live.Latest;
        if (!ReferenceEquals(s, _shown))
        {
            _shown = s;
            _world.Apply(s);
            _buildings.Apply(s, _world.Night);
            _buildings.CabinLights(s, _world.Night);
            _buildings.Labels(s, Tags(s));
            _hud.Clock(s);
        }
        _world.Haze(_rig.Distance);
        // roofs come off when the camera is close (to see the crew inside), until R pins them
        if (!_roofsPinned && (_rig.Distance < RoofsOffBelowM) != _buildings.Cutaway) _buildings.SetCutaway(_rig.Distance < RoofsOffBelowM);
        double now = _live.TimeNowS;
        _crew.Draw(s.Colonists, now, _buildings.IndoorFloorY);
        PlaceMarker(s, now);
        double wall = Time.GetTicksMsec() / 1000.0;
        if (_hudDirty || wall - _hudAt >= HudEveryS)
        {
            long h0 = Stopwatch.GetTimestamp();
            _hudDirty = false;
            _hudAt = wall;
            _hud.Refresh(s, _live.Forecast, SelectionOf(s), _overlay, _buildings.Cutaway, CameraGround(), now);
            _hudMs = (Stopwatch.GetTimestamp() - h0) * 1000.0 / Stopwatch.Frequency;
            if (!_backdrop) AutoSlow(_hud.Needs);
        }
        if (_live.LastAutosave is { } auto && auto.Sol != _autosaveSeen)
        {
            _autosaveSeen = auto.Sol;
            GD.Print(auto.Error != null ? $"autosave at sol {auto.Sol:0.00} failed: {auto.Error}"
                : string.Format(Inv, "autosave at sol {0:0.00}: {1:0} KB, sim thread {2:0.00} ms (copy), write {3:0.0} ms (pool thread)", auto.Sol, auto.Cost.Bytes / 1024.0, auto.Cost.CopyMs, auto.Cost.WriteMs));
            if (auto.Error != null) Said?.Invoke("Autosave failed: " + auto.Error);
        }
        _viewMs = _viewMs * 0.95 + (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency * 0.05;
        _frameMsAvg = _frameMsAvg * 0.95 + delta * 1000 * 0.05;
        if (Engine.GetFramesDrawn() % 10 == 0)
        {
            double fps = Engine.GetFramesPerSecond();
            double simPerFrame = fps > 0 ? _live.BusyMsPerSecond / fps : 0;
            _hud.Perf(string.Format(Inv,
                "Sim thread: {0:0.000} ms/tick, {1:0.0} ticks/s, snapshot {2:0.00} ms, busy {3:0.0} ms/s = {4:0.00} ms per frame   forecast {5:0.0} s for {6:0} sols\n" +
                "View: {7:0} fps, frame {8:0.0} ms, view work {9:0.00} ms (console refresh {10:0.00} ms, 4 a second)   {11} colonists, {12} buildings",
                _live.MsPerTick, _live.TicksPerSecond, _live.MsPerSnapshot, _live.BusyMsPerSecond, simPerFrame, _live.ForecastSeconds, _horizon,
                fps, _frameMsAvg, _viewMs, _hudMs, s.Colonists.Count, s.Buildings.Count));
        }
    }

    /// <summary>Auto-slow (a setting, on by default, the old game's rule): a warning or critical row in Needs you that was not
    /// there before drops 6x and 10x to 1x. Rows are known by their building, or their strip cell and tone.</summary>
    void AutoSlow(IReadOnlyList<Need> needs)
    {
        var now = new HashSet<string>(StringComparer.Ordinal);
        Need? fresh = null;
        foreach (var n in needs)
        {
            if (n.Tone < Tone.Warning) continue;
            string key = (n.BuildingId ?? n.Cell) + "|" + n.Tone;
            now.Add(key);
            if (_warned != null && !_warned.Contains(key)) fresh ??= n;
        }
        _warned = now;
        if (fresh == null || !GameSettings.AutoSlow || _speedIndex <= GameSettings.SlowAboveIndex) return;
        SetSpeed(GameSettings.SlowToIndex);
        Said?.Invoke($"Slowed to {Ladder[GameSettings.SlowToIndex]:0}x: {fresh.Title}");
    }

    public string PerfLine() => string.Format(Inv, "sim {0:0.000} ms/tick, {1:0.0} ticks/s, snapshot {2:0.00} ms, busy {3:0.0} ms/s; view {4:0} fps, frame {5:0.0} ms, view work {6:0.00} ms, console refresh {7:0.00} ms",
        _live.MsPerTick, _live.TicksPerSecond, _live.MsPerSnapshot, _live.BusyMsPerSecond, Engine.GetFramesPerSecond(), _frameMsAvg, _viewMs, _hudMs);

    /// <summary>"Sol 12  06:00", for the pause menu.</summary>
    public string ClockText()
    {
        var s = _live.Latest;
        int sol = (int)Math.Floor(s.Sol);
        return string.Format(Inv, "Sol {0}  {1:00}:{2:00}", sol, Math.Floor(s.LocalHour), Math.Floor(s.LocalHour % 1 * 60));
    }

    /// <summary>The words over the models: with an overlay on, its tag on every building; else the why line of cut or switched-off ones. Small colonies only.</summary>
    Dictionary<string, string> Tags(ColonySnapshot s)
    {
        var lines = new Dictionary<string, string>(StringComparer.Ordinal);
        if (s.Buildings.Count > 60) return lines;
        if (_overlay == "power")
        {
            foreach (var b in s.Buildings) lines[b.Id] = Deck.PowerTag(b);
            return lines;
        }
        if (_overlay == "air")
        {
            var air = s.Air.ToDictionary(a => a.Site, StringComparer.Ordinal);
            foreach (var b in s.Buildings) if (Deck.AirTag(s, b, air) is { } t) lines[b.Id] = t;
            return lines;
        }
        var cutIds = new HashSet<string>(s.Cuts.Select(x => x.BuildingId), StringComparer.Ordinal);
        foreach (var (b, line) in Why.Lines(s))
            if (b.Off || b.WornOut || cutIds.Contains(b.Id)) lines[b.Id] = ShortLabel(b, line);
        return lines;
    }

    Selection SelectionOf(ColonySnapshot s)
    {
        if (_selected == null) return default;
        if (_selected.StartsWith("crew:", StringComparison.Ordinal))
        {
            int i = int.Parse(_selected[5..], Inv);
            return i >= 0 && i < s.Colonists.Count ? new Selection(null, s.Colonists[i], false, false, null, _moreOpen) : default;
        }
        var b = s.Buildings.FirstOrDefault(x => x.Id == _selected);
        if (b == null) return default;
        var bands = s.Bands;
        int max = _data.Spine.BumpBands;
        int at = b.BumpedBand != null ? Array.IndexOf(bands, b.BumpedBand) : -1;
        bool canUp = at > 1 && b.Bump > -max, canDown = at >= 1 && at < bands.Length - 1 && b.Bump < max;
        return new Selection(b, null, canUp, canDown, b.Switchable ? !b.Off : null, _moreOpen);
    }

    /// <summary>Where the corners of the world view (between the strip and the console) meet the ground, in sim x, y, for the minimap's frame.</summary>
    Vector2[] CameraGround()
    {
        var cam = _rig.Camera;
        var size = GetViewport().GetVisibleRect().Size;
        float top = _hud.StripBottomY, bottom = _hud.DeckTopY;
        var corners = new[] { new Vector2(0, top), new Vector2(size.X, top), new Vector2(size.X, bottom), new Vector2(0, bottom) };
        var pts = new Vector2[4];
        float far = _rig.Distance * 4;
        for (int i = 0; i < 4; i++)
        {
            var from = cam.ProjectRayOrigin(corners[i]);
            var dir = cam.ProjectRayNormal(corners[i]);
            float t = dir.Y < -1e-3f ? Mathf.Min(-from.Y / dir.Y, far) : far;
            var g = from + dir * t;
            pts[i] = new Vector2(g.X, -g.Z);
        }
        return pts;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_frozen) return;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            switch (k.Keycode)
            {
                case Key.Space: SetSpeed(_speedIndex == 0 ? _lastRunning : 0); break;
                case Key.Key1: SetSpeed(1); break;
                case Key.Key2: SetSpeed(2); break;
                case Key.Key3: SetSpeed(3); break;
                case Key.Key4: SetSpeed(4); break;
                case Key.R: Press("roofs"); break;
                case Key.P: Press("power"); break;
                case Key.O: Press("air"); break;
                case Key.Pageup: Press("up"); break;
                case Key.Pagedown: Press("down"); break;
                case Key.X: Press("switch"); break;
                case Key.M: Press("more"); break;
                case Key.H: Press("home"); break;
                case Key.Tab: Press("camera"); break;
                case Key.C: Press("tab:colony"); break;
                case Key.N: Press("tab:needs"); break;
                case Key.G: Press("tab:goals"); break;
                case Key.F1: _hud.ToggleKeys(); break;
                case Key.F3: _hud.PerfShown = !_hud.PerfShown; break;
                case Key.Escape:
                    if (_selected != null || _moreOpen) { _selected = null; _moreOpen = false; _hudDirty = true; }
                    else MenuWanted?.Invoke();
                    break;
            }
        }
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed) _pressAt = mb.Position;
            else if (mb.Position.DistanceTo(_pressAt) < 6) Pick(mb.Position);
        }
    }

    void Pick(Vector2 screen)
    {
        var cam = _rig.Camera;
        var from = cam.ProjectRayOrigin(screen);
        var dir = cam.ProjectRayNormal(screen);
        var s = _live.Latest;
        double now = _live.TimeNowS;
        // colonists first: the nearest one to the ray, within a body's width
        int best = -1; float bestD = 0.9f;
        for (int i = 0; i < s.Colonists.Count; i++)
        {
            var p = CrewLayer.Place(s.Colonists[i], now, _buildings.IndoorFloorY).Origin + new Vector3(0, 0.9f, 0);
            float along = (p - from).Dot(dir);
            if (along <= 0) continue;
            float d = (from + dir * along).DistanceTo(p);
            if (d < bestD) { bestD = d; best = i; }
        }
        if (best >= 0) { Select($"crew:{best}"); return; }
        if (Mathf.Abs(dir.Y) < 1e-4f) return;
        // buildings: where the ray meets the ground, the smallest footprint that holds it (with a little margin)
        float tHit = -from.Y / dir.Y;
        if (tHit <= 0) return;
        var g = from + dir * tHit;
        double x = g.X, y = -g.Z;
        BuildingSnap? hit = null;
        foreach (var b in s.Buildings)
            if (Math.Abs(x - b.X) <= b.HalfX + 0.6 && Math.Abs(y - b.Y) <= b.HalfY + 0.6 && (hit == null || b.HalfX * b.HalfY < hit.HalfX * hit.HalfY)) hit = b;
        if (hit != null) Select(hit.Id);
        else { _selected = null; _moreOpen = false; _hudDirty = true; }
    }

    void Select(string id)
    {
        _selected = id;
        _hudDirty = true;
    }

    void PlaceMarker(ColonySnapshot s, double now)
    {
        _marker.Visible = false; _nameTag.Visible = false;
        if (_selected == null) return;
        if (_selected.StartsWith("crew:", StringComparison.Ordinal))
        {
            int i = int.Parse(_selected[5..], Inv);
            if (i < 0 || i >= s.Colonists.Count) return;
            var p = CrewLayer.Place(s.Colonists[i], now, _buildings.IndoorFloorY).Origin;
            _marker.Visible = true;
            _marker.Transform = new Transform3D(Basis.FromScale(new Vector3(0.7f, 1, 0.7f)), p + new Vector3(0, 0.03f, 0));
            _nameTag.Visible = true;
            _nameTag.Text = s.Colonists[i].Name;
            _nameTag.Position = p + new Vector3(0, 2.2f, 0);
            return;
        }
        var b = s.Buildings.FirstOrDefault(x => x.Id == _selected);
        if (b == null) return;
        _marker.Visible = true;
        _marker.Transform = new Transform3D(Basis.FromScale(new Vector3((float)b.HalfX + 0.5f, 1, (float)b.HalfY + 0.5f)), new Vector3((float)b.X, 0.05f, (float)-b.Y));
    }

    /// <summary>A unit square frame on the ground (scaled to the selection), unshaded so it reads at night.</summary>
    static Node3D Marker()
    {
        var n = new Node3D();
        var mat = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.85f, 0.3f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        foreach (var (pos, size) in new[] { (new Vector3(0, 0, -1), new Vector3(2.04f, 0.04f, 0.06f)), (new Vector3(0, 0, 1), new Vector3(2.04f, 0.04f, 0.06f)),
                                             (new Vector3(-1, 0, 0), new Vector3(0.06f, 0.04f, 2.04f)), (new Vector3(1, 0, 0), new Vector3(0.06f, 0.04f, 2.04f)) })
            n.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = pos, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return n;
    }

    /// <summary>"T1 base: Beds off, battery under homes floor": the why line's part, state and first reason, for a label over
    /// the model. The part stays in: a building whose bunks dropped is not a building that is off.</summary>
    static string ShortLabel(BuildingSnap b, string why)
    {
        int colon = why.IndexOf(": ", StringComparison.Ordinal);
        if (colon < 0 || !why.StartsWith(b.Name, StringComparison.Ordinal)) return b.Name;
        string head = why[b.Name.Length..colon].Trim(), reason = why[(colon + 2)..];
        int paren = reason.IndexOf(" (", StringComparison.Ordinal);
        if (paren > 0) reason = reason[..paren];
        if (head.StartsWith('(')) head = head[1..].Replace(")", "");   // "(Beds) at 38%" -> "Beds at 38%"
        if (b.Parts.Count > 1 && !b.Off && !b.WornOut) reason += "; the rest runs";
        return $"{b.Name}: {head}, {reason}";
    }

    static Rect2 Bounds(ColonySnapshot s)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var b in s.Buildings)
        {
            x0 = Mathf.Min(x0, (float)(b.X - b.HalfX)); x1 = Mathf.Max(x1, (float)(b.X + b.HalfX));
            y0 = Mathf.Min(y0, (float)(b.Y - b.HalfY)); y1 = Mathf.Max(y1, (float)(b.Y + b.HalfY));
        }
        return new Rect2(x0, y0, x1 - x0, y1 - y0);
    }

    public override void _ExitTree() => _live?.Dispose();
}
