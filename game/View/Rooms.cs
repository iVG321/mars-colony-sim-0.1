using MarsColony.Data;
using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// Who sits, lies or works where indoors. View only: the sim says which building somebody is in and what they do, and its few standing spots
/// are shared; the models say where their chairs, beds and desks are (Model.Places). A place is somebody's until they leave the building or
/// do something else; who has none stands on the floor between them (Stands). Looked at only when one of those changes, so a thousand people at their tables cost nothing.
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
    static (Room? In, int Place, string At, CrewDoing Doing, byte Bench)[] s_who = Array.Empty<(Room?, int, string, CrewDoing, byte)>();

    /// <summary>Another colony: its rooms and sites may have the last one's names, and its people the last one's numbers.</summary>
    public static void Clear()
    {
        s_rooms.Clear();
        s_who = Array.Empty<(Room?, int, string, CrewDoing, byte)>();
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
            if (s_who[i].In is { } r && !there.Contains(r)) s_who[i] = (null, -1, "", CrewDoing.Dead, 0);
    }

    /// <summary>Once a frame for colonist c: true when their place has changed (or they have just got or lost one).</summary>
    public static bool Settle(CrewMemberSnap c, int crew, bool walking)
    {
        if (s_who.Length < crew)   // newcomers go at the end; nobody else loses their chair to them
        {
            int before = s_who.Length;
            Array.Resize(ref s_who, crew);
            for (int k = before; k < crew; k++) s_who[k] = (null, -1, "", CrewDoing.Dead, 0);
        }
        int i = c.Index;
        if ((uint)i >= (uint)crew) return false;
        ref var who = ref s_who[i];
        string at = walking || c.Outside || !c.Alive ? "" : c.AtId ?? "";
        if (who.At == at && who.Doing == c.Doing && who.Bench == c.AtBench) return false;
        var had = (who.In, who.Place);
        var want = at.Length == 0 ? null : Want(c);
        var room = want != null && s_rooms.TryGetValue(at, out var there) ? there : null;
        if (who.Place >= 0 && who.In is { } old && !(old == room && Fits(old.Places[who.Place].Spot, want))) { old.Holder[who.Place] = -1; who.Place = -1; who.In = null; }
        // lying down by day with every bed taken, or a room without a workbench: a seat will do
        if (room != null && who.Place < 0 && c.Doing == CrewDoing.Resting && want is { } w0 && !Free(room, w0)) want = c.AtBench != 0 && Free(room, IndoorSpot.Desk) ? IndoorSpot.Desk : IndoorSpot.Chair;
        if (room != null && who.Place < 0)
            for (int k = 0, n = room.Places.Length; k < n; k++)
            {
                int p = (k + i * 5) % n;   // not everybody at the first table
                if (!Fits(room.Places[p].Spot, want) || room.Holder[p] >= 0) continue;
                room.Holder[p] = i; who.In = room; who.Place = p;
                break;
            }
        who.At = at; who.Doing = c.Doing; who.Bench = c.AtBench;
        return had != (who.In, who.Place);
    }

    static bool Free(Room room, IndoorSpot want)
    {
        for (int p = 0; p < room.Places.Length; p++) if (room.Holder[p] < 0 && Fits(room.Places[p].Spot, want)) return true;
        return false;
    }

    static bool Fits(IndoorSpot spot, IndoorSpot? want) => spot == want || spot == IndoorSpot.Saddle && want == IndoorSpot.Station;
    static IndoorSpot? Want(CrewMemberSnap c) => c.Doing switch
    {
        CrewDoing.Sleeping => IndoorSpot.Bunk,
        CrewDoing.Resting => c.AtBench != 0 ? IndoorSpot.Bench : IndoorSpot.Bunk,
        CrewDoing.Operating => IndoorSpot.Desk,
        CrewDoing.Exercising or CrewDoing.Washing => IndoorSpot.Station,
        CrewDoing.Eating or CrewDoing.Indoors or CrewDoing.Meeting or CrewDoing.Sheltering => c.Child || c.Job == CrewJob.Go ? null : IndoorSpot.Chair,
        _ => null,
    };

    /// <summary>Colonist i's place, if they have one.</summary>
    public static (IndoorSpot Spot, Transform3D At)? Of(int i) => (uint)i < (uint)s_who.Length && s_who[i] is { Place: >= 0, In: { } r } w ? r.Places[w.Place] : null;

    /// <summary>Asleep in a home whose beds on this deck are all taken: they are on another deck, out of sight.</summary>
    public static bool OtherDeck(CrewMemberSnap c) => c.Doing == CrewDoing.Sleeping && !c.Outside && Of(c.Index) == null && c.AtId != null && s_rooms.TryGetValue(c.AtId, out var r) && r.Beds;
}
