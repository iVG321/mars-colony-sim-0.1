using MarsColony.Data;

namespace MarsColony.Plan;

public abstract record Order;
/// <summary>Move one building up (-1) or down (+1) a band. The bump moves the whole building.</summary>
public sealed record BumpOrder(string BuildingId, int Delta) : Order;
/// <summary>A suited trip out and back through an airlock: two lock cycles.</summary>
public sealed record EvaOrder(string AirlockId) : Order;

/// <summary>The player's intent: standing bumps and orders not yet taken by the sim. Nothing else lives here.</summary>
public sealed class ColonyPlan
{
    readonly Dictionary<string, int> _bump = new(StringComparer.Ordinal);
    readonly List<Order> _pending = new();
    readonly int _maxBump;

    public ColonyPlan(Spine spine) { _maxBump = spine.BumpBands; }
    ColonyPlan(int maxBump) { _maxBump = maxBump; }

    /// <summary>Changes each time a bump changes, so the sim knows to rebuild its bands.</summary>
    public int BumpVersion { get; private set; }

    public void Give(Order order)
    {
        if (order is BumpOrder b)
        {
            int now = BumpOf(b.BuildingId);
            int next = Math.Clamp(now + b.Delta, -_maxBump, _maxBump);
            if (next != now) { _bump[b.BuildingId] = next; BumpVersion++; }
            return;
        }
        _pending.Add(order);
    }

    public int BumpOf(string buildingId) => _bump.TryGetValue(buildingId, out var v) ? v : 0;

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
        var c = new ColonyPlan(_maxBump) { BumpVersion = BumpVersion };
        foreach (var kv in _bump) c._bump[kv.Key] = kv.Value;
        c._pending.AddRange(_pending);
        return c;
    }
}
