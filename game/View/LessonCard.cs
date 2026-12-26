using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>
/// HALE-9's first lessons, one at a time on his one card (HaleCard.cs). A lesson goes when the player has done what it asks (it says
/// so for a moment) or presses Next; Skip all ends them. What is learnt is kept in the settings file, not in the save.
/// </summary>
public sealed class LessonCard
{
    readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    Dictionary<string, int>? _before;
    string? _id;
    double _doneAt = -1;
    const double DoneShowS = 1.4;

    /// <summary>The lesson for the card now, or null: none left, or lessons are off.</summary>
    public HaleTalk? Now { get; private set; }
    /// <summary>The card shows it (real trouble takes the card, and the lesson waits).</summary>
    public bool Visible { get; set; }

    /// <summary>The player did something a lesson may wait for.</summary>
    public void Saw(string what) { if (Visible) _seen.Add(what); }

    /// <summary>One of the card's own buttons.</summary>
    public void Press(string id)
    {
        if (id == "talk:skip") { GameSettings.SetLessons(false); Now = null; }
        else if (_id != null) Learn(_id);
    }

    void Learn(string id) { GameSettings.Learnt(id); _id = null; _doneAt = -1; _seen.Clear(); Now = null; }

    /// <summary>A few times a second: which lesson is up.</summary>
    public void Refresh(ColonySnapshot s, GameData data, Voice voice)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        _before ??= Kinds(s);
        if (_doneAt >= 0 && now - _doneAt > DoneShowS && _id != null) Learn(_id);
        if (!GameSettings.Lessons || Deck.Lesson(s, data, GameSettings.LessonsLearnt, _id, voice) is not { } l) { Now = null; return; }
        if (l.Id != _id) { _id = l.Id; _doneAt = -1; _seen.Clear(); _before = Kinds(s); }
        if (_doneAt < 0 && Deck.LessonDone(l, s, _seen, _before)) _doneAt = now;
        Now = new HaleTalk("lesson:" + l.Id, "", l.Title, l.Text, l.Verb, l.Press, _doneAt >= 0 ? "Done" : "Good", l.First ? "Skip all" : null);
    }

    static Dictionary<string, int> Kinds(ColonySnapshot s) => s.Buildings.GroupBy(b => b.Kind).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
}
