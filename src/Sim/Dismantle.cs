using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// Taking a standing building apart (data/salvage.json, Data/Salvage.cs): its kit back in the crate, or stripped for material and spares. The work
/// is a site coming down like any other (Build.cs). A room is closed up first, the ordinary way (Mothball.cs): people and bunks out, hatches shut, air
/// back in the tanks. Until then the order waits in the plan, so nothing is kept here; opening the room up again calls it off.
/// </summary>
public sealed partial class Colony
{
    [NotSaved] Model? _dmFor;
    [NotSaved] DismantleWhy[] _dmWhy = Array.Empty<DismantleWhy>();

    /// <summary>May building b be taken apart? What only the layout decides; worked out once per layout.</summary>
    DismantleWhy WhyStays(int b)
    {
        var m = M;
        if (!ReferenceEquals(_dmFor, m))
        {
            _dmFor = m;
            _dmWhy = new DismantleWhy[m.BuildingCount];
            for (int k = 0; k < _dmWhy.Length; k++)
            {
                var def = m.BDef[k];
                _dmWhy[k] = m.BState[k] != LayoutEntry.Standing || !def.Buildable ? DismantleWhy.NotBuilt
                    : m.BAirlock[k] >= 0 ? DismantleWhy.Airlock
                    : def.Pressurised && (m.SiteHome[m.BSite[k]] == k || m.Data.Salvage.Never.Contains(def.Id)) ? DismantleWhy.LastRoom
                    : def.Pressurised && m.Nav.CutsOff(k) ? DismantleWhy.WayThrough
                    : DismantleWhy.Ok;
            }
        }
        return _dmWhy[b];
    }

    /// <summary>The order can go ahead this tick. A room that is still in use is told to close up and the order goes back in the plan.</summary>
    bool ReadyToDismantle(DismantleOrder d)
    {
        var m = M;
        int b = Array.IndexOf(m.BId, d.BuildingId);
        if (b < 0 || WhyStays(b) != DismantleWhy.Ok) return false;
        if (!m.BIndoor[b]) return true;
        if (d.Waiting && !Plan.IsStored(d.BuildingId)) return false;   // opened up again: called off
        int k = StoredAt(b);
        if (k >= 0 && !_moOpen[k] && m.BShut[b] && LeftToPump(b).Kg <= 1e-6) return true;
        if (!d.Waiting)
        {
            if (k < 0) AssignBeds();
            if (k < 0 && BunksLacking(b) > 0) return false;
            Plan.Give(new StoreRoomOrder(d.BuildingId, true));
        }
        Plan.Give(d with { Waiting = true });
        return false;
    }

    /// <summary>The room is empty and shut: it is no longer a closed room but a site.</summary>
    void LeaveStored(int b)
    {
        if (StoredAt(b) is var k and >= 0) DropStored(k);
        Plan.Give(new StoreRoomOrder(M.BId[b], false));
    }

    /// <summary>What building b, coming down, gives back.</summary>
    Dismantled Yield(int b, IReadOnlyList<string> fits)
    {
        var m = M;
        bool strip = m.BState[b] == LayoutEntry.Stripping;
        var wear = new List<(double, double)>();
        if (strip) for (int k = 0; k < m.WearCount; k++) if (m.WpBuilding[k] == b) wear.Add((m.WpSparesKg[k], _wear[k]));
        return SalvageDef.Of(m.Data, m.BKind[b], fits, Model.PipeKm(m.Data.Buildings[m.BKind[b]], m.BX[b], m.BY[b], m.SiteX[m.BSite[b]], m.SiteY[m.BSite[b]]), strip, wear);
    }

    /// <summary>The crew are done: what comes back goes into the stores (what does not fit spills), the junk leaves the colony.</summary>
    void PayOut(int b, IReadOnlyList<string> fits)
    {
        var m = M;
        var y = Yield(b, fits);
        _builtKg -= y.TotalKg;
        foreach (var (res, kg) in y.Back) PutInNet(m.SiteNet[m.BSite[b], Array.IndexOf(m.ResId, res)], kg);
        if (y.JunkKg > 0) _vented[Array.IndexOf(m.VentLabels, "scrap")] += y.JunkKg;
    }

    /// <summary>The order waiting for room b to be emptied: 0 none, 1 keep the kit, 2 strip it.</summary>
    ComingApart WaitsToComeApart(int b)
    {
        if (_moB.Length == 0 || StoredAt(b) < 0) return ComingApart.No;
        return Plan.DismantleWaiting(M.BId[b]) is { } d ? d.Strip ? ComingApart.Strip : ComingApart.Keep : ComingApart.No;
    }
}
