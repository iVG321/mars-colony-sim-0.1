using System.Reflection;
using System.Runtime.InteropServices;
using MarsColony.Data;
using MarsColony.Plan;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

public sealed class SaveException(string message) : Exception(message);
/// <summary>The colony is from before the rooms' footprints went onto steps of 3 m: load it with data/old_rooms.json over the buildings.</summary>
public sealed class OldRoomsException(bool rooms, bool diggers) : Exception
{
    public bool Rooms => rooms;
    /// <summary>It is from before a digger and an ice drill were one kit: data/old_diggers.json too.</summary>
    public bool Diggers => diggers;
}

/// <summary>Not part of a save: per-tick scratch, or numbers taken from data (rebuilt from the model on load).</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class NotSavedAttribute : Attribute;

/// <summary>Part of a save, but one from before the field was there loads without it: only for what the colony can live without knowing.</summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class SaveMayLackAttribute : Attribute;

/// <summary>
/// Generic saves (ARCHITECTURE.md section 5): the colony's plain arrays, the plan, the colonists and the clock, written by
/// field name. There is no per-building or per-part save code: a field is saved unless it is [NotSaved]. The model
/// (the colony's shape) is not saved; a load rebuilds it from data/ and the scenario, then pours the arrays back in.
///
/// File: "MCSSAVE1", the format number, the head (SaveInfo), the plan, then the fields: name, kind, length, raw bytes.
/// The magic and the format number come first in every format, so any build can say what a file is.
/// </summary>
public sealed partial class Colony
{
    /// <summary>Bump this when the file layout or the meaning of a saved field changes. A save of another format is refused with a clear reason.</summary>
    public const int SaveFormat = 39; // 39: beams (building parts till then), panels and glass; 38: the stock levels the player set and what to make first (in the plan); 37: soil in the greenhouse beds, what the colony would last without Earth; 34: building upgrades (fits per building, the ones for a whole kind); 33: the photo album; 31: new rooms fill from the tanks; 30: the line to Earth (dishes, airtime, results in the queue, calls home); 29: footpaths (walks per cell round the base); 28: night shift, closed rooms, standards, the log, riders, the blade, the pipeline; 27: moving day (known sites, and what each later part adds until it is merged); 26: worn ground (tonnes and grade per cell), field work trips, vehicles that come with a pad; 25: worker numbers (the plan's, posts, how well a building is looked after); 23: people (needs, moods, traits, bad days, places to use), a shut room kept once; 22: levelled ground (each building's level and levelling work, old pads); 20: trouble (repeat storms, solar flares, hull punctures and shut rooms); 19: the depot restocks, radiator panels, new power kits; 18: rest (naps), survey stops taken, a kit kind more on the pad; 17: the tech map and the science lab (nodes researched and made here, the lab job, samples, points); 16: homes (each colonist's bunk and bed slot, their cosmic ray dose so far); 15: hauling and digging (cargo aboard, haul stages, dig sites digging map deposits); 14: vehicles (rows, legs planned again from their saved starts, tracks, radar bits, drivers); 13: scouting fog (explored and surveyed bits, deposits found); 12: the map's seed (World layer: terrain drawn again from it); 11: walking routes (corners of a leg); 10: dust storms (drawn starts, the sky now); 9: the orbital depot (stock left, drop capsules); 8: go-here spots, orders that stick, seat assignments, causes of death; 7: meals, crew orders and work priorities (the plan writes the priorities); 2: the layout is state (buildings placed, built, torn down); 3: heat per volume, wear per part, maintenance jobs; 4: plants (operate seats, why a converter held back); 5: Earth (ships, manifest, goals, Mission Support) and a crew that grows; 6: cargo lands on schedule, landing checks, crowded landings
    /// <summary>The oldest format this build still reads: ColonyPlan.Read knows what each one since then lacks.</summary>
    public const int OldestFormat = 37;
    static readonly byte[] Magic = "MCSSAVE1"u8.ToArray();

    /// <summary>The colony's layout and the parts its buildings are made of, as counts and a hash: a save fits only the same shape.
    /// Numbers in data (rates, capacities, the spine's levers) are not in it: a save made before a tuning loads after it.</summary>
    public string Shape
    {
        get
        {
            var m = M;
            ulong h = 14695981039346656037UL;
            void Mix(string s) { foreach (char ch in s) { h ^= ch; h *= 1099511628211UL; } h ^= 0xFF; h *= 1099511628211UL; }
            for (int b = 0; b < m.BuildingCount; b++) { Mix(m.BId[b]); Mix(m.BKind[b]); Mix(m.BState[b].ToString()); }
            for (int i = 0; i < m.StoreCount; i++) { Mix(m.SKey[i]); Mix(m.ResSaved[m.SRes[i]]); }
            foreach (var k in m.GKey) Mix(k);
            foreach (var n in m.CSaved) Mix(n);
            foreach (var id in m.ResSaved) Mix(id);
            foreach (var v in m.VentLabels) Mix(v);
            foreach (var k in m.WpKey) Mix(k);
            foreach (var k in m.JKey) Mix(k);
            foreach (int b in m.VBuilding) Mix(m.BId[b]);
            return $"b{m.BuildingCount} s{m.StoreCount} c{m.ConvCount} g{m.GKey.Length} crew{m.CrewCount} sites{m.SiteId.Length} #{h:x16}";
        }
    }

    // ---- writing

    public void Save(Stream to, string scenarioFile, string scenarioName, int crewTarget)
    {
        using var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Magic);
        w.Write(SaveFormat);
        int alive = 0;
        foreach (bool a in _alive) if (a) alive++;
        w.Write(scenarioFile); w.Write(scenarioName); w.Write(crewTarget);
        w.Write(_time / M.SolS); w.Write(LocalHour); w.Write(alive); w.Write(_alive.Length);
        w.Write(DateTime.UtcNow.Ticks); w.Write(Shape);
        Plan.Write(w);
        var fields = new List<(string Name, object? Value)>();
        Gather(this, "", fields);
        w.Write(fields.Count);
        foreach (var (name, value) in fields) { w.Write(name); WriteValue(w, name, value); }
        w.Write(Magic); // the tail: a cut-off file fails here, not halfway through a colony
    }

    /// <summary>Every saved field, depth first: plain objects (the solver's question and answer) by their own fields.</summary>
    static void Gather(object owner, string prefix, List<(string, object?)> into)
    {
        foreach (var f in SavedFields(owner.GetType()))
        {
            object? v = f.GetValue(owner);
            string name = prefix + f.Name;
            if (IsPlainObject(f.FieldType)) { Gather(v ?? throw new SaveException($"{name} is null"), name + ".", into); continue; }
            into.Add((name, v));
        }
    }

    static readonly Dictionary<Type, FieldInfo[]> FieldCache = new();

    static FieldInfo[] SavedFields(Type t)
    {
        lock (FieldCache)
        {
            if (FieldCache.TryGetValue(t, out var cached)) return cached;
            var fs = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => !f.IsDefined(typeof(NotSavedAttribute), false) && !f.IsDefined(typeof(Solver.EachTickAttribute), false))
                .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();
            FieldCache[t] = fs;
            return fs;
        }
    }

    static bool IsPlainObject(Type t) => t.IsClass && t != typeof(string) && !t.IsArray;

    // kinds: 0 scalar (raw bytes), 1 array of an unmanaged type (raw bytes), 2 string, 3 string[]
    static void WriteValue(BinaryWriter w, string name, object? v)
    {
        switch (v)
        {
            case string s: w.Write((byte)2); w.Write(s); return;
            case string[] ss: w.Write((byte)3); w.Write(ss.Length); foreach (var s in ss) w.Write(s); return;
            case Array a when Unmanaged(a.GetType().GetElementType()!):
                w.Write((byte)1); w.Write(a.Length);
                var bytes = ArrayBytes(a);
                w.Write(bytes.Length); w.Write(bytes);
                return;
            case not null when Unmanaged(v.GetType()):
                w.Write((byte)0); w.Write(1);
                var one = Array.CreateInstance(v.GetType(), 1);
                one.SetValue(v, 0);
                var b1 = ArrayBytes(one);
                w.Write(b1.Length); w.Write(b1);
                return;
            default:
                throw new SaveException($"Colony field {name} is a {v?.GetType().Name ?? "null"}, which the save cannot write. " +
                    "State is plain arrays and numbers; mark scratch and numbers from data [NotSaved].");
        }
    }

    static readonly Dictionary<Type, int> SizeCache = new();

    /// <summary>The element size of a value type with no references inside (numbers, bools, enums, plain structs), or -1.</summary>
    static int SizeOf(Type t)
    {
        lock (SizeCache)
        {
            if (SizeCache.TryGetValue(t, out int size)) return size;
            bool plain = t.IsValueType && !(bool)typeof(System.Runtime.CompilerServices.RuntimeHelpers)
                .GetMethod(nameof(System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences))!.MakeGenericMethod(t).Invoke(null, null)!;
            size = plain ? (int)typeof(System.Runtime.CompilerServices.Unsafe).GetMethod(nameof(System.Runtime.CompilerServices.Unsafe.SizeOf))!.MakeGenericMethod(t).Invoke(null, null)! : -1;
            SizeCache[t] = size;
            return size;
        }
    }

    static bool Unmanaged(Type t) => SizeOf(t) > 0;

    static byte[] ArrayBytes(Array a)
        => MemoryMarshal.CreateReadOnlySpan(ref MemoryMarshal.GetArrayDataReference(a), SizeOf(a.GetType().GetElementType()!) * a.Length).ToArray();

    // ---- reading

    /// <summary>The head of a save: what it holds, or why it cannot be loaded. Never throws on a bad file.</summary>
    public static SaveInfo ReadInfo(Stream from)
    {
        try
        {
            using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
            var info = ReadHead(r);
            if (info.Problem == null && from.CanSeek)
            {
                // the tail: a file cut short shows as damaged in the list, not only when it is loaded
                from.Seek(-Magic.Length, SeekOrigin.End);
                if (!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)) return info with { Problem = "The file is cut short or damaged." };
            }
            return info;
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or InvalidDataException or ArgumentException)
        {
            return new SaveInfo { Format = 0, Problem = "The file is cut short or damaged." };
        }
    }

    static SaveInfo ReadHead(BinaryReader r)
    {
        var magic = r.ReadBytes(Magic.Length);
        if (!magic.AsSpan().SequenceEqual(Magic)) return new SaveInfo { Format = 0, Problem = "Not a Mars Colony Sim 0.1 save." };
        int format = r.ReadInt32();
        if (format > SaveFormat)
            return new SaveInfo { Format = format, Problem = $"Made by a newer version of the game (save format {format}; this game reads format {SaveFormat}). Update the game to load it." };
        if (format < OldestFormat)
            return new SaveInfo { Format = format, Problem = $"Made by an older version of the game (save format {format}; this game reads format {SaveFormat}) and cannot be converted." };
        return new SaveInfo
        {
            Format = format, Scenario = r.ReadString(), ScenarioName = r.ReadString(), CrewTarget = r.ReadInt32(),
            Sol = r.ReadDouble(), LocalHour = r.ReadDouble(), Alive = r.ReadInt32(), Crew = r.ReadInt32(),
            SavedUtc = new DateTime(r.ReadInt64(), DateTimeKind.Utc), Shape = r.ReadString(),
        };
    }

    /// <summary>Builds the colony from data and the scenario, then pours the saved state in. Throws SaveException with words for the player.</summary>
    public static Colony Load(GameData data, ScenarioDef scenario, Stream from)
    {
        using var r = new BinaryReader(from, System.Text.Encoding.UTF8, leaveOpen: true);
        SaveInfo info;
        try { info = ReadHead(r); }
        catch (EndOfStreamException) { throw new SaveException("The file is cut short or damaged."); }
        if (info.Problem != null) throw new SaveException(info.Problem);
        try
        {
            var plan = ColonyPlan.Read(r, data.Spine, info.Format);
            foreach (var res in data.Resources.Values) if (res.Was != null) plan.Rename(res.Was, res.Id);
            var saved = new Dictionary<string, (byte Kind, object Value)>(StringComparer.Ordinal);
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = r.ReadString();
                byte kind = r.ReadByte();
                object value = kind switch
                {
                    0 or 1 => (r.ReadInt32() is var len && kind == 1 ? len : -1, r.ReadBytes(r.ReadInt32())),
                    2 => r.ReadString(),
                    3 => Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadString()).ToArray(),
                    _ => throw new SaveException($"The file is damaged (field {name} has kind {kind})."),
                };
                saved[name] = (kind, value);
            }
            if (!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic)) throw new SaveException("The file is cut short or damaged.");

            // the model comes from the saved layout (what the player built), not the scenario's start
            var (sites, startEntries) = SitePlan.From(scenario, info.CrewTarget);
            if (!saved.TryGetValue("_worldSeed", out var seedField) || seedField.Value is not (int, byte[] seedBytes) || seedBytes.Length != 8)
                throw new SaveException($"Made by a different build of the game: it has no map seed (same save format {SaveFormat}).");
            bool hunt = saved.TryGetValue(nameof(_iceHunt), out var hf) && hf.Value is (int, byte[] { Length: 1 } hb) && hb[0] != 0;
            int landRound = saved.TryGetValue(nameof(_landRound), out var lf) && lf.Value is (int, byte[] { Length: 4 } lb) ? BitConverter.ToInt32(lb) : 0;
            double iceFromM = saved.TryGetValue(nameof(_iceFromM), out var mf) && mf.Value is (int, byte[] { Length: 8 } mb) ? BitConverter.ToDouble(mb) : 0;
            int roomRound = saved.TryGetValue(nameof(_roomRound), out var rf) && rf.Value is (int, byte[] { Length: 4 } rb) ? BitConverter.ToInt32(rb) : 0;
            if (roomRound < 1 && !data.OldRooms || roomRound < 2 && !data.OldDiggers) throw new OldRoomsException(roomRound < 1, roomRound < 2);
            sites.Bake(data, BitConverter.ToUInt64(seedBytes), startEntries.Where(e => e.Joined <= landRound).ToList(), hunt, iceFromM, hunt && roomRound >= 2);
            sites.IceX = IceLuck(data, Strings(saved, nameof(_tMade)));
            string[] kinds = Strings(saved, "_lKind"), ids = Strings(saved, "_lId");
            int[] site = Numbers<int>(saved, "_lSite"); double[] x = Numbers<double>(saved, "_lX"), y = Numbers<double>(saved, "_lY"), rot = Numbers<double>(saved, "_lRot");
            byte[] state = Numbers<byte>(saved, "_lState"); bool[] shut = Numbers<bool>(saved, "_lShut");
            double[] z = Numbers<double>(saved, "_lZ"), levelS = Numbers<double>(saved, "_lLevelS"), oldPads = Numbers<double>(saved, "_oldPads");
            string[] field = Strings(saved, "_lField"), fits = Strings(saved, "_lFit"), upAll = Strings(saved, "_upAll");
            if (new[] { ids.Length, site.Length, x.Length, y.Length, rot.Length, state.Length, shut.Length, z.Length, levelS.Length, field.Length, fits.Length }.Any(l => l != kinds.Length))
                throw new SaveException("The file is damaged (its layout does not add up).");
            var entries = new List<LayoutEntry>(kinds.Length);
            for (int i = 0; i < kinds.Length; i++)
            {
                if (!data.Buildings.ContainsKey(kinds[i])) throw new SaveException($"Made with a building this game does not have ({kinds[i]}).");
                if (fits[i].Length > 0 && fits[i].Split(';').FirstOrDefault(f => !data.Upgrades.ContainsKey(f)) is { } gone) throw new SaveException($"Made with an upgrade this game does not have ({gone}).");
                if (site[i] < 0 || site[i] >= sites.Id.Length) throw new SaveException("The file is damaged (a building on a site that is not there).");
                entries.Add(new LayoutEntry(kinds[i], ids[i], site[i], x[i], y[i], rot[i], state[i], null) { Shut = shut[i], Z = z[i], LevelS = levelS[i], Field = field[i], Fits = fits[i] });
            }
            Colony Shaped(int joined, bool bare = false) => new(new Model(data, sites, entries, Strings(saved, "_ventLabels"), oldPads, upAll, joined, bare), sites, entries);
            int wears = Numbers<double>(saved, nameof(_wear)).Length;
            int jobs = Numbers<double>(saved, nameof(_jDone)).Length;
            bool Same(Colony x) => x.Shape == info.Shape && x._wear.Length == wears && x._jDone.Length == jobs;
            var c = Shaped(int.MaxValue);
            // made before some buildings got the parts data marks "joined": read it as it was then, and give it the parts below
            bool later = false; int knew = int.MaxValue;
            // or with something coming down, when that lost its stores and panels the moment it was ordered (before 28 Dec 2026)
            if (!Same(c) && state.Any(x => x is LayoutEntry.ComingDown or LayoutEntry.Stripping) && Shaped(int.MaxValue, true) is var bareOne && Same(bareOne)) { c = bareOne; later = true; }
            if (!Same(c))
                foreach (int round in data.Buildings.Values.SelectMany(d => d.Parts).Select(p => p.Joined).Concat(data.Resources.Values.Select(x => x.Joined)).Where(j => j > 0).Append(Model.Save4).Distinct().OrderDescending())
                    if (Shaped(round - 1) is var was && Same(was)) { c = was; later = true; knew = round - 1; break; }
            if (c.Shape != info.Shape)
                throw new SaveException($"This colony was saved before new buildings or materials joined the game, and it cannot be carried over. Start a new one, or load it with the version it was made with (the save: {info.Shape}; the game now: {c.Shape}).");
            c.Plan = plan;
            var used = new HashSet<string>(StringComparer.Ordinal);
            Pour(c, "", saved, used);
            var extra = saved.Keys.Where(k => !used.Contains(k)).ToList();
            if (extra.Count > 0)
                throw new SaveException($"Made by a different build of the game: it holds {string.Join(", ", extra.Take(4))} that this game does not have (same save format {SaveFormat}).");
            c.MoodTermsJoined();
            c.TechFromBefore(roomRound < 2);
            c.FreeGoneJob();
            if (!saved.ContainsKey(nameof(_cutSince))) c.PowerPictureUnknown();
            // the packs come charged as the site's battery is now, so nothing jumps under or over its floor
            if (later) { c.Relayout(entries, newPacks: c.BatteryFrac()); c.LandJoined(startEntries, knew); c.Preview(); }   // what stands new in it (a heat pipe) shows its numbers before the first tick
            c.MarkHalfBuilt();
            c.CountBunks();
            return c; // the saved question and answer are the picture: no preview, so the load equals the save field for field
        }
        catch (EndOfStreamException) { throw new SaveException("The file is cut short or damaged."); }
        catch (DataException e) { throw new SaveException($"The saved layout does not fit data/ now: {e.Message}"); }
    }

    /// <summary>What a start brings now of a resource that came into the game after this colony was saved (resources.json "joined" over knew): set down on its pad, in through the door like any cargo.</summary>
    void LandJoined(IReadOnlyList<LayoutEntry> start, int knew)
    {
        var m = M;
        foreach (var e in start)
            foreach (var res in m.Data.Resources.Values)
                if (res.Joined > knew && res.Kind == ResourceKind.Mass && e.Start != null && e.Start.TryGetValue(res.Id + "_kg", out double kg) && m.SiteNet[e.Site, Array.IndexOf(m.ResId, res.Id)] is var n and >= 0)
                { _landedKg += kg; PutInNet(n, kg); }
    }

    static string[] Strings(Dictionary<string, (byte Kind, object Value)> saved, string name)
        => saved.TryGetValue(name, out var v) && v.Value is string[] s ? s : throw new SaveException($"Made by a different build of the game: it has no {name} (same save format {SaveFormat}).");

    static T[] Numbers<T>(Dictionary<string, (byte Kind, object Value)> saved, string name) where T : unmanaged
    {
        if (!saved.TryGetValue(name, out var v) || v.Kind != 1 || v.Value is not (int len, byte[] bytes) || bytes.Length != len * SizeOf(typeof(T)))
            throw new SaveException($"Made by a different build of the game: it has no {name} (same save format {SaveFormat}).");
        return MemoryMarshal.Cast<byte, T>(bytes).ToArray();
    }

    static void Pour(object owner, string prefix, Dictionary<string, (byte Kind, object Value)> saved, HashSet<string> used)
    {
        foreach (var f in SavedFields(owner.GetType()))
        {
            string name = prefix + f.Name;
            if (IsPlainObject(f.FieldType)) { Pour(f.GetValue(owner)!, name + ".", saved, used); continue; }
            if (!saved.TryGetValue(name, out var s) && f.IsDefined(typeof(SaveMayLackAttribute), false)) continue;
            if (s.Value == null)
                throw new SaveException($"Made by a different build of the game: it has no {name} (same save format {SaveFormat}).");
            used.Add(name);
            var t = f.FieldType;
            object value;
            if (t == typeof(string) && s.Kind == 2) value = s.Value;
            else if (t == typeof(string[]) && s.Kind == 3) value = s.Value;
            else if (s.Kind is 0 or 1 && s.Value is (int len, byte[] bytes))
            {
                bool array = t.IsArray;
                var elem = array ? t.GetElementType()! : t;
                if (array != (s.Kind == 1) || !Unmanaged(elem) || bytes.Length != SizeOf(elem) * (array ? len : 1))
                    throw new SaveException($"Made by a different build of the game: {name} has another type (same save format {SaveFormat}).");
                var a = Array.CreateInstance(elem, array ? len : 1);
                bytes.AsSpan().CopyTo(MemoryMarshal.CreateSpan(ref MemoryMarshal.GetArrayDataReference(a), bytes.Length));
                value = array ? a : a.GetValue(0)!;
            }
            else throw new SaveException($"Made by a different build of the game: {name} has another type (same save format {SaveFormat}).");

            // a readonly array keeps its object (the code holds on to it): the save must fill it exactly
            if (f.IsInitOnly && value is Array src && f.GetValue(owner) is Array dst && dst.GetType() == src.GetType())
            {
                if (dst.Length != src.Length)
                    throw new SaveException($"Made with other building data: {name} holds {src.Length} values, this game has {dst.Length}.");
                Array.Copy(src, dst, src.Length);
            }
            else f.SetValue(owner, value);
        }
    }

    /// <summary>Copies a plain object's saved fields (the solver's question and answer): numbers as they are, arrays as copies.</summary>
    static void CopyPlain(object from, object to)
    {
        foreach (var f in SavedFields(from.GetType()))
        {
            object? v = f.GetValue(from);
            f.SetValue(to, v is Array a ? a.Clone() : v);
        }
    }

    /// <summary>The whole saved state as bytes, without the head's clock of when: two colonies in the same state give the same bytes.</summary>
    public byte[] StateBytes()
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            Plan.Write(w);
            var fields = new List<(string Name, object? Value)>();
            Gather(this, "", fields);
            foreach (var (name, value) in fields) { w.Write(name); WriteValue(w, name, value); }
        }
        return ms.ToArray();
    }
}
