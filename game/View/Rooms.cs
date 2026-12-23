using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// Who sits, lies or works where indoors. View only: the sim says which building somebody is in and what they do, and its few standing spots
/// are shared; the models say where their chairs, beds and desks are (Model.Places). A place is somebody's until they leave the building or
/// do something else. Looked at only when one of those changes, so a thousand people at their tables cost nothing.
/// </summary>
public static class Rooms
{
    sealed class Room
    {
        public (IndoorSpot Spot, Transform3D At)[] Places = Array.Empty<(IndoorSpot, Transform3D)>();
        public int[] Holder = Array.Empty<int>();
        public bool Beds;
    }

    static readonly Dictionary<string, Room> s_rooms = new(StringComparer.Ordinal);
    static (Room? In, int Place, string At, CrewDoing Doing)[] s_who = Array.Empty<(Room?, int, string, CrewDoing)>();
    static (Yard? In, int Slot, float At)[] s_builds = Array.Empty<(Yard?, int, float)>();   // who works at which site, and where the work was when they last moved

    // ---- the building sites: whoever builds stands at the edge that is being worked on, and goes along with it

    /// <summary>A site as its builders see it: where its frame or its panels have got to, along the long side of what they build.</summary>
    sealed class Yard
    {
        public Transform3D World;
        public bool AlongX;
        public float Half, Out, At = float.NaN;   // half its length, how far from its middle they stand, where the work is
        public readonly bool[] Shut = new bool[2];   // a side another building stands at
        public readonly int[] Holder = { -1, -1, -1, -1, -1, -1, -1, -1 };   // four a side, one behind the other
    }
    static readonly Dictionary<string, Yard> s_yards = new(StringComparer.Ordinal);
    const float StepOutM = 0.6f, ApartM = 1.1f, WorkStepM = 1.2f;

    /// <summary>On a layout change: the sites, before Work says how far each is.</summary>
    public static void Yards(ColonySnapshot s)
    {
        var before = new Dictionary<string, Yard>(s_yards, StringComparer.Ordinal);
        s_yards.Clear();
        foreach (var b in s.Buildings)
        {
            if (b.Work == null) continue;
            if (before.TryGetValue(b.Id, out var yard)) { s_yards[b.Id] = yard; continue; }
            var world = BuildingLayer.WorldOf(b);
            bool turned = Mathf.Abs(Mathf.PosMod((float)b.RotDeg, 180) - 90) < 45;
            float hx = (float)(turned ? b.HalfY : b.HalfX), hz = (float)(turned ? b.HalfX : b.HalfY);   // the snapshot's halves are the world's
            yard = new Yard { World = world, AlongX = hx >= hz, Half = Mathf.Max(hx, hz), Out = Mathf.Min(hx, hz) + StepOutM };
            for (int side = 0; side < 2; side++)
            {
                var mid = yard.AlongX ? new Vector3(0, 0, side == 0 ? yard.Out : -yard.Out) : new Vector3(side == 0 ? yard.Out : -yard.Out, 0, 0);
                foreach (var o in s.Buildings)
                {
                    if (ReferenceEquals(o, b)) continue;
                    for (float f = -1; f <= 1 && !yard.Shut[side]; f += 0.5f)
                    {
                        var at = world * (mid + (yard.AlongX ? new Vector3(f * yard.Half, 0, 0) : new Vector3(0, 0, f * yard.Half)));
                        if (Mathf.Abs(at.X - (float)o.X) < o.HalfX + 0.3 && Mathf.Abs(-at.Z - (float)o.Y) < o.HalfY + 0.3) yard.Shut[side] = true;
                    }
                }
            }
            s_yards[b.Id] = yard;
        }
    }

    /// <summary>How far a site is (0 to 1): once for the frame, once more for the panels, as parts.gdshader draws it.</summary>
    public static void Work(string id, float built)
    {
        if (!s_yards.TryGetValue(id, out var y)) return;
        float along = built <= 0 ? 0 : built < 0.5f ? built / 0.5f : Mathf.Min(1, (built - 0.5f) / 0.45f);
        y.At = Mathf.Round((2 * along - 1) * y.Half / WorkStepM) * WorkStepM;
    }

    static Transform3D Spot(Yard y, int slot)
    {
        int side = slot / 4;
        float back = Mathf.Clamp(y.At - slot % 4 * ApartM, -y.Half, y.Half), across = side == 0 ? y.Out : -y.Out;
        if (y.At - slot % 4 * ApartM < -y.Half) back = Mathf.Min(y.Half, -y.Half + (slot % 4 - Mathf.Floor((y.At + y.Half) / ApartM)) * ApartM);   // no room behind the first yet: ahead of them
        return y.World * (y.AlongX ? new Transform3D(new Basis(Vector3.Up, side == 0 ? Mathf.Pi : 0), new Vector3(back, 0, across))
                                   : new Transform3D(new Basis(Vector3.Up, side == 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2), new Vector3(across, 0, back)));
    }

    /// <summary>A place at the site for a builder who has arrived: on the side they came to, if it is open.</summary>
    static int Join(Yard y, int i, Vector3 stands)
    {
        var at = y.World.AffineInverse() * stands;
        int near = (y.AlongX ? at.Z : at.X) >= 0 ? 0 : 1;
        for (int k = 0; k < 2; k++)
        {
            int side = k == 0 ? near : 1 - near;
            if (y.Shut[side]) continue;
            for (int p = side * 4; p < side * 4 + 4; p++) if (y.Holder[p] < 0) { y.Holder[p] = i; return p; }
        }
        return -1;
    }

    /// <summary>Another colony: its rooms and sites may have the last one's names, and its people the last one's numbers.</summary>
    public static void Clear()
    {
        s_rooms.Clear(); s_yards.Clear();
        s_who = Array.Empty<(Room?, int, string, CrewDoing)>(); s_builds = Array.Empty<(Yard?, int, float)>();
    }

    /// <summary>On a layout change: every room's places in the world. Who holds one keeps it if it is still there.</summary>
    public static void Build(IEnumerable<(string Id, Model Model, Transform3D World)> buildings)
    {
        var before = new Dictionary<string, Room>(s_rooms, StringComparer.Ordinal);
        s_rooms.Clear();
        foreach (var (id, model, world) in buildings)
        {
            if (model.Places.Count == 0) continue;
            var places = model.Places.Select(p => (p.Spot, world * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(p.YawDeg)), p.At))).ToArray();
            if (before.TryGetValue(id, out var room) && room.Places.Length == places.Length) room.Places = places;
            else room = new Room { Places = places, Holder = Enumerable.Repeat(-1, places.Length).ToArray(), Beds = places.Any(p => p.Spot == IndoorSpot.Bunk) };
            s_rooms[id] = room;
        }
        var there = new HashSet<Room>(s_rooms.Values);
        for (int i = 0; i < s_who.Length; i++)
            if (s_who[i].In is { } r && !there.Contains(r)) s_who[i] = (null, -1, "", CrewDoing.Dead);
    }

    /// <summary>Once a frame for colonist c: true when their place has changed (or they have just got or lost one).</summary>
    public static bool Settle(CrewMemberSnap c, int crew, bool walking)
    {
        if (s_who.Length < crew)   // newcomers go at the end; nobody else loses their chair to them
        {
            int before = s_who.Length;
            Array.Resize(ref s_who, crew); Array.Resize(ref s_builds, crew);
            for (int k = before; k < crew; k++) s_who[k] = (null, -1, "", CrewDoing.Dead);
        }
        int i = c.Index;
        if ((uint)i >= (uint)crew) return false;
        ref var build = ref s_builds[i];
        var yard = c.Outside && c.Alive && !walking && c.Doing == CrewDoing.Building && c.AtId != null && s_yards.TryGetValue(c.AtId, out var site) && !float.IsNaN(site.At) ? site : null;
        if (yard != build.In || yard != null && yard.At != build.At)
        {
            if (yard != build.In)
            {
                if (build.In is { } left) left.Holder[build.Slot] = -1;
                int slot = yard == null ? -1 : Join(yard, i, new Vector3((float)c.X1, 0, (float)-c.Y1));
                if (slot < 0) yard = null;
                bool same = yard == null && build.In == null;
                build = (yard, slot, yard?.At ?? 0);
                if (!same) return true;
            }
            else { build.At = yard!.At; return true; }
        }
        ref var who = ref s_who[i];
        string at = walking || c.Outside || !c.Alive ? "" : c.AtId ?? "";
        if (who.At == at && who.Doing == c.Doing) return false;
        var had = (who.In, who.Place);
        var want = at.Length == 0 ? null : Want(c);
        var room = want != null && s_rooms.TryGetValue(at, out var there) ? there : null;
        if (who.Place >= 0 && who.In is { } old && !(old == room && Fits(old.Places[who.Place].Spot, want))) { old.Holder[who.Place] = -1; who.Place = -1; who.In = null; }
        if (room != null && who.Place < 0)
            for (int k = 0, n = room.Places.Length; k < n; k++)
            {
                int p = (k + i * 5) % n;   // not everybody at the first table
                if (!Fits(room.Places[p].Spot, want) || room.Holder[p] >= 0) continue;
                room.Holder[p] = i; who.In = room; who.Place = p;
                break;
            }
        who.At = at; who.Doing = c.Doing;
        return had != (who.In, who.Place);
    }

    static bool Fits(IndoorSpot spot, IndoorSpot? want) => spot == want || spot == IndoorSpot.Saddle && want == IndoorSpot.Station;
    static IndoorSpot? Want(CrewMemberSnap c) => c.Doing switch
    {
        CrewDoing.Sleeping => IndoorSpot.Bunk,
        CrewDoing.Operating => IndoorSpot.Desk,
        CrewDoing.Exercising or CrewDoing.Washing => IndoorSpot.Station,
        CrewDoing.Eating or CrewDoing.Resting or CrewDoing.Indoors or CrewDoing.Meeting or CrewDoing.Sheltering => c.Child ? null : IndoorSpot.Chair,
        _ => null,
    };

    /// <summary>Colonist i's place, if they have one.</summary>
    public static (IndoorSpot Spot, Transform3D At)? Of(int i) => (uint)i < (uint)s_builds.Length && s_builds[i].In is { } y ? (IndoorSpot.Site, Spot(y, s_builds[i].Slot)) : (uint)i < (uint)s_who.Length && s_who[i] is { Place: >= 0, In: { } r } w ? r.Places[w.Place] : null;

    /// <summary>Asleep in a home whose beds on this deck are all taken: they are on another deck, out of sight.</summary>
    public static bool OtherDeck(CrewMemberSnap c) => c.Doing == CrewDoing.Sleeping && !c.Outside && Of(c.Index) == null && c.AtId != null && s_rooms.TryGetValue(c.AtId, out var r) && r.Beds;
}
