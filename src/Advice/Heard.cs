using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>
/// What HALE-9 need not say again: the rows the player cleared with a right click, and the ones he says only once (money to spend). A cleared row is back
/// when there is something new about it: it is louder, it offers something else, somebody new is in it, or it had gone away for a while. One per game, not saved.
/// </summary>
public sealed class Heard
{
    const double ClockH = 24;   // the hours of the strip's clock
    readonly record struct Cleared(Tone Tone, string? Press, IReadOnlyList<string> Who, double SeenSol);
    readonly Dictionary<string, Cleared> _cleared = new(StringComparer.Ordinal);
    readonly Dictionary<string, double> _said = new(StringComparer.Ordinal);   // said once: since when
    double _saidMs = -1, _sol = -1;                                            // the least the account has held since

    /// <summary>What a row is about, whatever its numbers say now.</summary>
    static string About(Need n) => n.Goal != null ? "goal:" + n.Goal.Id : n.Of ?? (n.Key.Length > 0 ? n.Key + n.BuildingId : string.Concat(n.Title.Where(c => !char.IsDigit(c) && c != '.')) + n.BuildingId);

    public void Clear(Need n) => _cleared[About(n)] = new(n.Tone, n.Press, n.Who, _sol);

    /// <summary>The rows without what he has said and what was cleared.</summary>
    public IReadOnlyList<Need> Left(IReadOnlyList<Need> rows, ColonySnapshot s, GameData data)
    {
        if (s.Sol < _sol - 0.01) { _cleared.Clear(); _said.Clear(); }   // another game
        _sol = s.Sol;
        double h = s.Sol * ClockH, ms = s.Earth?.MsHeld ?? 0;
        var hints = data.Hints;
        bool Once(Need n)
        {
            if (!_said.TryGetValue(n.Cell, out double since) || ms >= _saidMs * hints.SpareAgainTimes) { _said[n.Cell] = h; _saidMs = ms; return true; }
            return h - since < hints.SpareSayH;
        }
        if (_said.Count > 0) _saidMs = Math.Min(_saidMs, Math.Max(ms, 1e-9));
        bool Hidden(Need n)
        {
            if (n.Once && !Once(n)) return true;
            if (_cleared.Count == 0) return false;
            string about = About(n);
            if (!_cleared.TryGetValue(about, out var was)) return false;
            if (n.Tone > was.Tone || n.Press != null && n.Press != was.Press || n.Who.Any(w => !was.Who.Contains(w))) { _cleared.Remove(about); return false; }
            _cleared[about] = was with { SeenSol = s.Sol };
            return true;
        }
        var left = new List<Need>(rows.Count);
        foreach (var n in rows)
            if (!Hidden(n)) left.Add(_cleared.Count > 0 && n.Steps.Count + n.Under.Count > 0 ? n with { Steps = n.Steps.Where(x => !Hidden(x)).ToList(), Under = n.Under.Where(x => !Hidden(x)).ToList() } : n);
        if (_cleared.Count > 0)
            foreach (var about in _cleared.Where(c => (s.Sol - c.Value.SeenSol) * ClockH > hints.ClearedForgetH).Select(c => c.Key).ToList()) _cleared.Remove(about);
        return left;
    }
}
