using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The colony's log (moving day, 12-22; the old game's event log): what happened and when, so the player can look back at how they got here.
/// Written only where a thing happens, never per tick; nothing in the sim reads it. The oldest line goes when it is full. A forecast's copy
/// writes nothing.
/// </summary>
public sealed partial class Colony
{
    const int LogMost = 500;   // lines kept (a buffer size)

    // ---- state (saved; replaced whole on a new line, so a copy shares them)
    double[] _logT = Array.Empty<double>();
    byte[] _logKind = Array.Empty<byte>();
    string[] _logWhat = Array.Empty<string>();
    int[] _logN = Array.Empty<int>();

    [NotSaved] LogSnap[] _logSnap = Array.Empty<LogSnap>();
    [NotSaved] double[]? _logSnapOf;

    void CopyLog(Colony o) { _logT = o._logT; _logKind = o._logKind; _logWhat = o._logWhat; _logN = o._logN; }

    /// <summary>A line about something somebody did: its number is them (index + 1), 0 when nobody was there. HALE-9's evening report names them.</summary>
    void NoteBy(LogKind kind, string what, int who) { if (!_sealed) Note(kind, what, who + 1); }

    /// <summary>One small thing somebody did, at most one line a sol of them all: a part serviced, a panel swept, a rover brought home. Ordinary work would
    /// push everything worth keeping out of the log.</summary>
    void NoteSmall(LogKind kind, string what, int who)
    {
        if (_sealed || who < 0) return;
        for (int k = _logT.Length - 1; k >= 0 && _logT[k] > _time - M.SolS; k--) if ((LogKind)_logKind[k] is LogKind.Tended or LogKind.Cleaned or LogKind.Drove) return;
        NoteBy(kind, what, who);
    }
    void NoteSmall(LogKind kind, string what, byte job, int b) { if (!_sealed) NoteSmall(kind, what, AtJob(job, b)); }

    /// <summary>Who is at that job at building b this moment, or -1. Of several a different one each time, so that it is not always the first on the roll.</summary>
    int AtJob(byte job, int b)
    {
        if (_sealed) return -1;
        int n = 0, pick = -1;
        for (int round = 0; round < 2; round++)
        {
            int k = 0;
            for (int i = 0; i < _alive.Length; i++)
                if (_alive[i] && _cJob[i] == job && _cPhase[i] == AtPlace && _cAt[i] == b)
                    if (round == 0) n++; else if (k++ == pick) return i;
            if (n == 0) break;
            pick = (int)((long)(_time / M.SolS * 24) % n);
        }
        // out at a far site it is the driver of what stands there
        for (int v = 0; v < VehicleCount; v++) if (_vDriver[v] is var d and >= 0 && _alive[d] && _vAboard[v] && _vHaulTo[v] == M.BId[b]) return d;
        return -1;
    }

    void Note(LogKind kind, string what = "", int n = 0, double at = double.NaN)
    {
        if (_sealed) return;
        int from = _logT.Length >= LogMost ? 1 : 0;
        _logT = [.. _logT.AsSpan(from), double.IsNaN(at) ? _time : at];
        _logKind = [.. _logKind.AsSpan(from), (byte)kind];
        _logWhat = [.. _logWhat.AsSpan(from), what];
        _logN = [.. _logN.AsSpan(from), n];
    }

    IReadOnlyList<LogSnap> LogSnapshot()
    {
        if (ReferenceEquals(_logSnapOf, _logT)) return _logSnap;
        var list = new LogSnap[_logT.Length];
        for (int k = 0; k < list.Length; k++) list[k] = new LogSnap(_logT[k] / M.SolS, (LogKind)_logKind[k], _logWhat[k], _logN[k]);
        _logSnapOf = _logT;
        return _logSnap = list;
    }
}
