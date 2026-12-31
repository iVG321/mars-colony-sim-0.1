using MarsColony.Data;
using MarsColony.Snapshot;
using Model = MarsColony.View.Models.Model;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// Draws every building from the snapshot with the real models: one MultiMesh per model part per kind, so 10 buildings
/// or 3000 cost the same handful of draw calls. The state (switched off, worn, cut, windows lit at night) goes into each
/// instance's custom data, rewritten only for a kind whose state changed. A site stands at its real size and
/// fills in as its work goes on: pad, frame, panels, lights (parts.gdshader, SITE; a building coming down goes the other way); the layer builds itself again when the snapshot's layout version moves.
/// </summary>
public sealed partial class BuildingLayer : Node3D, Roofs.ILayer
{
    static Shader? _shader;
    static Shader? _siteShader;
    static Shader? _roomShader;
    static readonly Dictionary<CutRoom, ShaderMaterial> RoomMaterials = new();
    static readonly Dictionary<(Color?, PartLayer, float, int, bool, Vector4, SiteOf?, Transform3D, int, Vector3), ShaderMaterial> Materials = new();

    sealed class KindSet
    {
        public required string Kind;
        public required Model Model;
        public Vector4 Stencil;
        public readonly List<int> Buildings = new();       // snapshot indices
        public readonly List<(SeenMesh Mesh, MultiMeshInstance3D Node, ModelPart Part)> Parts = new();
        public float[] State = Array.Empty<float>();       // per building: r g b, and how far it has risen (1 = standing)
        public int[] Cold = Array.Empty<int>();            // per building: its frost, or its first lights (ColdOf)
        public bool Dirty = true;
        /// <summary>Stays closed with the roofs off: an airlock is a small sealed vessel and nobody stands in it (LockLayer), so its
        /// open lower hull only read as a tub.</summary>
        public bool Sealed;
        /// <summary>Those of the kind being built or taken down: drawn with the site version of the shader (SiteOf).</summary>
        public bool Site;
        public bool Alone;   // coming down: nothing else stands in its place
        // what moves on it (View/Machines.cs): null for a kind that stands still, and for sites
        public Machines.Group[]? Groups;
        public Machines.Joint[] Joints = Array.Empty<Machines.Joint>();
        public int[] JointPart = Array.Empty<int>();      // each joint's place in Parts
        public Machines.Running[] Running = Array.Empty<Machines.Running>();   // per building
        /// <summary>Per building: its place, and the level its ground was made to.</summary>
        public Transform3D[] Worlds = Array.Empty<Transform3D>(); public float[] Ground = Array.Empty<float>();
        /// <summary>A room cut open by the shader: per building the sides something is docked at (1 north, 2 east, 4 south, 8 west), and from the fifth bit on, three a side, how wide the room there is (0: a passage or a lock); empty for the others.</summary>
        public int[] Docked = Array.Empty<int>();
        public float ReachM, HighM, SweptM;
    }

    /// <summary>What the site shader has to know of a kind: the way the work goes along it, its height, and what an upgrade goes over.</summary>
    readonly record struct SiteOf(Vector4 Span, float From, float Top, Vector3 Old)
    {
        public static SiteOf Of(Model model, Vector3 old)
        {
            Aabb box = default;
            foreach (var p in model.Parts) box = box.Size == Vector3.Zero ? p.At * p.Mesh.GetAabb() : box.Merge(p.At * p.Mesh.GetAabb());
            var s = box.Size;
            var way = s.Y > 1.5f * Mathf.Max(s.X, s.Z) || model.Parts.Any(p => p.Moves?.Name == "rotor") ? Vector3.Up : s.X >= s.Z ? Vector3.Right : Vector3.Back;   // from end to end; a mast from the ground up
            return new SiteOf(new Vector4(way.X, way.Y, way.Z, Mathf.Max(0.1f, s.Dot(way))), box.Position.Dot(way), Mathf.Max(0.5f, box.End.Y), old);
        }
    }

    static readonly Dictionary<string, int> s_roomLight = new(StringComparer.Ordinal);
    /// <summary>How brightly the room of a building is lit by lamps of its own, as crew.gdshader takes it: 0 it has none, 1 they are out, 16 full.</summary>
    public static int RoomLight(string? id) => id != null && s_roomLight.TryGetValue(id, out int l) ? l : 0;

    readonly HashSet<string> _awake = new(StringComparer.Ordinal);
    readonly Dictionary<string, KindSet> _kinds = new(StringComparer.Ordinal);
    readonly List<WorldTag> _labels = new();
    bool _cutaway = true;
    int _layout = -1;

    public float IndoorFloorY { get; private set; } = 0.42f;

    /// <summary>The model a kind draws with: its header's model at its footprint, accent by family (a turbine's rotor from its generator part).</summary>
    public static Model ModelOf(BuildingDef def, GameData data, int open = 0, string? flush = null)
    {
        string? variant = null;
        if (def.Model is "wind_turbine" or "wind_spiral" && def.Parts.FirstOrDefault(p => p.Type == PartType.Generator) is { } g)
            variant = Models.Models.TurbineVariant(g.Get("rotor_radius_m", 10), g.Get("hub_height_m", 20));
        if (def.Model is "suit_hall" or "airlock" or "airlock_mars") variant = ((int)def.Special!.Need("suitports")).ToString(System.Globalization.CultureInfo.InvariantCulture) + (open != 0 && def.Model != "suit_hall" ? "/" + open : "");
        if (def.Model is "habitat_inflatable" or "habitat_vault" or "habitat_gallery" or "habitat_complex" or "passage" or "passage_buried")
            variant = Models.Models.HomeVariant(def.Parts.FirstOrDefault(p => p.Type == PartType.Place)?.Get("seats", 0) ?? 0,
                def.Parts.FirstOrDefault(p => p.Type == PartType.Shield)?.Get("cover_m", 0) ?? 0, def.BendOf != null ? def.Docks[1] : null, open) + (flush != null ? "|" + flush : "");   // the habitats: the bunk grid and the section band from data
        return Models.Models.For(def.Model, (float)def.FootprintW, (float)def.FootprintD, HeightOf(def.Model), def.Family == "water" ? ViewStyle.Kit.Water : AccentOf(data.Spine.FamilyBand[def.Family]), variant);
    }

    /// <summary>From a snapshot; again whenever its layout version moves (a site placed, finished or gone). Buildings do not move otherwise.</summary>
    public void Build(ColonySnapshot s, GameData data)
    {
        foreach (var set in _kinds.Values)
            foreach (var (_, node, _) in set.Parts) node.QueueFree();
        _kinds.Clear(); s_roomLight.Clear();
        _site.Clear();
        _moving.Clear();
        _layout = s.LayoutVersion;
        var open = OpenSides(s, data, (b, def) => def.BendOf == null && def.Model is "passage" or "passage_buried" or "airlock" or "airlock_mars", endsToo: false);
        Dictionary<int, int>? docked = null;
        var ways = new List<(int, int, int)>();
        var cutKinds = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            bool site = b.Work != null;
            _site.Add(site);   // one per snapshot building (Stale reads it by index)
            if (data.Buildings[b.Kind].Fit != null) continue;   // an upgrade being fitted: the building itself stands there already (UpgradeLayer marks it)
            int sides = open.GetValueOrDefault(i);
            bool gone = site && b.Work!.Down && data.Buildings[b.Kind].Upgrades != null;   // a bigger one coming down: nothing smaller stands in it any more
            string? flush = site ? null : FlushRooms(s, data, i);
            string key = gone ? b.Kind + "-" : site ? b.Kind + "*" : sides != 0 ? b.Kind + "+" + sides : flush != null ? b.Kind + "+" + flush : b.Kind;
            if (!_kinds.TryGetValue(key, out var set))
            {
                var def = data.Buildings[b.Kind];
                var model = ModelOf(def, data, sides, flush);
                float wall = HeightOf(def.Model);
                // a pressurised hull carries its number: 1 is the first of its kind that was built
                var stencil = def.Pressurised && def.Special == null ? new Vector4((float)def.FootprintW / 2, (float)def.FootprintD / 2, Mathf.Min(wall * 0.45f, 1.5f), Mathf.Min(0.8f, wall * 0.26f)) : Vector4.Zero;
                _kinds[key] = set = new KindSet { Kind = b.Kind, Model = model, Stencil = stencil, Sealed = LockLayer.Sealed(def, model), Site = site, Alone = gone };
                if (def.IsHome && model.FloorY > 0) IndoorFloorY = model.FloorY;
                if (model.Parts.Any(p => p.Room != null)) cutKinds.Add(b.Kind);
            }
            set.Buildings.Add(i);
        }
        Rooms.Build(_kinds.Values.SelectMany(set => set.Buildings.Select(i => (s.Buildings[i].Id, set.Model, WorldOf(s.Buildings[i])))));
        Stands.Build(s, data, _kinds.Values.SelectMany(set => set.Buildings.Select(i => (s.Buildings[i].Id, set.Model, WorldOf(s.Buildings[i])))), HeightOfKind);
        Acting.Kinds(s);
        foreach (var set in _kinds.Values)
        {
            int n = set.Buildings.Count;
            set.State = new float[n * 4]; set.Cold = new int[n];
            set.Worlds = set.Buildings.Select(i => WorldOf(s.Buildings[i])).ToArray(); set.Ground = set.Buildings.Select(i => (float)s.Buildings[i].Z).ToArray();
            for (int k = 0; k < n; k++) { set.State[k * 4 + 1] = 1; set.State[k * 4 + 3] = Rise(s.Buildings[set.Buildings[k]]); }
            if (set.Model.Parts.Any(p => p.Room != null))
            {
                docked ??= OpenSides(s, data, (b, def) => cutKinds.Contains(b.Kind), endsToo: true, ways);
                set.Docked = set.Buildings.Select(i => docked.GetValueOrDefault(i)).ToArray();
            }
            var old = set.Alone ? Vector3.Zero : OldOf(data.Buildings[set.Kind], data);
            SiteOf? going = set.Site ? SiteOf.Of(set.Model, old) : null;
            var hull = !set.Site && data.Buildings[set.Kind].Pressurised ? HullOf(set.Model) : Vector3.Zero;
            foreach (var part in set.Site && old == Vector3.Zero ? set.Model.Parts.Concat(Pad(data.Buildings[set.Kind])) : set.Model.Parts)
            {
                if (part.OpenSite && !set.Site) continue;
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh };
                var look = Material(part, stencil: part.Layer is PartLayer.Body or PartLayer.Roof && part.Moves == null ? set.Stencil : Vector4.Zero, site: going,
                    hull: part.Layer is PartLayer.Body or PartLayer.Roof or PartLayer.RoofTrim or PartLayer.Trim && part.Moves == null ? hull : default);
                if (!set.Site && set.Docked.Length > 0 && part.Moves != null && part.Layer == PartLayer.Floor) look = InLitRoom(look);
                var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = look };
                if (part.Layer is PartLayer.Window or PartLayer.Lamp or PartLayer.Floor || part.Pad == 1) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                AddChild(node);
                var seen = new SeenMesh(mm, part.At);
                seen.Resize(n);
                set.Parts.Add((seen, node, part));
            }
            Loosen(s, set, data.Buildings[set.Kind]);
            WriteBuffers(set);
        }
        foreach (var gone in _running.Keys.Where(id => !_moving.Contains(id)).ToList()) _running.Remove(gone);
        BuildSeams(s, data);
        BuildDoors(s, data, ways);
        Vents.Clear();
        foreach (var set in _kinds.Values)
            foreach (int i in set.Buildings)
                foreach (var (at, r) in set.Model.Vents) Vents.Add((WorldOf(s.Buildings[i]) * at, r, i));
        SetCutaway(_cutaway);
        Made++;
    }

    /// <summary>Half a room's hull across and along, and its top (m): where the frost hangs from.</summary>
    static Vector3 HullOf(Model model)
    {
        Vector3 most = default;
        foreach (var p in model.Parts)
        {
            if (p.Layer is not (PartLayer.Body or PartLayer.Roof) || p.CutWall || p.Room != null) continue;
            var box = p.At * p.Mesh.GetAabb();
            most = new Vector3(Mathf.Max(most.X, Mathf.Max(box.End.X, -box.Position.X)), Mathf.Max(most.Y, box.End.Y), Mathf.Max(most.Z, Mathf.Max(box.End.Z, -box.Position.Z)));
        }
        return new Vector3(most.X, most.Z, most.Y);
    }

    /// <summary>data/room_opening.json: how cold a room is white with frost, and how long its first lights show.</summary>
    public OpeningRules? Rules { get => _rules; set => _rules = value; }
    static OpeningRules? _rules;   // the rooms' materials are made once and kept, with its numbers in them
    readonly Dictionary<string, ulong> _litUp = new(StringComparer.Ordinal);   // rooms whose hatches have just opened, and when (ms)

    /// <summary>This room has just opened: its windows show its lights for a while, by day too.</summary>
    public void LightUp(string id) => _litUp[id] = Time.GetTicksMsec();

    const int ColdSteps = 20;

    /// <summary>What the shader has to know beside a room's lights: 0 nothing, up to ColdSteps how thick its frost is, above that how bright its first lights are.</summary>
    int ColdOf(BuildingSnap b)
    {
        if (Rules is not { } rules) return 0;
        if (_litUp.Count > 0 && _litUp.TryGetValue(b.Id, out ulong at))
        {
            float left = 1 - (Time.GetTicksMsec() - at) / 1000f / rules.WindowsS;
            if (left > 0) return ColdSteps + Mathf.CeilToInt(Mathf.Min(1, left * 2) * ColdSteps);   // full for the first half, then down
            _litUp.Remove(b.Id);
        }
        return Mathf.RoundToInt(rules.FrostOn(b) * ColdSteps);
    }

    /// <summary>The rooms that stand flush against a buried home, as its look option says them (Models.FlushOf); null for any other building, or if there is none.</summary>
    static string? FlushRooms(ColonySnapshot s, GameData data, int at)
    {
        var b = s.Buildings[at]; var def = data.Buildings[b.Kind];
        if (def.Model is not ("habitat_vault" or "habitat_gallery" or "habitat_complex")) return null;
        var sides = new List<string>();
        double hw = def.FootprintW / 2, hd = def.FootprintD / 2;
        foreach (var o in s.Buildings)
        {
            var on = data.Buildings[o.Kind];
            if (o.Id == b.Id || o.Work != null || !on.Pressurised || on.Model.StartsWith("passage", StringComparison.Ordinal) || LockLayer.Shut(on)) continue;
            var (x, y) = Placement.Turn(o.X - b.X, o.Y - b.Y, -b.RotDeg);
            double turned = ((o.RotDeg - b.RotDeg) % 180 + 180) % 180;
            bool across = Math.Abs(turned - 90) < 1;
            if (!across && turned > 1 && turned < 179) continue;   // askew: only a bent tube brings those
            double ow = (across ? on.FootprintD : on.FootprintW) / 2, od = (across ? on.FootprintW : on.FootprintD) / 2, z = -y;
            void Side(int side, double gap, double along, double reach, double half)
            {
                if (Math.Abs(gap) < 0.3 && Math.Abs(along) < reach + half - 0.1) sides.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{side},{along - reach:0.#},{along + reach:0.#}"));
            }
            Side(0, -z - od - hd, x, ow, hw); Side(1, x - ow - hw, z, od, hd); Side(2, z - od - hd, x, ow, hw); Side(3, -x - ow - hw, z, od, hd);
        }
        if (sides.Count == 0) return null;
        sides.Sort(StringComparer.Ordinal);
        return string.Join(';', sides);
    }

    /// <summary>The long sides of each airlock a room stands at (1 north, 2 south), by snapshot index.</summary>
    internal static Dictionary<int, int> RoomsAtLocks(ColonySnapshot s, GameData data) => OpenSides(s, data, (_, def) => def.Model is "airlock" or "airlock_mars", endsToo: false);

    /// <summary>Of the buildings asked for, those with a room or tube on a hatch, by snapshot index, and which sides: a straight passage's long sides
    /// (1 its north, 2 its south), where its model has a way through the wall, or with endsToo all four of a room (1 north, 2 east, 4 south, 8 west).
    /// Hatches are looked up by the metre, so it stays cheap for a big base.</summary>
    static Dictionary<int, int> OpenSides(ColonySnapshot s, GameData data, Func<BuildingSnap, BuildingDef, bool> asked, bool endsToo, List<(int, int, int)>? ways = null)
    {
        var hatches = new Dictionary<(int, int), List<(double X, double Y, double Nx, double Ny, int Room, int Of)>>();
        for (int of = 0; of < s.Buildings.Count; of++)
        {
            var b = s.Buildings[of];
            var def = data.Buildings[b.Kind];
            if (b.Work != null || !def.Pressurised) continue;
            foreach (var h in Placement.Docks(def, b.X, b.Y, b.RotDeg))
            {
                // a room that stands right against another: how far it reaches to either side of the hatch, in half metres from 1.5 (7: 5 m and more)
                double half = Math.Abs(h.Nx * Math.Cos(b.RotDeg * Math.PI / 180) + h.Ny * Math.Sin(b.RotDeg * Math.PI / 180)) > 0.7 ? def.FootprintD / 2 : def.FootprintW / 2;
                int room = def.Model.StartsWith("passage", StringComparison.Ordinal) || LockLayer.Shut(def) ? 0 : Math.Clamp((int)Math.Floor((half - 1.5) * 2 + 0.01), 1, 7);
                var cell = ((int)Math.Floor(h.X), (int)Math.Floor(h.Y));
                if (!hatches.TryGetValue(cell, out var there)) hatches[cell] = there = new();
                there.Add((h.X, h.Y, h.Nx, h.Ny, room, of));
            }
        }
        var open = new Dictionary<int, int>();
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            var def = data.Buildings[b.Kind];
            if (b.Work != null || !asked(b, def)) continue;
            bool steps = Models.Models.Stepped(def.Model, def.FootprintW, def.FootprintD);
            foreach (var side in def.Docks)
            {
                if (side.Ny == 0 && !endsToo) continue;   // an end
                var (ox, oy) = Placement.Turn(side.X, side.Y, b.RotDeg);
                var (nx, ny) = Placement.Turn(side.Nx, side.Ny, b.RotDeg);
                double x = b.X + ox, y = b.Y + oy;
                for (int cx = (int)Math.Floor(x) - 1; cx <= (int)Math.Floor(x) + 1; cx++)
                    for (int cy = (int)Math.Floor(y) - 1; cy <= (int)Math.Floor(y) + 1; cy++)
                    {
                        if (!hatches.TryGetValue((cx, cy), out var there)) continue;
                        int k = there.FindIndex(h => Math.Abs(h.X - x) < 0.3 && Math.Abs(h.Y - y) < 0.3 && h.Nx * nx + h.Ny * ny < -0.99);
                        if (k < 0) continue;
                        if (!endsToo) { open[i] = open.GetValueOrDefault(i) | (side.Ny > 0 ? 1 : 2) << (side.X > 0.5 ? 2 : 0); continue; }
                        if (steps)
                        {
                            // four bits a side, one a door spot, from the west or the north (Models.DoorSpots)
                            int spot = side.Ny != 0 ? (int)((side.X + def.FootprintW / 2) / Models.Models.StepM) : (int)((def.FootprintD / 2 - side.Y) / Models.Models.StepM);
                            spot += side.Ny > 0 ? 0 : side.Ny < 0 ? 8 : side.Nx > 0 ? 4 : 12;
                            open[i] = open.GetValueOrDefault(i) | 1 << spot;
                            ways?.Add((i, spot, there[k].Of));
                            continue;
                        }
                        int at = side.Ny > 0 ? 0 : side.Ny < 0 ? 2 : side.Nx > 0 ? 1 : 3;
                        open[i] = open.GetValueOrDefault(i) | 1 << at | there[k].Room << (4 + 3 * at);
                        ways?.Add((i, at, there[k].Of));
                    }
            }
        }
        return open;
    }

    /// <summary>Roof off: the floors, furniture and colonists inside show.</summary>
    public void SetCutaway(bool on)
    {
        _cutaway = on;
        foreach (var set in _kinds.Values)
        {
            if (set.Site) { WriteBuffers(set); continue; }   // each copy by how far it is (SiteShows)
            bool cut = on && !set.Sealed, room = cut && set.Docked.Length > 0;
            foreach (var (_, node, part) in set.Parts)
            {
                // a room that is cut open keeps the shadow of its whole hull: no sun falls into it, and on the plain it looks like the building it is
                bool shade = room && part.Layer is PartLayer.Roof or PartLayer.RoofTrim;
                node.Visible = shade || UpgradeLayer.Shows(part, cut);
                if (part.Layer is PartLayer.Roof or PartLayer.RoofTrim) node.CastShadow = shade ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.On;
            }
        }
    }

    /// <summary>From here on a site has its last panel on (parts.gdshader, CLOSED).</summary>
    const float ClosedFrom = 0.95f;

    /// <summary>What a site draws. While it is open its frame stands at full height with the floor and the furniture in it, whatever the roofs are, but never the low walls
    /// that stand in for the hull when the roofs are off: they would lie in the hull's own place. Once it is closed it is a building like any other.</summary>
    static bool SiteShows(ModelPart part, float rise, bool cut) =>
        part.Pad != 0 || (rise >= ClosedFrom - 0.001f ? UpgradeLayer.Shows(part, cut) : !part.CutWall && part.Room == null);

    public bool Cutaway => _cutaway;

    public int Made { get; private set; }

    /// <summary>The buildings one can look into with their roofs off (snapshot indices): they stand, and there is something under their roof.</summary>
    public IReadOnlyList<int> WithInside() =>
        _kinds.Values.Where(set => !set.Site && !set.Sealed && set.Parts.Any(p => p.Part.Layer == PartLayer.Floor)).SelectMany(set => set.Buildings).ToList();

    public void PiecesOf(int building, List<Roofs.Piece> into)
    {
        foreach (var set in _kinds.Values)
        {
            int k = set.Site || set.Sealed ? -1 : set.Buildings.IndexOf(building);
            if (k < 0) continue;
            foreach (var (mesh, node, part) in set.Parts)
            {
                bool roof = part.Layer is PartLayer.Roof or PartLayer.RoofTrim;   // as in SetCutaway
                if (UpgradeLayer.Shows(part, true) == UpgradeLayer.Shows(part, false)) continue;
                into.Add(new Roofs.Piece(mesh, k, node.MaterialOverride, roof ? GeometryInstance3D.ShadowCastingSetting.On : node.CastShadow, part.Layer != PartLayer.Floor, roof && set.Docked.Length > 0));
            }
            return;
        }
    }

    /// <summary>Once a frame: only the buildings in view are drawn.</summary>
    public void See()
    {
        foreach (var set in _kinds.Values) foreach (var (mesh, node, _) in set.Parts) if (node.Visible) mesh.See();
        _seams?.See();
    }

    /// <summary>Every vent of the base in the scene, and the snapshot building it belongs to.</summary>
    public readonly List<(Vector3 At, float R, int Building)> Vents = new();

    readonly List<bool> _site = new();   // per snapshot building: drawn as a site

    /// <summary>Half the size and the height of the building an upgrade goes over; zero for any other. One that looks the same afterwards has nothing of its own to show till then.</summary>
    static Vector3 OldOf(BuildingDef def, GameData data) =>
        def.Upgrades != null && data.Buildings.TryGetValue(def.Upgrades, out var old) ? new Vector3((float)old.FootprintW / 2, old.Model == def.Model ? 1000 : HeightOf(old.Model), (float)old.FootprintD / 2) : Vector3.Zero;

    /// <summary>What lies on a site before its building does: the pad it will stand on, stakes at its corners and a string from each to the next.</summary>
    static IEnumerable<ModelPart> Pad(BuildingDef def)
    {
        float w = (float)def.FootprintW, d = (float)def.FootprintD, hx = w / 2 + 0.35f, hz = d / 2 + 0.35f;
        yield return new ModelPart(MeshMerge.Edged(new BoxMesh { Size = new Vector3(w + 1.6f, PadM, d + 1.6f) }), new Transform3D(Basis.Identity, new Vector3(0, PadM / 2 - 0.02f, 0)), new Color(0.50f, 0.27f, 0.17f), PartLayer.Trim, Models.HullLook.Soil) { Pad = 1 };
        Color post = new(0.85f, 0.83f, 0.78f, 0.7f), flag = new(1f, 0.42f, 0.1f, 0.7f);
        var bits = new List<(Mesh, Transform3D, Color)>();
        void Bit(float x, float y, float z, float sx, float sy, float sz, Color c) => bits.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(Basis.Identity, new Vector3(x, y, z)), c));
        foreach (float x in new[] { -hx, hx }) foreach (float z in new[] { -hz, hz }) { Bit(x, 0.45f, z, 0.07f, 0.9f, 0.07f, post); Bit(x, 0.88f, z, 0.09f, 0.12f, 0.09f, flag); }
        foreach (float z in new[] { -hz, hz }) Bit(0, 0.6f, z, 2 * hx, 0.025f, 0.025f, flag);
        foreach (float x in new[] { -hx, hx }) Bit(x, 0.6f, 0, 0.025f, 0.025f, 2 * hz, flag);
        yield return new ModelPart(MeshMerge.Build(bits), Transform3D.Identity, null, PartLayer.Trim, 0f) { Pad = 2 };
    }
    const float PadM = 0.08f;

    /// <summary>Every site drawn this far (--sites-at 0.97), for pictures: the game itself knows nothing of it.</summary>
    public static float? SitesAt;

    /// <summary>How far a building is: 1 standing; a site by its work done; one coming down goes the other way.</summary>
    static float Rise(BuildingSnap b)
    {
        if (b.Work is not { } w) return 1f;
        if (SitesAt is { } held) return held;
        if (w.Levelling) return 0f;   // the ground first: stakes mark it (CrateLayer), nothing stands till it is level
        float done = Mathf.Round((float)(w.Down ? w.Done : w.Built) * 200) / 200;   // quantised: a buffer rewrite every half percent, not every tick
        return Mathf.Clamp(w.Down ? 1 - done : done, 0.001f, 1);
    }

    public BuildingLayer() => AddChild(_doors);

    /// <summary>The doors of the rooms cut open: where each stands, and which room is behind it. An airlock has a door of its own.</summary>
    void BuildDoors(ColonySnapshot s, GameData data, List<(int, int, int)> ways)
    {
        var at = new Dictionary<int, (Model Model, Transform3D World)>();
        foreach (var set in _kinds.Values) if (!set.Site && set.Model.Doors.Count > 0) for (int k = 0; k < set.Buildings.Count; k++) at[set.Buildings[k]] = (set.Model, set.Worlds[k]);
        _doors.Build(s, ways.Where(w => at.ContainsKey(w.Item1)).SelectMany(w => at[w.Item1].Model.Doors.Where(d => d.Bit == w.Item2)
            .Select(d => (w.Item1, w.Item3, at[w.Item1].World * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(d.YawDeg)), d.At), !LockLayer.Shut(data.Buildings[s.Buildings[w.Item3].Kind])))));
    }

    public bool NeedsBuild(ColonySnapshot s)
    {
        if (s.LayoutVersion != _layout || s.Buildings.Count != _site.Count) return true;
        for (int i = 0; i < _site.Count; i++) if (_site[i] != (s.Buildings[i].Work != null)) return true;   // taking it down began
        return false;
    }

    /// <summary>No air one can count on in there: filling, holed, or closed up. Nobody goes in, its lights are out and the doors to it are shut.</summary>
    internal static bool ShutIn(BuildingSnap b) => b.Room is { Stage: RoomStage.Pumping or RoomStage.Closed or RoomStage.Opening } || b.Hole is HolePhase.Shut or HolePhase.Curing or HolePhase.Filling;

    readonly DoorLayer _doors = new();

    /// <summary>Per snapshot: the state of each building, written only where it changed.</summary>
    public void Apply(ColonySnapshot s)
    {
        _doors.Apply(s);
        // who is awake in which building: a room with people in it is lit, one where everybody sleeps burns a night light
        _awake.Clear();
        foreach (var c in s.Colonists)
            if (c.Alive && !c.Outside && c.Doing != CrewDoing.Sleeping && c.AtId != null) _awake.Add(c.AtId);
        // the tint follows how much of the building's power went missing, not its worst part:
        // a base whose bunks dropped but whose life support runs is lightly marked, not drawn as dead
        var missingW = new Dictionary<string, double>(StringComparer.Ordinal);
        var anyCut = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in s.Cuts)
        {
            if (c.Spare) continue;
            anyCut.Add(c.BuildingId);
            if (c.Resource == "power") missingW[c.BuildingId] = missingW.GetValueOrDefault(c.BuildingId) + Math.Max(0, c.AskedPerS - c.GotPerS);
        }
        foreach (var set in _kinds.Values)
        {
            for (int k = 0; k < set.Buildings.Count; k++)
            {
                var b = s.Buildings[set.Buildings[k]];
                bool stopped = b.Off || b.WornOut || b.Work != null;
                float g = b.Work != null ? 1f : b.WornOut ? 0.3f : b.Off ? 0.42f : 1f;
                float cut = 0f;
                if (!stopped && anyCut.Contains(b.Id))
                {
                    double miss = missingW.GetValueOrDefault(b.Id), asked = miss + Math.Max(0, b.PowerW);
                    cut = asked > 1 ? 0.15f + 0.45f * (float)(miss / asked) : 0.35f;
                    cut = Mathf.Round(cut * 20) / 20; // quantised, so small swings do not rewrite the buffers
                }
                bool powered = !stopped && b.PowerW > 1;
                bool shutIn = ShutIn(b);   // nobody in there: it lights up when it opens
                // its lights: none without power, a third while nobody is up inside, all of them with people about (the shader dims them by day)
                float r = stopped || shutIn ? 0f : !powered ? 0.12f : _awake.Contains(b.Id) ? 1f : GrowLight(b) is { } grow ? 0.12f + 0.88f * grow : !b.Indoor ? 1f : 0.32f;
                if (set.Docked.Length > 0) s_roomLight[b.Id] = 1 + Mathf.RoundToInt(r * 15);
                int o = k * 4;
                float rise = Rise(b);
                int cold = set.Site ? 0 : ColdOf(b);
                if (set.Site) Stands.Work(b.Id, rise);
                if (set.State[o] != r || set.State[o + 1] != g || set.State[o + 2] != cut || set.State[o + 3] != rise || set.Cold[k] != cold)
                {
                    set.Cold[k] = cold;
                    set.State[o] = r; set.State[o + 1] = g; set.State[o + 2] = cut; set.State[o + 3] = rise;
                    set.Dirty = true;
                }
            }
            if (set.Dirty) WriteBuffers(set);
            if (set.Groups is { } groups)
                for (int k = 0; k < set.Buildings.Count; k++)
                    for (int g = 0; g < groups.Length; g++) set.Running[k].Want[g] = Machines.Book.Speed(groups[g], s.Buildings[set.Buildings[k]], set.SweptM);
        }
    }

    /// <summary>How much of the light they want a crop's lamps give (0 to 1, in tenths); null for a building that grows nothing. A greenhouse whose lamps
    /// wait for spare power stands dim at night, as its card says.</summary>
    static float? GrowLight(BuildingSnap b)
    {
        float? light = null;
        foreach (var p in b.Parts)
            if (p.Crop) light = Math.Max(light ?? 0, p.Run > 0 && p.In.Any(i => i.Resource == "power") ? Mathf.Round((float)Math.Min(1, p.Run / Math.Max(p.Want, 1e-9)) * 10) / 10 : 0);
        return light;
    }

    // ---- what moves while its machine runs

    readonly Dictionary<string, Machines.Running> _running = new(StringComparer.Ordinal);   // by building id: a new layout does not set a machine back
    readonly HashSet<string> _moving = new(StringComparer.Ordinal);
    Transform3D[] _moved = Array.Empty<Transform3D>(), _drawn = Array.Empty<Transform3D>();
    float[] _glow = Array.Empty<float>();

    /// <summary>Ties a kind's loose parts to their rules (data/machines.json).</summary>
    void Loosen(ColonySnapshot s, KindSet set, BuildingDef def)
    {
        if (set.Site || Machines.Book.Of(def.Model) is not { } groups) return;
        set.JointPart = Enumerable.Range(0, set.Parts.Count).Where(i => set.Parts[i].Part.Moves != null).ToArray();
        set.Joints = Machines.Tie(set.JointPart.Select(i => set.Parts[i].Part.Moves!).ToList(), groups, def.Model);
        set.Groups = groups;
        set.SweptM = (float)(def.Parts.FirstOrDefault(p => p.Type == PartType.Generator && p.Law == "wind")?.Get("rotor_radius_m", 0) ?? 0);
        set.ReachM = new Vector2((float)def.FootprintW, (float)def.FootprintD).Length() / 2 + set.SweptM; set.HighM = HeightOfKind(set.Kind) + set.SweptM;
        set.Running = set.Buildings.Select(i =>
        {
            string id = s.Buildings[i].Id;
            _moving.Add(id);
            if (!_running.TryGetValue(id, out var run) || run.Want.Length != groups.Length) _running[id] = run = new Machines.Running(groups, id);
            run.Posed = false;
            return run;
        }).ToArray();
        if (_moved.Length < set.Joints.Length) { _moved = new Transform3D[set.Joints.Length]; _drawn = new Transform3D[set.Joints.Length]; _glow = new float[set.Joints.Length]; }
    }

    /// <summary>What flew off a machine this frame: where, which way is out of it, how many a second.</summary>
    public readonly List<(Machines.Spray What, Vector3 At, float PerS)> Sprays = new();

    /// <summary>Nothing moves: to time what the moving costs (--frame-times).</summary>
    public bool Still;

    /// <summary>Once a frame, before See: every machine runs on, and those in view are drawn where they have come to. dt: view seconds, 0 on pause.</summary>
    public void Move(double dt)
    {
        Sprays.Clear();
        if (Still) return;
        foreach (var set in _kinds.Values)
        {
            if (set.Groups is not { } groups) continue;
            bool wrote = false;
            for (int k = 0; k < set.Running.Length; k++)
            {
                var run = set.Running[k];
                if (!run.Step(groups, (float)dt) && run.Posed) continue;
                ref var world = ref set.Worlds[k];
                if (!SeenMesh.Sees(world.Origin, set.ReachM, set.HighM)) { run.Posed = false; continue; }
                run.Posed = wrote = true;
                Machines.Pose(set.Joints, groups, run, _moved, _drawn, _glow);
                for (int j = 0; j < set.Joints.Length; j++)
                {
                    var (mesh, _, part) = set.Parts[set.JointPart[j]];
                    PutAt(mesh.All, k * 16, world * _drawn[j]);
                    if (part.Moves!.Hot) mesh.All[k * 16 + 12] = _glow[j];
                }
                if (dt > 0)
                    for (int g = 0; g < groups.Length; g++)
                        foreach (var fx in groups[g].Sprays)
                        {
                            float u = run.Share(groups, g);
                            if (run.Speed[g] <= 0 || u < fx.From || u > fx.To) continue;
                            for (int j = 0; j < set.Joints.Length; j++)
                                if (set.Joints[j].Hinge.Name == fx.Part) Sprays.Add((fx.What, world * (_drawn[j] * fx.At), fx.PerS * Mathf.Min(1, run.Speed[g])));
                        }
            }
            if (wrote) foreach (int i in set.JointPart) set.Parts[i].Mesh.Changed();
        }
    }

    static void PutAt(float[] buf, int o, Transform3D xf)
    {
        var bs = xf.Basis;
        buf[o + 0] = bs.Column0.X; buf[o + 1] = bs.Column1.X; buf[o + 2] = bs.Column2.X; buf[o + 3] = xf.Origin.X;
        buf[o + 4] = bs.Column0.Y; buf[o + 5] = bs.Column1.Y; buf[o + 6] = bs.Column2.Y; buf[o + 7] = xf.Origin.Y;
        buf[o + 8] = bs.Column0.Z; buf[o + 9] = bs.Column1.Z; buf[o + 10] = bs.Column2.Z; buf[o + 11] = xf.Origin.Z;
    }

    /// <summary>Per building of the snapshot the layer was built from: how brightly its lights fall on the ground round it (0 to 1).</summary>
    public float[] GroundLight(ColonySnapshot s)
    {
        var light = new float[s.Buildings.Count];
        foreach (var set in _kinds.Values)
        {
            float shines = set.Model.Parts.Any(p => p.Layer == PartLayer.Window) ? 1f : set.Model.Parts.Any(p => p.Layer == PartLayer.Lamp || p.Moves is { Hot: true }) ? 0.6f : 0f;
            bool fire = set.Groups != null && shines < 1 && !set.Model.Parts.Any(p => p.Layer == PartLayer.Lamp);   // lit by its melt alone: dark once that is cold
            if (shines > 0) for (int k = 0; k < set.Buildings.Count; k++) if (set.Buildings[k] < light.Length) light[set.Buildings[k]] = shines * (!fire ? set.State[k * 4] : set.Running[k].Want.Max() > 0 ? 1 : 0);
        }
        return light;
    }

    /// <summary>Where a machine's own lamps stand on the plain (centre and half size, metres); null for a kind with windows, which shines all round.</summary>
    public (float X, float Z, float Hx, float Hz)? LampsOf(BuildingSnap b)
    {
        if (!_kinds.TryGetValue(b.Kind, out var set) || set.Model.Parts.Any(p => p.Layer == PartLayer.Window)) return null;
        foreach (var p in set.Model.Parts)
            if (p.Layer == PartLayer.Lamp || p.Moves is { Hot: true })
            {
                var box = WorldOf(b) * (p.At * p.Mesh.GetAabb());
                var at = box.GetCenter();
                return (at.X, at.Z, box.Size.X / 2, box.Size.Z / 2);
            }
        return null;
    }

    void WriteBuffers(KindSet set)
    {
        int n = set.Buildings.Count;
        foreach (var (mm, _, part) in set.Parts)
        {
            var buf = mm.All;
            for (int k = 0; k < n; k++)
            {
                float rise = set.State[k * 4 + 3];
                var world = set.Worlds[k];
                if (rise <= 0 || set.Site && !SiteShows(part, rise, _cutaway && !set.Sealed)) world = world * new Transform3D(Basis.FromScale(Vector3.Zero), Vector3.Zero);   // its ground is not level yet, or it is not for how the site stands now
                var xf = world * part.At;
                int o = k * 16;
                PutAt(buf, o, xf);
                buf[o + 12] = part.Moves is { Hot: true } ? 0 : set.State[k * 4] + 2 * set.Cold[k]; buf[o + 13] = set.State[k * 4 + 1] + 2 * ((k + 1) % 100); buf[o + 14] = part.Room != null && set.Site ? 0 : set.Site ? rise : part.Room != null ? set.Docked[k] + Mathf.Min(0.99f, set.State[k * 4 + 2]) : set.State[k * 4 + 2]; buf[o + 15] = set.Ground[k];
            }
            mm.Changed();
        }
        foreach (var run in set.Running) run.Posed = false;   // its loose parts were put back where they rest
        set.Dirty = false;
    }

    /// <summary>A building's place in the scene: sim x east, y north -> Godot x, -z; turned about up.</summary>
    public static Transform3D WorldOf(BuildingSnap b) =>
        new(new Basis(Vector3.Up, Mathf.DegToRad(-(float)b.RotDeg)), new Vector3((float)b.X, (float)b.Z, (float)-b.Y));

    /// <summary>Short tags over buildings something holds up, while the colony is small enough to read them.</summary>
    public void Labels(ColonySnapshot s, IReadOnlyDictionary<string, MarsColony.Advice.MapTag> tags)
    {
        int i = 0;
        _atWork.Clear();
        if (tags.Count > 0)
        {
            foreach (var c in s.Colonists) if (c.Doing == CrewDoing.Building && c.AtId != null) _atWork[c.AtId] = _atWork.GetValueOrDefault(c.AtId) + 1;
            foreach (var b in s.Buildings)
            {
                if (!tags.TryGetValue(b.Id, out var tag)) continue;
                if (i >= _labels.Count)
                {
                    var l = new WorldTag();
                    AddChild(l);
                    _labels.Add(l);
                }
                var lab = _labels[i++];
                lab.Text = tag.Text;
                (lab.Stem, lab.Chip, lab.Priority) = (!tag.Chip, tag.Chip, tag.Chip ? 0 : 3);   // a chip makes way for what matters
                lab.Modulate = MetalPaint.ToneInk(tag.Tone, MetalPaint.Ink);
                var def = Mathf.Max((float)b.HalfX, (float)b.HalfY);
                lab.Position = new Vector3((float)b.X, (float)b.Z + HeightOfKind(b.Kind) + (tag.Chip ? 0 : 1.2f + def * 0.05f), (float)-b.Y);
                lab.People = tag.Chip ? 0 : Math.Min(_atWork.GetValueOrDefault(b.Id), MostFigures);
                lab.Visible = true;
            }
        }
        for (; i < _labels.Count; i++) _labels[i].Visible = false;
    }

    readonly Dictionary<string, int> _atWork = new(StringComparer.Ordinal);   // who builds where, for the figures on a site's tag
    const int MostFigures = 6;

    readonly Dictionary<string, float> _heights = new(StringComparer.Ordinal);
    public float HeightOfKind(string kind) => _heights.TryGetValue(kind, out var h) ? h : 3f;

    /// <summary>
    /// Bakes every kind's model while the game loads, before the first frame is drawn. A model bake makes a few hundred throwaway
    /// primitive meshes (each a GPU buffer) on the main thread; done lazily, the first site of a kind baked it in the middle of a
    /// live frame. On AMD's Vulkan driver a bake landing in the first frames after start (a grow module site at 10x shows up on
    /// frame 1) left the frame's present spinning forever (branch task/m1-build-fix). Baked here, no kind bakes mid-game, so
    /// placing the first of a kind never hitches either. Returns the time it took (ms).
    /// </summary>
    public static double Prewarm(GameData data)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var def in data.Buildings.Values) if (def.Fit == null) ModelOf(def, data);
        _ = Models.Models.Crate();
        return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    public void RememberHeights(GameData data)
    {
        foreach (var (id, def) in data.Buildings) _heights[id] = def.Parts.FirstOrDefault(p => p.Type == PartType.Generator && p.Law == "wind") is { } wind ? (float)wind.Get("hub_height_m", 20) + 2 : HeightOf(def.Model);
    }

    /// <summary>Model heights (m), from the old view data's heights for these models.</summary>
    public static float HeightOf(string model) => model switch
    {
        "habitat_h1" => 4.9f, "airlock" => 3.3f, "airlock_mars" => 3.3f, "suit_hall" => 3.2f, "solar_tile" => 2.6f, "battery_bank" => 1.9f, "battery_hall" => 3.2f, "solar_array" => 1.8f, "water_works" => 4f, "supply_works" => 5f, "steelworks" => 7.5f, "glass_furnace" => 3.2f, "gas_plant" => 7.8f, "storage_yard" => 1.6f, "hamster_wheel" => 2.4f, "regolith_panel" => 2.6f, "radiator_field" => 3.0f, "kilopower" => 5.6f, "surface_reactor" => 7.6f, "fission_plant" => 5.6f, "reactor_radiator" => 3.0f,
        "command_hub" => 3.4f, "command_hub_2" => 6.7f, "command_hub_3" => 9.8f, "common_room" => 3.0f, "grow_module" => 2.8f, "wind_turbine" or "wind_spiral" => 22f, "comms_mast" => 11.6f, "laser_link" => 3.5f, "cargo_pad" => 1.2f, "charging_pad" => 1.4f,
        "ice_drill" => 3.9f, "ice_melter" => 1.8f, "water_recycler" => 2.0f, "water_tank" => 1.9f, "ice_well" => 5.2f, "ice_pipeline" => 2.2f,
        "oxygen_unit" => 2.1f, "oxygen_unit_twin" => 2.5f, "oxygen_works" => 5.0f, "stack_skid" => 2.2f, "gas_works" => 6.5f, "air_plant" => 7.0f,
        "amine_scrubber" => 3.0f, "gas_tanks" => 2.0f,   // old devices.json view.height of each (the air pass)
        "habitat_inflatable" => 5.6f, "habitat_vault" => 3.0f, "habitat_gallery" or "habitat_complex" => 4.6f, "passage" => 2.2f, "passage_buried" => 2.4f,   // habitats (12-21)
        "composter" => 2.4f, "greenhouse" or "grow_bay" => 2.8f, "farm_hall" => 4.6f, "algae_tanks" => 2.6f, "protein_plant" => 3.2f, "food_works" => 6.0f,   // the food ladder (old view.height)
        "wash_booth" or "gym_room" => 3.0f,
        _ => 2.5f,
    };

    static Color AccentOf(string band) => band switch
    {
        "life_support" => ViewStyle.LifeSupportTeal,
        "homes" => new Color(0.55f, 0.62f, 0.85f),
        "food" => new Color(0.45f, 0.72f, 0.35f),
        "industry" => new Color(0.78f, 0.55f, 0.32f),
        "research" => new Color(0.62f, 0.45f, 0.82f),
        _ => ViewStyle.Structure,
    };

    /// <summary>Paints a loose node model (a rover, a wreck) with the buildings' own shader: dust, worn edges and grime, so it belongs beside
    /// them. The plain parts under each node become one mesh: a rover is some 140 parts, and each would be drawn again for every shadow.</summary>
    public static void Weather(Node node)
    {
        var parts = new List<(Mesh, Transform3D, Color)>();
        foreach (var child in node.GetChildren())
        {
            Weather(child);
            if (child is not MeshInstance3D { Visible: true, Mesh: { } mesh, MaterialOverride: StandardMaterial3D { EmissionEnabled: false, Transparency: BaseMaterial3D.TransparencyEnum.Disabled, AlbedoTexture: null } mat } mi || mi.GetChildCount() > 0) continue;
            float surface = mat.Roughness >= 0.95f ? Models.HullLook.Soil : mat.Roughness < 0.35f && mat.AlbedoColor.Luminance < 0.3f ? Models.HullLook.Glass : 0.8f;
            parts.Add((mesh, mi.Transform, mat.AlbedoColor with { A = surface }));
            node.RemoveChild(mi);
            mi.Free();
        }
        if (parts.Count > 0) node.AddChild(new MeshInstance3D { Mesh = Models.MeshMerge.Build(parts), MaterialOverride = VertexMaterial() });
    }

    /// <param name="stateful">False for models drawn with no building state behind them (crates, ships, hanging suits).</param>
    static ShaderMaterial Material(ModelPart part, bool stateful = true, Vector4 stencil = default, SiteOf? site = null, Vector3 hull = default)
    {
        if (part.Room is { } room) return RoomMaterial(room);
        bool hot = part.Moves is { Hot: true }, rotor = part.Moves?.Name == "rotor";
        var key = (part.Colour, part.Layer, part.Surface, part.Moves == null ? 0 : hot ? 2 : rotor ? 3 : 1, stateful, stencil, site, site == null ? default : part.At, part.Pad, hull);
        if (Materials.TryGetValue(key, out var m)) return m;
        if (part.Pad == 1) return Materials[key] = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/pad.gdshader"), RenderPriority = -2 };
        _shader ??= GD.Load<Shader>("res://art/shaders/parts.gdshader");
        if (site != null) _siteShader ??= new Shader { Code = _shader.Code.Replace("render_mode cull_back;", "render_mode cull_disabled;\n#define SITE") };
        m = new ShaderMaterial { Shader = site != null ? _siteShader : _shader };
        if (site is { } going)
        {
            m.SetShaderParameter("part_at", new Projection(part.At));
            m.SetShaderParameter("span", going.Span); m.SetShaderParameter("span_from", going.From);
            m.SetShaderParameter("tall", going.Top); m.SetShaderParameter("old", going.Old); m.SetShaderParameter("pad", (float)part.Pad);
        }
        m.SetShaderParameter("base_colour", part.Colour ?? Colors.White);
        m.SetShaderParameter("vertex_colour", part.Colour == null ? 1f : 0f);
        m.SetShaderParameter("surface", part.Surface);
        m.SetShaderParameter("window", part.Layer == PartLayer.Window ? 1f : 0f);
        m.SetShaderParameter("lamp", part.Layer == PartLayer.Lamp ? 1f : 0f);
        m.SetShaderParameter("body", part.Layer is PartLayer.Body or PartLayer.Roof ? 1f : 0f);
        m.SetShaderParameter("inside", part.Layer == PartLayer.Floor ? 1f : 0f);
        m.SetShaderParameter("stateful", stateful ? 1f : 0f);
        m.SetShaderParameter("loose", part.Moves != null ? 1f : 0f);
        m.SetShaderParameter("hot", hot ? 1f : 0f);
        m.SetShaderParameter("hoisted", rotor ? 1f : 0f);
        m.SetShaderParameter("stencil", stencil);
        m.SetShaderParameter("hull", hull);
        Materials[key] = m;
        return m;
    }

    static ShaderMaterial RoomMaterial(CutRoom room)
    {
        if (RoomMaterials.TryGetValue(room, out var m)) return m;
        _shader ??= GD.Load<Shader>("res://art/shaders/parts.gdshader");
        _roomShader ??= new Shader { Code = _shader.Code.Replace("render_mode cull_back;", "render_mode cull_disabled;\n#define ROOM") };
        var look = Inside.Book;
        m = new ShaderMaterial { Shader = _roomShader };
        m.SetShaderParameter("vertex_colour", 1f);
        m.SetShaderParameter("room_half", new Vector3(room.Half.X, room.Half.Y, room.Chamfer));
        m.SetShaderParameter("room_shape", new Vector4((int)room.Shape, room.LieM, room.AlongZ ? 1 : 0, room.MidX));
        Vector3 Lin(Color c) { var l = c.SrgbToLinear(); return new Vector3(l.R, l.G, l.B); }
        m.SetShaderParameter("room_section", room.Section); m.SetShaderParameter("room_stripe", room.Stripe);
        m.SetShaderParameter("room_lane", room.Lane); m.SetShaderParameter("room_dusty", room.Dusty);
        m.SetShaderParameter("room_up", new Vector2(room.KneeY, room.TopY));
        m.SetShaderParameter("room_hides", look.RoofHidesM * room.RoofShare); m.SetShaderParameter("room_fill", room.Look != null ? look.RoomFill : 0f);
        m.SetShaderParameter("room_fittings", look.CeilingFittings);
        if (_rules != null) { m.SetShaderParameter("room_rime", _rules.Rime); m.SetShaderParameter("room_rime_colour", Lin(_rules.RimeColour)); }
        m.SetShaderParameter("room_opens", new Vector2(look.OpenFrom, look.OpenAt));
        m.SetShaderParameter("room_turns", new Vector2(look.TurnsFrom, look.TurnsTo));
        m.SetShaderParameter("room_sill", new Vector3(look.SillM + room.FloorUp, look.FrameM, look.TallM + room.FloorUp)); m.SetShaderParameter("room_floor", room.FloorUp); m.SetShaderParameter("room_line", look.SillLineM);
        m.SetShaderParameter("room_west", room.WestTop > 0 ? room.WestTop : look.SillM + room.FloorUp); m.SetShaderParameter("room_ways", (float)room.Ways); m.SetShaderParameter("room_neck", room.Neck); m.SetShaderParameter("room_step", room.Step);
        m.SetShaderParameter("room_dark", new Vector2(look.Daylight, look.Nightlight));
        m.SetShaderParameter("room_light", room.Light);
        m.SetShaderParameter("room_from", room.LightFrom);
        m.SetShaderParameter("room_size", room.LightSize);
        m.SetShaderParameter("room_bounce", look.Bounce);
        m.SetShaderParameter("lamp_a", room.Lamps.Select(l => l.A).ToArray());
        m.SetShaderParameter("lamp_b", room.Lamps.Select(l => l.B).ToArray());
        var warm = Lin(room.Look?.Lamp ?? look.Lamp);
        m.SetShaderParameter("lamp_colour", room.Lamps.Select((_, i) => warm * (room.Look?.Powers ?? look.Lamps)[i]).ToArray());
        m.SetShaderParameter("spot_at", Enumerable.Range(0, 8).Select(i => i < room.Spots.Length ? new Vector4(room.Spots[i].At.X, room.Spots[i].At.Y, room.Spots[i].At.Z, room.Spots[i].Reach) : Vector4.Zero).ToArray());
        m.SetShaderParameter("spot_colour", Enumerable.Range(0, 8).Select(i => i < room.Spots.Length ? new Vector3(room.Spots[i].Colour.R, room.Spots[i].Colour.G, room.Spots[i].Colour.B) * look.Glow : Vector3.Zero).ToArray());
        return RoomMaterials[room] = m;
    }

    /// <summary>A shared parts material for a plain colour (the colonists' layer uses it too).</summary>
    /// <summary>One model standing alone at a spot, full height and fully powered (the --thumb switch: card pictures are renders of the real model).</summary>
    public static Node3D Lone(BuildingDef def, GameData data, Vector3 at, float built = 1)
    {
        if (built < 1) return Lone(ModelOf(def, data), at, def, data, built);
        var node = Lone(ModelOf(def, data), at, moves: Machines.Book.Of(def.Model));
        LockLayer.Hang(node, def);
        return node;
    }

    public static Node3D Lone(Models.Model model, Vector3 at, BuildingDef? def = null, GameData? data = null, float built = 1, Machines.Group[]? moves = null, bool open = false)
    {
        // its loose parts where its first keys put them
        var loose = model.Parts.Where(p => p.Moves != null).ToList();
        var drawn = new Transform3D[loose.Count];
        if (moves != null) Machines.Pose(Machines.Tie(loose.Select(p => p.Moves!).ToList(), moves, "model"), moves, new Machines.Running(moves), new Transform3D[loose.Count], drawn, new float[loose.Count]);
        SiteOf? site = def == null ? null : SiteOf.Of(model, Vector3.Zero);
        var root = new Node3D { Position = at };
        foreach (var part in def == null ? model.Parts : model.Parts.Concat(Pad(def)))
        {
            if (def == null && !open && part.Layer == PartLayer.Floor) continue;   // its roof is on: floors and furniture stay out of the picture, as in the game
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = part.Mesh, InstanceCount = 1 };
            mm.SetInstanceTransform(0, moves != null && part.Moves != null ? drawn[loose.IndexOf(part)] : part.At);
            mm.SetInstanceCustomData(0, new Color(part.Moves is { Hot: true } ? 1 : 0, 1, def == null ? 0 : built, 0));
            root.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Material(part, site: site) });
        }
        return root;
    }

    /// <summary>The shared material for one model part (other layers draw models too: the landers).</summary>
    public static ShaderMaterial PartMaterial(ModelPart part) => Material(part, stateful: false);

    /// <summary>The same for a thing that moves about (rovers): its dirt goes along with it.</summary>
    public static ShaderMaterial RoverMaterial() => Material(new ModelPart(new BoxMesh(), Transform3D.Identity, null, PartLayer.Trim, 0f) { Moves = new Hinge("rover", null, Vector3.Zero, Basis.Identity) }, stateful: false);

    public static ShaderMaterial VertexMaterial() => Material(new ModelPart(new BoxMesh(), Transform3D.Identity, null, PartLayer.Trim, 0f), stateful: false);
}
