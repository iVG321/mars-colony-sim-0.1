using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.World;

namespace MarsColony.Host;

/// <summary>
/// A row of one kind, dragged out with it in hand: the first where the ghost stood when the button went down, the rest side by side or end to end along the
/// way of the building nearest to the drag, as close as their rings let them. A spot that is taken is left out and the row goes on behind it. Every one of
/// them passes the rules of a single one; the player's orders are ordinary PlaceOrders, one each.
/// </summary>
public static class Row
{
    const int Most = 40;             // a guard on the planner, as in Street.cs: pieces in one drag
    const double StepM = 0.25;

    /// <summary>The row from (x, y), turned rot, to the pointer at (toX, toY). Pieces is empty where the drag has not left the first spot and that one does not fit.</summary>
    public static StreetPlan Plan(GameData data, ColonySnapshot s, WorldMap? world, string kind, double x, double y, double rot, double toX, double toY)
    {
        var pieces = new List<StreetPiece>();
        if (!data.Buildings.TryGetValue(kind, out var def)) return new StreetPlan(pieces, "nothing to lay");
        var (ux, uy) = Placement.Turn(1, 0, rot);
        var (vx, vy) = Placement.Turn(0, 1, rot);
        double dx = toX - x, dy = toY - y, along = dx * ux + dy * uy, up = dx * vx + dy * vy;
        bool wide = Math.Abs(along) >= Math.Abs(up);
        double way = wide ? along : up, sign = way < 0 ? -1 : 1, size = wide ? def.FootprintW : def.FootprintD;
        var (ax, ay) = wide ? (ux * sign, uy * sign) : (vx * sign, vy * sign);

        // how far apart two of them stand: the first step at which neither is in the other's way
        double step = size;
        var first = new[] { new Footprint("row", kind, x, y, rot) };
        double most = size + 2 * def.Clearance.Largest + 1;
        while (step < most && Placement.Check(data, kind, x + ax * step, y + ay * step, rot, first, s.Ground).Problem is PlaceProblem.Overlap or PlaceProblem.Clearance or PlaceProblem.Yard or PlaceProblem.InYard) step += StepM;

        var stand = s.Buildings.Select(b => new Footprint(b.Id, b.Kind, b.X, b.Y, b.RotDeg) { Z = b.Z, Field = b.FieldOf }).ToList();
        var found = s.Scout?.Found;
        var land = world != null ? ColonyHost.LandOf(s, world) : null;
        int count = Math.Min(Most, 1 + (int)Math.Floor(Math.Abs(way) / step + 0.5)), left = 0;
        for (int i = 0; i < count; i++)
        {
            double px = x + ax * step * i, py = y + ay * step * i;
            var c = Placement.Check(data, kind, px, py, rot, stand, s.Ground);
            if (c.Ok && land != null) c = Sim.Colony.TerrainCheck(data, land, kind, px, py, rot, stand, found == null ? null : k => found.Any(f => f.Index == k));
            if (!c.Ok) { left++; continue; }
            stand.Add(new Footprint($"row-{i}", kind, px, py, rot) { Z = c.Level.Z, Field = c.Field });
            pieces.Add(new StreetPiece(kind, px, py, rot));
        }
        return new StreetPlan(pieces, left == 0 ? "" : left == 1 ? "one spot is taken" : $"{left} spots are taken") { Metres = step * (count - 1) };
    }
}
