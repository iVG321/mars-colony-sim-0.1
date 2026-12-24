namespace MarsColony.Snapshot;

/// <summary>
/// One spot of a way wheels or boots took (Sim/WornGround.cs): the mean line of every pass that went by it, and what the ground has kept of them, each
/// layer at its own pace. A way is a string of these, rules.look_wheel_m or look_boot_m apart; each counts most at its middle and nothing where the next begins.
/// </summary>
public struct WornSpot
{
    public float X, Y, H;       // sim metres, and the way's heading (either end may be the front)
    public float Bend;          // its bend, 1/m, left of the heading is plus
    public float WideM;         // the vehicle's width (its wheels stand by it), 0 for boots
    public float Passes;        // packed ground: years
    public float Ruts;          // the ruts' shape: months
    public float Loose;         // the loose dust pushed aside: weeks. A storm lays it back
    public float UsedSol;
    public int Cell;            // where the sim's index holds it
    public ulong Who;           // which vehicles (a bit each)
}

/// <summary>The worn ground as a picture, new every rules.look_show_h while something wears it. Never changed once made. Dust: how thick the wind's dust lies on
/// it now (0 to 1). StormSol: when dust last fell in a storm; marks from before that lie under it.</summary>
public sealed record WornSnap(int Version, WornSpot[] Spots, float Dust, double StormSol);

/// <summary>A place a vehicle went by, every rules.track_spacing_m: whose, when, which way it pointed and how wide it is. Veh -1: from a save older than this.</summary>
public struct TrackMark { public float X, Y, H, Sol, WideM; public int Veh; }
