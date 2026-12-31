using System.Threading.Tasks;
using MarsColony.Advice;
using MarsColony.Host;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// Drawing a route for a vehicle, and sending it on a survey. The mouse does all of it: a click puts a point down, a drag draws a line, a right
/// click takes the last step back, a double click or a click on the base sends it. The line to the mouse is red over ground it cannot drive.
/// Planning runs on a worker thread; a frame only draws what has changed.
/// </summary>
public partial class GameSession
{
    List<(double X, double Y)>? _route;          // the points so far (a new list at every change), null: the tool is away
    readonly List<int> _routeSteps = new();      // how many points there were before each step: what a right click goes back to
    double _routeStepM;                          // metres dragged since the last step began
    RouteCostSnap? _routeCost;
    object? _routeCostFor;
    bool _routeBusy, _surveyBusy;
    bool _routeDrag, _routeFromBase, _routeUpToo;   // the left button is down on it; it went down on the base; its release is ours though the tool is away
    ulong _routeSentMs;
    double[]? _band;                             // the line to the mouse: x0, y0, x1, y1
    Func<double, double, bool>? _canDrive;       // where it can drive, once worked out
    (string Id, int Layout) _canDriveFor;
    bool _overBase;
    const ulong DoubleClickMs = 500;

    double RouteRule(string key) => _data.VehicleRules!.Need(key);

    void OpenRoute(VehicleSnap v, ColonySnapshot s)
    {
        DropRoute();
        _route = new();
        Said?.Invoke($"{v.Name}: click or drag out where it should go · right click takes the last step back · double click, or a click on the base, sends it");
    }

    void DropRoute()
    {
        _route = null; _band = null; _routeCost = null; _routeCostFor = null; _overBase = false;
        _routeSteps.Clear();
        _routeUpToo |= _routeDrag;
        _routeDrag = false;
    }

    /// <summary>The last step back: a click's point, or the last route_undo_m of a drag. The tool stays out even with nothing left.</summary>
    void UndoRoute()
    {
        if (_route is not { Count: > 0 }) return;
        int to = _routeSteps.Count > 0 ? _routeSteps[^1] : _route.Count - 1;
        if (_routeSteps.Count > 0) _routeSteps.RemoveAt(_routeSteps.Count - 1);
        _route = _route.Take(to).ToList();
        _routeStepM = 0;
        SoundDesk.Current?.Ui("click", 0.5f);
        _hudDirty = true;
    }

    /// <summary>The route tool's left button and drag. True: taken.</summary>
    bool RouteMouse(InputEvent e)
    {
        var mb = e as InputEventMouseButton;
        if (mb?.ButtonIndex != MouseButton.Left) mb = null;
        if (mb is { Pressed: false } && _routeUpToo) { _routeUpToo = false; return true; }
        // the second half of a double click whose first half sent it already (on the base): not a pick of what stands there
        if (mb is { Pressed: true, DoubleClick: true } && _route == null && Time.GetTicksMsec() - _routeSentMs < DoubleClickMs) { _routeUpToo = true; return true; }
        if (_route == null || PickedVehicle is not { } vid || _live.Latest.Vehicles.FirstOrDefault(x => x.Id == vid) is not { } v) return false;
        bool OnWorld(Vector2 p) => p.Y > _hud.StripBottomY && p.Y < _hud.DeckTopY;
        if (mb is { Pressed: true } && OnWorld(mb.Position))
        {
            _pressAt = mb.Position;
            if (mb.DoubleClick && _route.Count > 0) { _routeDrag = true; SendRoute(v); return true; }
            _routeDrag = true; _routeStepM = 0;
            _routeFromBase = OverBase(mb.Position, v);
            if (!_routeFromBase) AddPoint(mb.Position, step: true);
            return true;
        }
        if (mb is { Pressed: false } && _routeDrag)
        {
            _routeDrag = false;
            // let go over the base with a line drawn: that is the way home
            if (_route.Count > 0 && OnWorld(mb.Position) && OverBase(mb.Position, v)) SendRoute(v);
            return true;
        }
        if (e is InputEventMouseMotion mm && _routeDrag && (mm.ButtonMask & MouseButtonMask.Left) != 0)
        {
            if (OnWorld(mm.Position) && !OverBase(mm.Position, v)) AddPoint(mm.Position, step: false);
            return true;
        }
        return false;
    }

    void AddPoint(Vector2 screen, bool step)
    {
        if (_route == null || _route.Count >= (int)RouteRule("route_max_points") || GroundAt(screen) is not { } g) return;
        double far = _route.Count > 0 ? Math.Sqrt((g.X - _route[^1].X) * (g.X - _route[^1].X) + (g.Y - _route[^1].Y) * (g.Y - _route[^1].Y)) : double.MaxValue;
        if (!step)
        {
            if (far < RouteRule("route_point_spacing_m")) return;
            // a drag out from the base begins its first step here; a long one is a step every route_undo_m
            _routeStepM += _route.Count > 0 ? far : 0;
            step = _route.Count == 0 || _routeStepM >= RouteRule("route_undo_m");
        }
        if (step) { _routeSteps.Add(_route.Count); _routeStepM = 0; }
        _route = new List<(double X, double Y)>(_route) { g };
        _hudDirty = true;
    }

    /// <summary>Is the mouse on the base the vehicle comes home to: one of its buildings, or a little beside it?</summary>
    bool OverBase(Vector2 screen, VehicleSnap v)
    {
        if (GroundAt(screen) is not { } g) return false;
        var s = _live.Latest;
        string? site = s.Buildings.FirstOrDefault(b => b.Id == v.HomePad)?.Site;
        double near = RouteRule("route_base_m");
        foreach (var b in s.Buildings) if ((site == null || b.Site == site) && b.Box.Holds(g.X, g.Y, near)) return true;
        return false;
    }

    void SendRoute(VehicleSnap v)
    {
        if (_route is not { Count: > 0 } r) { DropRoute(); return; }
        _live.Order(new VehicleRouteOrder(v.Id, VehicleRouteOrder.Encode(r)));
        if (ReferenceEquals(_routeCostFor, r) && _routeCost is { Ok: true } known) Off(known);
        else
        {
            // sent the moment its last point was put down: the numbers follow
            var (data, world, s) = (_data, _host.World, _live.Latest);
            Task.Run(() =>
            {
                RouteCostSnap c;
                try { c = ColonyHost.RouteCost(data, world, s, v.Id, r); } catch (Exception) { c = RouteCostSnap.None; }
                Callable.From(() => Off(c)).CallDeferred();
            });
        }
        void Off(RouteCostSnap c) { Said?.Invoke(Deck.RouteSent(v, c, false)); _vehicles.Sent(v.Id, c.Path); }
        _routeSentMs = Time.GetTicksMsec();
        DropRoute();
        _hudDirty = true;
    }

    /// <summary>The Survey button: straight off round the nearest orbital hint nobody has settled. In the dark, or too late to be back,
    /// it is drawn at once and leaves at first light. One it could not be back from even then is only drawn, for the player to look at.</summary>
    void SendSurvey(string vid, ColonySnapshot s, int hint = -1)
    {
        if (_surveyBusy) return;
        _surveyBusy = true;
        DropRoute();
        var data = _data; var world = _host.World;
        Task.Run(() =>
        {
            (List<(double X, double Y)> Loop, RouteCostSnap Cost)? go = null; string no = "";
            try { go = ColonyHost.Survey(data, world, s, vid, hint); if (go == null) no = ColonyHost.NoSurveyWords(data, world, s, vid); }
            catch (Exception x) { no = x.Message; }
            Callable.From(() =>
            {
                _surveyBusy = false;
                if (_live.Latest.Vehicles.FirstOrDefault(x => x.Id == vid) is not { } v) return;
                if (go is not { } w) Said?.Invoke($"{v.Name}: {no}");
                else if (w.Cost.Fits)
                {
                    _live.Order(new VehicleRouteOrder(vid, VehicleRouteOrder.Encode(w.Loop)));
                    if (w.Cost.Morning) _live.Order(new VehicleMorningOrder(vid));
                    _vehicles.Sent(vid, w.Cost.Path);
                    Said?.Invoke(Deck.RouteSent(v, w.Cost, true));
                }
                else if (hint >= 0 || PickedVehicle == vid)
                {
                    if (hint >= 0) Select("veh:" + vid);
                    _route = w.Loop; _routeSteps.Clear(); _routeSteps.AddRange(Enumerable.Range(0, w.Loop.Count));
                    Said?.Invoke($"{v.Name}: the next hint is a hard drive · have a look: double click sends it, Esc puts it away");
                }
                _hudDirty = true;
            }).CallDeferred();
        });
    }

    void KeepSurveying(VehicleSnap v, bool on, ColonySnapshot s)
    {
        _live.Order(KeepSurveyOrder.For(_data, v.Id, on, s.SolS));
        Said?.Invoke(on ? $"{v.Name}: looks for ice by itself · by day it goes round the orbital hints, one after the other, and comes home between them"
            : $"{v.Name}: no longer looks for ice by itself{(v.Trip == VehicleTrip.Survey ? " · it finishes this one" : "")}");
    }

    void ComeHome(VehicleSnap v, ColonySnapshot s)
    {
        if (v.KeepSurvey) _live.Order(KeepSurveyOrder.For(_data, v.Id, false, s.SolS));   // or it would be off again within the hour
        _live.Order(new VehicleHomeOrder(v.Id));
        DropRoute();
        Said?.Invoke($"{v.Name}: {(v.Docked && !v.Moving ? "its trip is called off, it stays home" : "coming home")}{(v.KeepSurvey ? " · it no longer looks for ice by itself" : "")}");
    }

    /// <summary>The route card's numbers for the route being drawn: worked out off the frame (a plan takes tens of ms), the newest draft wins.</summary>
    void RouteCard(ColonySnapshot s)
    {
        if (_route == null) return;
        if (PickedVehicle is not { } vid) { DropRoute(); return; }
        if (_canDriveFor != (vid, s.LayoutVersion))
        {
            var key = _canDriveFor = (vid, s.LayoutVersion);
            var (d0, w0) = (_data, _host.World);
            Task.Run(() =>
            {
                Func<double, double, bool>? can = null;
                try { can = ColonyHost.CanDrive(d0, w0, s, vid); } catch (Exception x) { GD.PushWarning(x.Message); }
                Callable.From(() => { if (_canDriveFor == key) _canDrive = can; }).CallDeferred();
            });
        }
        if (_route.Count == 0) { _routeCost = null; _routeCostFor = _route; return; }
        if (ReferenceEquals(_routeCostFor, _route) || _routeBusy) return;
        var draft = _route; var data = _data; var world = _host.World;
        _routeBusy = true;
        Task.Run(() =>
        {
            RouteCostSnap c;
            try { c = ColonyHost.RouteCost(data, world, s, vid, draft); } catch (Exception) { c = RouteCostSnap.None; }
            Callable.From(() => { _routeBusy = false; if (ReferenceEquals(draft, _route)) { _routeCost = c; _routeCostFor = draft; _hudDirty = true; } }).CallDeferred();
        });
    }

    /// <summary>The line from the last point (or the vehicle) to the mouse, moved when the mouse has.</summary>
    void RouteBand(ColonySnapshot s, double now)
    {
        if (_route == null || PickedVehicle is not { } vid || s.Vehicles.FirstOrDefault(x => x.Id == vid) is not { } v) { _band = null; return; }
        bool world = !_frozen && _mouse.Y > _hud.StripBottomY && _mouse.Y < _hud.DeckTopY && GetViewport().GuiGetHoveredControl() is not { MouseFilter: Control.MouseFilterEnum.Stop };
        if (!world || GroundAt(_mouse) is not { } g) { _band = null; _overBase = false; return; }
        var p = v.PoseAt(now);
        var (x, y) = _route.Count > 0 ? _route[^1] : (p.X, p.Y);
        if (_band is { } b && Math.Abs(b[0] - x) + Math.Abs(b[1] - y) + Math.Abs(b[2] - g.X) + Math.Abs(b[3] - g.Y) < 0.5) return;
        _overBase = OverBase(_mouse, v);
        _band = new[] { x, y, g.X, g.Y };
    }

    /// <summary>The words by the pointer while a route is drawn.</summary>
    OrderIntent? RouteIntent(ColonySnapshot s)
        => _route == null || _band is not { } b || s.Vehicles.FirstOrDefault(x => x.Id == PickedVehicle) is not { } v ? null
            : Deck.RouteWords(v, ReferenceEquals(_routeCostFor, _route) ? _routeCost : null, _route.Count, _overBase, _canDrive?.Invoke(b[2], b[3]) ?? true);
}
