using MarsColony.Data;

namespace MarsColony.Plan;

public abstract record Order;
/// <summary>Move one building up (-1) or down (+1) a band. The bump moves the whole building.</summary>
/// <summary>Move a building's bumpable parts by Delta bands in the band order: -1 is one band up (higher priority),
/// +1 one band down. Life support never moves.</summary>
public sealed record BumpOrder(string BuildingId, int Delta) : Order;
/// <summary>Switch a building off (On = false) or back on. Off: it asks for nothing and makes nothing. Not a cut: the player's intent.</summary>
public sealed record SwitchOrder(string BuildingId, bool On) : Order;
/// <summary>A suited trip out and back through an airlock: two lock cycles.</summary>
public sealed record EvaOrder(string AirlockId) : Order;

/// <summary>The player's intent: standing bumps and orders not yet taken by the sim. Nothing else lives here.</summary>
public sealed class ColonyPlan
{
    readonly Dictionary<string, int> _bump = new(StringComparer.Ordinal);
    readonly HashSet<string> _off = new(StringComparer.Ordinal);
    readonly List<Order> _pending = new();
    readonly int _maxBump;

    public ColonyPlan(Spine spine) { _maxBump = spine.BumpBands; }
    ColonyPlan(int maxBump) { _maxBump = maxBump; }

    /// <summary>Changes each time a bump or a switch changes, so the sim knows to rebuild its bands and switches.</summary>
    public int Version { get; private set; }

    public void Give(Order order)
    {
        if (order is BumpOrder b)
        {
            int now = BumpOf(b.BuildingId);
            int next = Math.Clamp(now + b.Delta, -_maxBump, _maxBump);
            if (next != now) { _bump[b.BuildingId] = next; Version++; }
            return;
        }
        if (order is SwitchOrder sw)
        {
            if (sw.On ? _off.Remove(sw.BuildingId) : _off.Add(sw.BuildingId)) Version++;
            return;
        }
        _pending.Add(order);
    }

    public int BumpOf(string buildingId) => _bump.TryGetValue(buildingId, out var v) ? v : 0;

    public bool IsOff(string buildingId) => _off.Contains(buildingId);

    /// <summary>The sim's inputs phase takes the waiting orders, oldest first.</summary>
    public int TakePending(List<Order> into)
    {
        into.AddRange(_pending);
        int n = _pending.Count;
        _pending.Clear();
        return n;
    }

    public ColonyPlan Clone()
    {
        var c = new ColonyPlan(_maxBump) { Version = Version };
        foreach (var kv in _bump) c._bump[kv.Key] = kv.Value;
        c._off.UnionWith(_off);
        c._pending.AddRange(_pending);
        return c;
    }
}
