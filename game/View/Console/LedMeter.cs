using MarsColony.Advice;

namespace MarsColony.View;

/// <summary>
/// The console's one meter: a row of small lamps in a sunk slot, each lit from inside by an old bulb. The whole of it is green, amber or red by its level
/// (data/console.json "led"); progress and plain amounts stay one calm colour. Lying down beside a number, or standing up. Two ways to use it: as a control of its own
/// (this class, for a panel made of nodes), or a <see cref="LedBoard"/> laid over a panel that draws its own rows.
/// </summary>
public sealed partial class LedMeter : Control
{
    readonly LedBoard _board = new();
    public bool Standing { get; init; }
    double _share; Meter _run; Tone _tone;

    // a panel that is built anew throws its meters away and makes them again: the next one goes on from where this one's bulbs were
    static LedBoard.Bar? _left;
    static ulong _leftMs;

    public LedMeter()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_board);
        Resized += QueueRedraw;
        TreeExiting += () => (_left, _leftMs) = (_board.Of(""), Time.GetTicksMsec());
    }

    public void Set(double share, Meter run = Meter.Progress, Tone tone = Tone.Calm)
    {
        if (share == _share && run == _run && tone == _tone) return;
        (_share, _run, _tone) = (share, run, tone);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_left != null && Time.GetTicksMsec() - _leftMs < 100 && _board.Of("") == null) _board.Take(_left);
        _left = null;
        _board.Begin();
        _board.Put("", new Rect2(Vector2.Zero, Size), Standing ? LedKind.Up : LedKind.Along, _share, _run, _tone);
        _board.End();
    }
}

/// <summary>What each of a panel's meters showed last: a value has to go a little past the edge before a light goes on or off or the colour turns.</summary>
public sealed class LedMemory
{
    public readonly record struct Shown(int Lit, Led.Hue Hue, bool Flash = false);
    readonly Dictionary<string, (Shown Now, int Lights)> _was = new(StringComparer.Ordinal);

    public void Clear() => _was.Clear();
    public void Forget(string key) => _was.Remove(key);

    /// <summary>need: the lines of its own a strip of a colonist's card has; what Advice says of the row does not count then.</summary>
    public Shown Read(string key, double share, Meter run, Tone tone, int lights, LedLines? need = null)
    {
        share = Math.Clamp(double.IsNaN(share) ? 0 : share, 0, 1);
        bool had = _was.TryGetValue(key, out var was);
        double at = share * lights;
        int lit = share <= 0.0005 ? 0 : Math.Clamp((int)Math.Round(at), 1, lights);
        if (had && was.Lights == lights && lit != was.Now.Lit && Math.Abs(at - was.Now.Lit) < 0.5 + Led.Slack && share > 0.0005) lit = was.Now.Lit;
        var hue = need is { } own ? Led.HueOf(share, own, had ? was.Now.Hue : null) : Led.HueOf(share, run, tone, had ? was.Now.Hue : null);
        var now = new Shown(lit, hue, need is { } l && share < l.Flash + (had && was.Now.Flash ? ConsoleLook.LedSlack : 0));
        _was[key] = (now, lights);
        return now;
    }
}

/// <summary>Where a meter turns amber and red and where it starts to flash (0: never), as shares; HighIsBad: it turns on the way up, else on the way down.</summary>
public readonly record struct LedLines(double Low, double Bad, double Flash, bool HighIsBad);

/// <summary>How a bar lies: beside a number, standing up, or thin under a line of words where there is no room beside them.</summary>
public enum LedKind { Along, Up, Under }

/// <summary>The meter's rules.</summary>
public static class Led
{
    public enum Hue { Calm, Good, Low, Bad }

    /// <summary>How far past the middle between two lights a value goes before one changes, in lights.</summary>
    public const double Slack = 0.25;

    /// <summary>The colour of the whole ladder. A row Advice already warns about is never green.</summary>
    public static Hue HueOf(double share, Meter run, Tone tone, Hue? was)
    {
        var by = Hue.Calm;
        if (run != Meter.Progress)
        {
            by = HueOf(share, run == Meter.Level ? ConsoleLook.LedLevel : ConsoleLook.LedLoad, was);
        }
        return tone == Tone.Critical ? Hue.Bad : tone == Tone.Warning && by != Hue.Bad ? Hue.Low : by;
    }

    /// <summary>The colour by its lines alone. was: what it showed last; the line lies a little further on the side it would leave, so it does not flicker on it.</summary>
    public static Hue HueOf(double share, LedLines at, Hue? was = null)
    {
        double slack = ConsoleLook.LedSlack, sign = at.HighIsBad ? -1 : 1, v = sign * share;
        return v < sign * at.Bad + (was == Hue.Bad ? slack : 0) ? Hue.Bad : v < sign * at.Low + (was is Hue.Low or Hue.Bad ? slack : 0) ? Hue.Low : Hue.Good;
    }

    public static Color Ink(Hue h) => ConsoleLook.LedInks[(int)h];

    /// <summary>What stands beside the meter is printed in its colour once it is not well.</summary>
    public static Color? WordInk(Hue h) => h == Hue.Low ? MetalPaint.Amber : h == Hue.Bad ? MetalPaint.Red : null;

    /// <summary>How many lamps a bar this long has: as many as come nearest to their own length.</summary>
    public static int Lights(LedKind kind, float room)
    {
        var l = ConsoleLook.Lamp;
        var (size, gap, rim) = kind == LedKind.Up ? (l.UpHigh, l.UpGap, l.Rim) : (l.Long, l.Gap, kind == LedKind.Under ? 0 : l.Rim);
        return Math.Max(3, (int)Math.Round((room - 2 * rim + gap) / (size + gap)));
    }
}
