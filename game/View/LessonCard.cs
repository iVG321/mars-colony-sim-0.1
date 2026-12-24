using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// HALE-9's first lessons, one card at a time under the top strip's left end. A lesson goes when the player has done what it asks (it says
/// so for a moment) or presses Next; Skip all ends them. What is learnt is kept in the settings file, not in the save.
/// </summary>
public sealed partial class LessonCard : Control
{
    readonly ConsoleWindow _win = new("HALE-9", closes: false, padding: 12);
    readonly Label _head = new(), _body = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart };
    readonly Button _next = new() { Text = "Next", FocusMode = FocusModeEnum.None }, _skip = new() { Text = "Skip all", FocusMode = FocusModeEnum.None }, _do = new() { FocusMode = FocusModeEnum.None };
    string? _press;
    /// <summary>The lesson's own button: a console key's id.</summary>
    public event Action<string>? Pressed;
    readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    Dictionary<string, int>? _before;
    string? _id;
    double _doneAt = -1;
    const double DoneShowS = 1.4;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        AddChild(_win);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        _win.Put(box);
        _head.AddThemeFontOverride("font", MetalPaint.Bold);
        _head.AddThemeFontSizeOverride("font_size", 16);
        _head.AddThemeColorOverride("font_color", MetalPaint.Amber);
        _body.AddThemeFontSizeOverride("font_size", 14);
        _body.AddThemeColorOverride("font_color", MetalPaint.Ink);
        _body.CustomMinimumSize = new Vector2(330, 0);
        box.AddChild(_head);
        box.AddChild(_body);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 8);
        _skip.TooltipText = "No more lessons. The menu's settings bring them back";
        _skip.CustomMinimumSize = new Vector2(84, 28); _next.CustomMinimumSize = new Vector2(84, 28);
        _do.CustomMinimumSize = new Vector2(84, 28);
        row.AddChild(_skip); row.AddChild(_do); row.AddChild(_next);
        box.AddChild(row);
        _next.Pressed += () => { if (_id != null) Learn(_id); };
        _do.Pressed += () => { if (_press != null) Pressed?.Invoke(_press); };
        _skip.Pressed += () => { GameSettings.SetLessons(false); Visible = false; };
    }

    /// <summary>The player did something a lesson may wait for.</summary>
    public void Saw(string what) { if (Visible) _seen.Add(what); }

    void Learn(string id) { GameSettings.Learnt(id); _id = null; _doneAt = -1; _seen.Clear(); _next.Text = "Next"; }

    /// <summary>A few times a second: the lesson that is up, or none.</summary>
    public void Refresh(ColonySnapshot s, GameData data, float top)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        _before ??= s.Buildings.GroupBy(b => b.Kind).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        if (_doneAt >= 0 && now - _doneAt > DoneShowS && _id != null) Learn(_id);
        if (!GameSettings.Lessons || Deck.Lesson(s, data, GameSettings.LessonsLearnt, Visible ? _id : null) is not { } up) { Visible = false; return; }
        var (l, n) = up;
        Visible = true;
        if (l.Id != _id)
        {
            _id = l.Id; _doneAt = -1; _seen.Clear();
            _before = s.Buildings.GroupBy(b => b.Kind).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            _head.Text = l.Title; _body.Text = l.Text;
            int row = data.Lessons.Count(d => d.When == null);
            _win.Note = n > 0 ? $"{n} of {row}" : "";
            _next.Text = n == 0 || n == row ? "Good" : "Next";
            _skip.Visible = n > 0;
            (_press, _do.Text, _do.Visible) = (l.Press, l.Verb ?? "", l.Press != null && l.Verb != null);
        }
        if (_doneAt < 0 && Deck.LessonDone(l, s, _seen, _before)) { _doneAt = now; _next.Text = "Done"; }
        _win.Size = _win.GetCombinedMinimumSize();
        Position = new Vector2(14, top + 26);
    }
}
