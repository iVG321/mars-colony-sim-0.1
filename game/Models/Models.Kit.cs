namespace MarsColony.View.Models;

/// A place for somebody in a room: a bed, a seat, a seat at a desk, a machine they stand at.
public enum IndoorSpot { Bunk, Chair, Desk, Station, Saddle, Bench }   // Saddle: an exercise bike; Bench: on their feet before a workbench

/// The kit models (placeholder-models brief, 2026-11-16): simple primitive shapes for the kinds that drew as grey boxes.
public static partial class Models
{
    private static readonly HashSet<string> KitLooks = new(StringComparer.Ordinal)
    {
        "wash_booth", "medbay_room",   // the water looks moved to Models.Water.cs (asset pass 10)
        "block_wall", "pod_room", "inflatable_hab", "hall_hab", "vault_hab", "press", "radiator_array",
        "hub_room", "command_hub", "habitat_room", "gym_room", "corridor_room", "lab_room", "grow_room", "tube_joint",   // grow_room: the greenhouses (Models.Food.cs, asset pass 9)
        "suitport_shell",   // the airlock (Models.Airlock.cs, asset pass 3)
        "workshop_shell",   // the workshop (Models.Workshop.cs, asset pass 4)
    };

    /// One look baked for one footprint, height, accent and variant: its shared meshes and the crew's places in it (model frame).
    private sealed class KitBake
    {
        public required ArrayMesh Body;
        public ArrayMesh? Accent, Inside, Roof, RoofAccent, Windows, Lamps;
        public List<(Hinge Hinge, ArrayMesh Mesh, PartLayer Layer)> Loose = new();
        public required List<(IndoorSpot Spot, Vector3 At, float YawDeg)> Places;
        public List<(int Bit, Vector3 At, float YawDeg)> Doors = new();
        public (Vector3 Centre, float RingM)? Floor;
        public (ArrayMesh Mesh, CutRoom Room)? Cut;
        public float FloorY = KitFloorM;   // the crew's floor height (the airlock's is up in its vessel)
    }

    private static readonly Dictionary<string, KitBake> KitMeshes = new(StringComparer.Ordinal);

    public static int KitMeshCount => KitMeshes.Count;

    private static Model KitModel(string look, float w, float d, float h, Color accent, string? variant = null, int tier = 1)
    {
        string key = $"{look}|{w}|{d}|{h}|{accent.ToHtml()}|{variant}|{tier}";
        if (!KitMeshes.TryGetValue(key, out var baked))
        {
            // the baked meshes: the body (walls, always shown), its accent, the interior (floor and furniture, shown with the roof off) and the roof
            // (shown with the roof on).
            var p = new KitParts(accent, variant) { Tier = tier, Steps = Stepped(look == "quarters_room" ? "habitat_h1" : look, w, d), Look = View.Inside.Book.Rooms.GetValueOrDefault(look == "grow_room" ? variant ?? look : look == "buried_home" ? BuriedKind(variant) : look == "quarters_room" ? "habitat_h1" : look) };
            Action<KitParts, float, float, float> build = look switch
            {
                "suitport_shell" => AirlockLock,   // the airlock (Models.Airlock.cs)
                "suit_hall" => SuitHall,           // Models.SuitHall.cs
                "command_hub" => CommandHub,       // the colony base (Models.Command.cs)
                "grow_module" => GrowModule,       // Models.Build.cs
                "grow_room" => GrowRoom,           // the greenhouses, grow bay and farm hall (Models.Food.cs)
                "wind_turbine" => WindTurbine,      // Models.Wind.cs
                "wind_spiral" => WindSpiral,
                "comms_mast" => CommsMast,         // the dishes to Earth (Models.Comms.cs)
                "laser_link" => LaserLink,
                "digger" => Digger,                // the industry chain (Models.Industry.cs)
                "smelter" => Smelter,
                "glass_furnace" => GlassFurnace,   // Models.Works.cs
                "workshop" => WorkshopRoom,
                "science_lab" => LabRoom,
                "quarters_room" => QuartersRoom,
                "metal_shop" => MetalShop,
                "supply_works" => SupplyWorks,
                "steelworks" => SteelworksLook,    // the big plants (Models.Heavy.cs)
                "gas_plant" => GasPlantLook,
                "ice_pipeline" => PumpHouse,
                "hamster_wheel" => HamsterWheel,
                "polymer_plant" => PolymerPlant,
                "slag_heap" or "storage_yard" => MarkedSpot,
                "ice_drill" => IceDrill,           // the water chain (Models.Water.cs)
                "ice_melter" => IceMelter,
                "water_recycler" => WaterRecyclerBox,
                "dig_site" => DigSite,             // hauling and digging (Models.Water.cs)
                "soil_oven" => SoilOven,
                "ice_well" => IceWell,
                "inflatable" => Inflatable,        // the habitat ladder (Models.Homes.cs)
                "buried_home" => BuriedHome,
                "tube" => Tube,
                "composter" => Composter,          // Models.Soil.cs
                "wash_booth" => WashBooth,         // rooms people use in their own time
                "gym_room" => GymRoom,
                "common_room" => CommonRoom,
                "command_hub_2" => CommandHub2,
                "command_hub_3" => CommandHub3,
                _ when PaintedLooks.TryGetValue(look, out var painted) => painted,   // the model pass (Models.Painted.cs)
                _ => Press,
            };
            build(p, w, d, h);
            baked = new KitBake
            {
                Body = MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures), Accent = p.Lit.Count > 0 ? MeshMerge.Build(p.Lit) : null,
                Inside = p.Inside.Count > 0 ? MeshMerge.Build(p.Inside) : null, Roof = p.Roof.Count > 0 ? MeshMerge.Build(p.Roof) : null,
                RoofAccent = p.RoofLit.Count > 0 ? MeshMerge.Build(p.RoofLit) : null,
                Windows = p.Windows.Count > 0 ? MeshMerge.Build(p.Windows) : null,
                Lamps = p.Lamps.Count > 0 ? MeshMerge.Build(p.Lamps) : null,
                Loose = p.Loose.Select(l => (l.Hinge, MeshMerge.Build(l.Parts), l.Layer)).ToList(),
                Places = p.Places, Doors = p.Doors, Floor = p.Floor, FloorY = p.FloorY, Cut = p.Cut,
            };
            if (p.Vents.Count > 0) VentsOf[baked.Body] = p.Vents;
            KitMeshes[key] = baked;
        }
        var m = new Model();
        m.AddKitMesh(baked.Body, accent, body: true);
        if (baked.Accent is { } accentMesh) m.AddKitMesh(accentMesh, accent, body: false);   // the accent keeps its colour when the body dims, so the category still reads on an idle building
        if (baked.Inside is { } inside) m.AddKitMesh(inside, accent, body: true, floor: true, openSite: baked.Cut != null);   // the floor and furniture: shown with the roof off
        if (baked.Cut is var (cutMesh, room)) m.Parts.Add(new ModelPart(cutMesh, Transform3D.Identity, null, PartLayer.Floor, 0f) { Room = room });
        if (baked.Roof is { } roof) m.AddKitMesh(roof, accent, body: true, roof: true);          // the roof: shown with the roof on, hidden in a cutaway
        if (baked.RoofAccent is { } roofAccent) m.AddKitMesh(roofAccent, accent, body: false, roof: true);   // the roof's accent border: keeps its colour, goes with the roof
        if (baked.Windows is { } windows) m.AddKitMesh(windows, accent, body: false, roof: true, window: true);   // the hull's windows: one shared glass material, lit at night
        if (baked.Lamps is { } lamps) m.AddKitMesh(lamps, accent, body: false, roof: baked.Roof != null, lamp: true);   // beacons and floodlights: one shared unshaded material, always lit; hidden with the roof where there is one
        foreach (var (hinge, mesh, layer) in baked.Loose) m.AddLoose(mesh, hinge, layer);   // what moves while the machine runs (View/Machines.cs)
        // the rooms: the crew's bunks, chairs and stations, and the free floor they stand on (no cabin light: a light per room is too dear at scale)
        m.Places.AddRange(baked.Places); m.Doors.AddRange(baked.Doors);
        if (baked.Floor is var (centre, ring)) m.Interior(baked.FloorY, centre, ring, cabinLight: false);
        return m;
    }

    private const float KitFloorM = 0.06f;

    private const float KitWallM = 1.1f, KitStripY = 0.80f, KitStripH = 0.20f, KitDoorM = 1.0f, KitTubeM = 1.8f, KitWallT = 0.12f;

    private static Color FloorOf(Color accent) => ViewStyle.WorldTextures ? ViewStyle.CutDeck.Lerp(accent, 0.22f) : ViewStyle.Kit.Dark.Lerp(accent, 0.5f);   // world graphics: a light deck

    /// The parts of one kit model, before they are baked into its mesh.
    private sealed partial class KitParts(Color accent, string? variant = null)
    {
        public readonly List<(Mesh, Transform3D, Color)> Lamps = new();   // beacons and floodlights: always lit, with the roof

        public void Lamp(float r, float x, float y, float z, Color c) =>
            Lamps.Add((new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 8, Rings = 4 }, T(x, y, z, default), c));

        public void LampBox(float sx, float sy, float sz, float x, float y, float z, Color c, Vector3 rotDeg = default) =>
            Lamps.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, T(x, y, z, rotDeg), c));

        public readonly List<(Hinge Hinge, List<(Mesh, Transform3D, Color)> Parts, PartLayer Layer)> Loose = new();   // what moves while the machine runs
        List<(Mesh, Transform3D, Color)>? _loose;
        public readonly List<(Vector3 At, float R)> Vents = new();   // stack tops

        public void Vent(float x, float y, float z, float r) => Vents.Add((new Vector3(x, y, z), r));

        /// <summary>A loose part: what draw makes, in the part's own frame (its pivot is the origin, turned by yawDeg), sits on the part named on
        /// or on the machine, or hangs plumb from a place of it. data/machines.json says by its name how it moves. A part comes after what it sits on.</summary>
        public void Moving(string name, Vector3 pivot, Action draw, string? on = null, float yawDeg = 0, Vector3? hangs = null, bool hot = false)
        {
            var parts = _loose = new();
            draw();
            _loose = null;
            Loose.Add((new Hinge(name, on, pivot, new Basis(Vector3.Up, Mathf.DegToRad(yawDeg))) { Hangs = hangs, Hot = hot }, parts, LooseLayer));
        }

        /// <summary>A rope, a rod or a ram from a place on one part to a place on another (null: on the machine).</summary>
        public void Rope(string name, string? on, Vector3 from, string? toOn, Vector3 to, float r, Color c, int seg = 6) =>
            Loose.Add((new Hinge(name, on, from, Basis.Identity) { ToOn = toOn, To = to }, new() { (new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 1, RadialSegments = seg, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(0, 0.5f, 0)), c) }, LooseLayer));

        /// <summary>Everything built so far, laid round a bend of radius r (MeshMerge.Bent).</summary>
        public void BendAll(float r)
        {
            float half = Mathf.Asin(BendOf(Variant).HalfM / r);
            foreach (var list in new[] { Parts, Lit, Inside, Roof, RoofLit, Windows, Lamps })
                for (int i = 0; i < list.Count; i++) list[i] = (MeshMerge.Bent(list[i].Item1, list[i].Item2, r, half), Transform3D.Identity, list[i].Item3);
        }

        PartLayer LooseLayer => Layer switch { Layers.Inside => PartLayer.Floor, Layers.Roof => PartLayer.Roof, _ => PartLayer.Body };

        public readonly List<(Mesh, Transform3D, Color)> Parts = new();   // the body: tints with state
        public readonly List<(Mesh, Transform3D, Color)> Lit = new();     // the parts in the exact accent colour: trim, so they keep it
        public readonly List<(Mesh, Transform3D, Color)> Inside = new();  // the floor's furniture and fittings: shown with the roof off
        public readonly List<(Mesh, Transform3D, Color)> Roof = new();    // the roof: shown with the roof on
        public readonly List<(Mesh, Transform3D, Color)> RoofLit = new(); // the roof's parts in the exact accent colour: they keep it, and go with the roof
        public readonly List<(Mesh, Transform3D, Color)> Windows = new(); // the hull's windows (world graphics 2): the shared glass that glows at night, with the roof
        public readonly List<(int Bit, Vector3 At, float YawDeg)> Doors = new();
        public readonly List<(IndoorSpot Spot, Vector3 At, float YawDeg)> Places = new();   // the crew's places, in the order the sim numbers them
        public (Vector3 Centre, float RingM)? Floor;                      // the free floor's middle and its ring, for a room the crew stand in
        public readonly Color Accent = accent;
        public readonly string? Variant = variant;   // the look's option from data (a greenhouse's view.roof)
        /// <summary>Its door spots lie on steps of 3 m (Models.Stepped): from outside they show only where a room or a tube stands against one.</summary>
        public bool Steps;
        public int Tier = 1;   // the habitats' tier (asset pass 2): the base level, 1 to 3; the other looks are baked at 1
        /// <summary>Its entry in data/inside.json, for a room that is cut open where the camera looks in.</summary>
        public View.Inside.RoomLook? Look;
        /// <summary>Which roof parts are the low walls under the hull, and which pieces of furniture are never cut: beds, or whoever sleeps in one would lie in the air.</summary>
        public readonly HashSet<(object, int)> Low = new();
        public readonly HashSet<int> Beds = new();
        /// <summary>How many of the first inside parts are the plain floor: a cut room lays a deck of its own.</summary>
        public int Decks;
        public Basis Turn = Basis.Identity;   // turns every part about the root (the wall laid north-south)

        /// Which list the next parts go to: the body (walls, always shown), the interior, or the roof.
        public enum Layers { Body, Inside, Roof }
        public Layers Layer = Layers.Body;

        private Transform3D T(float x, float y, float z, Vector3 rotDeg) =>
            new(Turn * Basis.FromEuler(rotDeg * (Mathf.Pi / 180f)), Turn * new Vector3(x, y, z));

        private void Put(Mesh mesh, Transform3D at, Color c)
        {
            if (_loose != null) { _loose.Add((mesh, at, c)); return; }
            switch (Layer)
            {
                case Layers.Inside: Inside.Add((mesh, at, c)); return;
                case Layers.Roof: (c == Accent ? RoofLit : Roof).Add((mesh, at, c)); return;
            }
            (c == Accent ? Lit : Parts).Add((mesh, at, c));
        }

        public void Box(float sx, float sy, float sz, float x, float y, float z, Color c, Vector3 rotDeg = default) =>
            Put(new BoxMesh { Size = new Vector3(sx, sy, sz) }, T(x, y, z, rotDeg), c);

        public void Cyl(float r, float height, float x, float y, float z, Color c, Vector3 rotDeg = default, float topR = -1, int seg = 20) =>
            Put(new CylinderMesh { TopRadius = topR < 0 ? r : topR, BottomRadius = r, Height = height, RadialSegments = seg, Rings = 1 }, T(x, y, z, rotDeg), c);

        public void Mesh(Mesh mesh, Transform3D at, Color c) => Put(mesh, new Transform3D(Turn, Vector3.Zero) * at, c);

        public void Ball(float r, float x, float y, float z, Color c, bool half = false) =>
            Put(new SphereMesh { Radius = r, Height = half ? r : 2 * r, IsHemisphere = half, RadialSegments = 16, Rings = 8 }, T(x, y, z, default), c);

        public void Bunks(Vector3 foot, float yawDeg)
        {
            int first = Inside.Count;
            DoubleBunk(Inside, foot, yawDeg);
            for (int i = first; i < Inside.Count; i++) Beds.Add(i);
            Places.Add((IndoorSpot.Bunk, foot + new Vector3(0, BunkLowM, 0), yawDeg));
            Places.Add((IndoorSpot.Bunk, foot + new Vector3(0, BunkHighM, 0), yawDeg));
        }

        /// <summary>A room that is cut open from where the camera looks: its mesh and what the shader has to know of it (Models.Room.cs).</summary>
        public (ArrayMesh Mesh, CutRoom Room)? Cut;

        /// <summary>What stands on the roof, piece by piece: with the roof cut away a piece is there whole or not at all.</summary>
        public readonly List<List<(List<(Mesh, Transform3D, Color)> In, int At)>> Pieces = new();
        public void Piece(Action draw)
        {
            List<(Mesh, Transform3D, Color)>[] lists = [Roof, RoofLit, Windows, Lamps];
            var from = lists.Select(l => l.Count).ToArray();
            draw();
            Pieces.Add(lists.SelectMany((l, k) => Enumerable.Range(from[k], l.Count - from[k]).Select(i => (l, i))).ToList());
        }

        public void Seat(Vector3 seat, float yawDeg) => Seated(Inside, seat, yawDeg);

        public void Seated(List<(Mesh, Transform3D, Color)> into, Vector3 seat, float yawDeg)
        {
            Chair(into, seat, yawDeg);
            Places.Add((IndoorSpot.Chair, seat, yawDeg));
        }

        public void Station(Vector3 at, float yawDeg) => Places.Add((IndoorSpot.Station, at, yawDeg));

        public void OpenRoom(float w, float d, float wallM, bool openSouth, float doorM = 0)
        {
            var k = ViewStyle.Kit;
            const float t = 0.12f;
            Box(w - 0.04f, KitFloorM, d - 0.04f, 0, KitFloorM / 2, 0, k.Dark.Lightened(0.15f));
            var wall = ViewStyle.CrewWall(Accent);   // tinted by the category (review 2026-11-16)
            Box(w, wallM, t, 0, wallM / 2, -d / 2 + t / 2, wall);
            foreach (float x in new[] { -w / 2 + t / 2, w / 2 - t / 2 }) Box(t, wallM, d - 2 * t, x, wallM / 2, 0, wall);
            if (!openSouth)
            {
                float side = (w - doorM) / 2;
                Box(side, wallM, t, -w / 2 + side / 2, wallM / 2, d / 2 - t / 2, wall);
                Box(side, wallM, t, w / 2 - side / 2, wallM / 2, d / 2 - t / 2, wall);
            }
            // the accent caps the wall tops, so the room's category reads from above
            Box(w, 0.08f, t + 0.04f, 0, wallM + 0.04f, -d / 2 + t / 2, Accent);
            foreach (float x in new[] { -w / 2 + t / 2, w / 2 - t / 2 }) Box(t + 0.04f, 0.08f, d, x, wallM + 0.04f, 0, Accent);
        }

        public void PortRoom(float w, float d, Color floor, bool sideDoors = true)
        {
            const float t = KitWallT;
            var keep = Layer;
            Layer = Layers.Inside;
            Box(w - 2 * t + 0.03f, KitFloorM, d - 2 * t + 0.03f, 0, KitFloorM / 2, 0, floor);   // its edge under the walls
            Decks = Inside.Count;
            PortWalls(w, d, Look != null ? Layers.Roof : Layers.Body, sideDoors);   // cut open where one looks in, its low walls only stand under the hull (Models.CutRooms.cs)
            Layer = keep;
        }

        /// <summary>The four sides of a room at waist height, and the round hatch in each that has a way out. They stand inside the hull too, where the hatches and the corner posts show.</summary>
        public void PortWalls(float w, float d, Layers on, bool sideDoors = true, float corner = 0)
        {
            const float t = KitWallT;
            var keep = Layer;
            Layer = on;
            Face(w, -d / 2 + t / 2, alongX: true, sideDoors, corner);
            Face(w, d / 2 - t / 2, alongX: true, sideDoors, corner);
            Face(d - 2 * t, -w / 2 + t / 2, alongX: false, corner: corner);
            Face(d - 2 * t, w / 2 - t / 2, alongX: false, corner: corner);
            Layer = keep;
        }

        /// <summary>A side of a room as it stands with the roof off. Each face of it belongs to one part, or two of them fight over the same pixels: the posts
        /// at both ends of a piece stand proud of all the rest and close it off, and the wall, its cap, stripe and sill run between them, each a
        /// little further out than the last. Nothing goes over the footprint's line, where the room docked there has a wall of its own.</summary>
        private void Face(float len, float across, bool alongX, bool doorAllowed = true, float corner = 0)
        {
            var k = ViewStyle.Kit;
            const float t = KitWallT, post = 0.12f;
            bool door = doorAllowed && !Steps && len > KitDoorM + 0.6f;
            float piece = door ? (len - KitDoorM) / 2 : len, side = Mathf.Sign(across), line = Mathf.Abs(across) + t / 2;
            int low0 = Roof.Count, low1 = RoofLit.Count;
            if (door) piece -= corner;   // under a hull whose corners are cut, the two ends stop short of them, or they stick out of it
            foreach (float a in door ? new[] { -(KitDoorM + piece) / 2, (KitDoorM + piece) / 2 } : new[] { 0f })
            {
                float run = piece - 2 * post;
                Proud(run, 0.16f, KitWallM, 0.035f, 0f, a, ViewStyle.CrewWall(Accent));   // the wall, tinted by the category
                Proud(run, KitWallM, KitWallM + 0.08f, 0.020f, 0.030f, a, ViewStyle.WorldTextures ? ViewStyle.CutEdge : Accent);   // the cap: dark, where the wall is cut to look in (the category is in the strip)
                Proud(run, KitStripY - KitStripH / 2, KitStripY + KitStripH / 2, 0.015f, 0.025f, a, Accent);       // the category's stripe, proud of the wall on both faces
                Proud(run, 0f, 0.16f, 0.010f, 0.035f, a, ViewStyle.HullFrame);          // the sill it stands on, and a post at each end of the piece
                foreach (float s in new[] { -1f, 1f }) Proud(post, 0f, KitWallM + 0.09f, 0.004f, 0.045f, a + s * (piece - post) / 2, ViewStyle.HullFrame);
            }
            if (Look != null) foreach (var (list, from) in new[] { (Roof, low0), (RoofLit, low1) }) for (int i = from; i < list.Count; i++) Low.Add((list, i));
            if (!door) return;
            // the collar sits above the low wall, so it is a roof part: with the roof off it would float over the door
            var keep = Layer;
            Layer = Layers.Roof;
            if (OwnDoor || OwnSouth && alongX && across > 0) { Layer = keep; return; }   // a roller door of the room's own (Models.Cabins.cs)
            float outward = Mathf.Sign(across) * (t / 2 + 0.15f);
            // a steel collar, the pale door in it and its porthole
            void Round(float r, float thick, float y, Color c)
            {
                if (alongX) Cyl(r, thick, 0, y, across + outward, c, new Vector3(90, 0, 0), seg: 20);
                else Cyl(r, thick, across + outward, y, 0, c, new Vector3(0, 0, 90), seg: 20);
            }
            Round(0.55f, 0.3f, KitTubeM, k.Steel);
            Round(0.47f, 0.31f, KitTubeM, k.Dark);
            Round(0.43f, 0.33f, KitTubeM, k.Pale);
            Round(0.21f, 0.345f, KitTubeM, k.Steel);
            Round(0.155f, 0.36f, KitTubeM, ViewStyle.KitWindowGlass);
            // the closed leaf under it: without it the doorway shows from outside as a black hole in the hull
            Piece(KitDoorM, KitWallM, t * 0.5f, 0, KitWallM / 2, k.Pale.Darkened(0.12f));
            foreach (float y in new[] { 0.22f, 0.86f }) Piece(KitDoorM, 0.09f, t * 0.5f + 0.06f, 0, y, ViewStyle.HullFrame);
            Layer = keep;

            // from y0 to y1, its outer face so far inside the footprint's line and its inner one so far into the room
            void Proud(float l, float y0, float y1, float back, float into, float a, Color c)
            {
                float thick = t + into - back, mid = side * (line - back - thick / 2);
                if (alongX) Box(l, y1 - y0, thick, a, (y0 + y1) / 2, mid, c);
                else Box(thick, y1 - y0, l, mid, (y0 + y1) / 2, a, c);
            }

            void Piece(float l, float h, float thick, float a, float y, Color c)
            {
                if (alongX) Box(l, h, thick, a, y, across, c);
                else Box(thick, h, l, across, y, a, c);
            }
        }



        /// <summary>A hull's steel: a dark frame at each end, one either side of the category's stripe, and low sheet ribs between.</summary>
        public void HullFrames(Vector2[] profile, Vector2[] normals, Basis turn, float length, float bandX, Color hull)
        {
            void Ring(float x, float wide, float proud, Color c, List<(Mesh, Transform3D, Color)> to) =>
                to.Add((Extrude(profile, normals, wide, proud), new Transform3D(turn, turn * new Vector3(x, 0, 0)), c));
            int ribs = Math.Max(1, (int)Mathf.Round(length / 1.6f));
            for (int i = 1; i < ribs; i++)
            {
                float x = -length / 2 + 0.07f + (length - 0.14f) * i / ribs;
                if (Mathf.Abs(Mathf.Abs(x) - bandX) > 0.35f) Ring(x, 0.08f, 0.025f, hull.Darkened(0.12f), Roof);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                Ring(side * (length / 2 - 0.10f), 0.16f, 0.06f, ViewStyle.HullFrame, Roof);   // just short of the end, so the end wall stays white
                if (bandX > length / 2 - 0.4f) continue;
                foreach (float s in new[] { -1f, 1f }) Ring(side * bandX + s * 0.17f, 0.07f, 0.055f, ViewStyle.HullFrame, Roof);
                Ring(side * bandX, 0.27f, 0.035f, Accent, RoofLit);
            }
        }

        /// <summary>What a module carries on its flat top: a hatch, an air unit with its duct, a cable tray to a junction box, a vent, handrails and a whip.</summary>
        void RoofGear(Basis turn, float length, float across, float r, float h)
        {
            var k = ViewStyle.Kit;
            var frame = ViewStyle.HullFrame;
            float flat = Mathf.Max(0.35f, across / 2 - r);         // half the flat's depth
            void B(float sx, float sy, float sz, float x, float y, float z, Color c) => Roof.Add((new BoxMesh { Size = new Vector3(sx, sy, sz) }, new Transform3D(turn, turn * new Vector3(x, h + y, z)), c));
            void C(float rad, float tall, float x, float y, float z, Color c, int seg) => Roof.Add((new CylinderMesh { TopRadius = rad, BottomRadius = rad, Height = tall, RadialSegments = seg, Rings = 1 }, new Transform3D(turn, turn * new Vector3(x, h + y, z)), c));
            C(0.44f, 0.10f, 0, 0.05f, 0, frame, 20);
            C(0.36f, 0.14f, 0, 0.08f, 0, ViewStyle.HullWhite, 20);
            C(0.12f, 0.05f, 0, 0.17f, 0, k.Steel, 10);
            B(0.40f, 0.03f, 0.04f, 0, 0.19f, 0, k.Steel);
            float ux = -(length / 2 - 0.85f), vx = length / 2 - 0.75f;
            float uz = Mathf.Min(0.40f, flat);
            B(0.86f, 0.06f, 2 * uz + 0.04f, ux, 0.03f, 0, frame);                                    // the air unit on its frame
            B(0.78f, 0.36f, 2 * uz - 0.06f, ux, 0.24f, 0, ViewStyle.HullWhite);
            C(uz * 0.72f, 0.04f, ux - 0.08f, 0.43f, 0, frame, 18);
            C(uz * 0.22f, 0.06f, ux - 0.08f, 0.44f, 0, k.Steel, 10);
            for (int i = -1; i <= 1; i++) B(uz * 1.36f, 0.02f, 0.03f, ux - 0.08f, 0.46f, i * uz * 0.4f, k.Steel);
            for (int i = 0; i < 4; i++) B(0.09f, 0.20f, 0.03f, ux - 0.24f + i * 0.16f, 0.24f, uz - 0.02f, frame);
            B(0.10f, 0.12f, 0.02f, ux + 0.32f, 0.34f, uz - 0.02f, ViewStyle.HullBand);
            float tray = -ux - 0.43f - 0.5f;                                                         // cables from it to the hatch, and on to the junction box
            if (tray > 0.15f) B(tray, 0.05f, 0.14f, ux + 0.43f + tray / 2, 0.025f, -0.18f, frame);
            if (vx > 0.9f)
            {
                B(vx - 0.5f, 0.05f, 0.14f, 0.5f + (vx - 0.5f) / 2, 0.025f, -0.18f, frame);
                B(0.34f, 0.26f, 0.30f, vx, 0.13f, -0.16f, k.Cabinet.Darkened(0.3f));
                B(0.10f, 0.10f, 0.02f, vx, 0.15f, 0.0f, ViewStyle.HullBand);
                C(0.075f, 0.42f, vx + 0.05f, 0.21f, uz * 0.75f, k.Steel, 10);
                C(0.12f, 0.06f, vx + 0.05f, 0.45f, uz * 0.75f, frame, 10);
                C(0.018f, 1.1f, vx - 0.12f, 0.75f, -0.22f, k.Steel, 5);
            }
            // a rail along each edge of the flat for whoever goes up there
            float run = length - 1.0f;
            foreach (float s in new[] { -1f, 1f })
            {
                B(run, 0.025f, 0.025f, 0, 0.14f, s * (flat + 0.12f), k.Steel);
                int posts = Math.Max(2, (int)(run / 1.1f) + 1);
                for (int i = 0; i < posts; i++) B(0.03f, 0.18f, 0.03f, -run / 2 + run * i / (posts - 1), 0.06f, s * (flat + 0.12f), k.Steel);
            }
        }

        public void ModuleHull(float w, float d, float h, bool windows = true)
        {
            var k = ViewStyle.Kit;
            float y0 = KitWallM + 0.08f, length = Mathf.Max(w, d), across = Mathf.Min(w, d);
            float r = Mathf.Min((h - y0) * 0.9f, across * 0.32f);
            var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);   // built along x, turned when the footprint runs north-south
            var (profile, normals) = HullProfile(across, y0, h, r);
            var hull = ViewStyle.CrewRoof(Accent);
            var keep = Layer;
            Layer = Layers.Roof;
            Roof.Add((Extrude(profile, normals, length, 0f), new Transform3D(turn, Vector3.Zero), hull));
            float bandX = HullBandX(length);
            HullFrames(profile, normals, turn, length, bandX, hull);
            // the windows: low on each curve, clear of the collars and the bands (a greenhouse module draws its own, lit by its LEDs: Models.Food.cs)
            if (windows)
                foreach (var at in HullWindows(w, d, h)) 
                {
                    Windows.Add((new BoxMesh { Size = new Vector3(0.5f, 0.38f, 0.05f) }, at, k.Dark));
                    Roof.Add((new BoxMesh { Size = new Vector3(0.64f, 0.52f, 0.05f) }, at * new Transform3D(Basis.Identity, new Vector3(0, 0, -0.012f)), ViewStyle.HullFrame));
                }
            RoofGear(turn, length, across, r, h);
            Layer = keep;
        }

        public void Skid(float w, float d, float topM = 0.18f)
        {
            var k = ViewStyle.Kit;
            Box(w - 0.1f, topM - 0.06f, d - 0.1f, 0, 0.06f + (topM - 0.06f) / 2, 0, k.Skid);
            foreach (float x in new[] { -w / 2 + 0.2f, w / 2 - 0.2f })
                foreach (float z in new[] { -d / 2 + 0.2f, d / 2 - 0.2f })
                    Cyl(0.07f, 0.06f, x, 0.03f, z, k.Dark, seg: 8);
        }
    }

    /// <summary>Two showers side by side on the north wall, a basin with its mirror and a bench with towels across from them.</summary>
    private static void WashBooth(KitParts p, float w, float d, float h)
    {
        p.PortRoom(w, d, new Color(0.62f, 0.68f, 0.70f, HullLook.Matte));
        p.Layer = KitParts.Layers.Inside;
        Color tile = new(0.78f, 0.82f, 0.82f, HullLook.Matte), wet = new(0.42f, 0.50f, 0.54f, HullLook.Glass);
        float back = -d / 2 + KitWallT + 0.02f, y = KitFloorM;
        foreach (float side in Sides)
        {
            float x = side * (w / 2 - KitWallT - 0.46f);
            var f = new Fit(p.Inside, new Vector3(x, y, back), 0);
            f.Box(0.86f, 0.05f, 0.84f, 0, 0.025f, 0.42f, tile);                      // the tray
            f.Box(0.70f, 0.01f, 0.68f, 0, 0.055f, 0.42f, wet);
            f.Box(0.86f, 1.95f, 0.03f, 0, 1.0f, 0.015f, tile);
            f.Box(0.03f, 1.95f, 0.84f, -side * 0.43f, 1.0f, 0.42f, tile);              // the wall to the other one
            f.Cyl(0.015f, 1.0f, 0.18f, 1.35f, 0.06f, FitSteel, seg: 6);                // the riser, its head, the tap
            f.Box(0.03f, 0.03f, 0.24f, 0.18f, 1.86f, 0.16f, FitSteel);
            f.Cyl(0.08f, 0.025f, 0.18f, 1.84f, 0.28f, FitSteel, seg: 12);
            f.Box(0.12f, 0.05f, 0.05f, 0.18f, 1.0f, 0.06f, FitSteel);
            f.Box(0.86f, 0.025f, 0.025f, 0, 1.93f, 0.84f, FitSteel);                  // the rail, the curtain drawn back
            for (int i = 0; i < 4; i++) f.Box(0.045f, 1.6f, 0.05f, side * (0.38f - i * 0.05f), 1.12f, 0.84f + (i % 2) * 0.03f, side > 0 ? FitCushion : FitMug);
            p.Station(new Vector3(x, y + 0.06f, back + 0.84f - ShowerFrontM), 0);   // the curtain before them: Models.Covers.cs
        }
        // the basin: a top, the bowl, the tap, the mirror over it
        var b = new Fit(p.Inside, new Vector3(-w / 2 + KitWallT + 0.45f, y, d / 2 - KitWallT - 0.02f), 180);
        b.Box(0.72f, 0.75f, 0.40f, 0, 0.375f, 0.21f, FitShell);
        b.Box(0.78f, 0.04f, 0.46f, 0, 0.77f, 0.23f, FitTop);
        b.Cyl(0.16f, 0.03f, 0, 0.80f, 0.25f, FitMug, seg: 16);
        b.Cyl(0.13f, 0.01f, 0, 0.815f, 0.25f, wet, seg: 16);
        b.Cyl(0.012f, 0.16f, 0, 0.87f, 0.08f, FitSteel, seg: 6);
        b.Cyl(0.03f, 0.12f, 0.26f, 0.85f, 0.14f, FitOrange, seg: 8);
        // the bench and the towels on it
        var t = new Fit(p.Inside, new Vector3(w / 2 - KitWallT - 0.42f, y, d / 2 - KitWallT - 0.02f), 180);
        t.Box(0.74f, 0.05f, 0.34f, 0, 0.43f, 0.18f, FitTop);
        foreach (float s2 in Sides) t.Box(0.04f, 0.42f, 0.30f, 0.32f * s2, 0.21f, 0.18f, FitDark);
        for (int i = 0; i < 3; i++) t.Box(0.28f, 0.05f, 0.22f, -0.16f, 0.48f + i * 0.052f, 0.18f, i % 2 == 0 ? FitMug : FitCushion);
        t.Box(0.16f, 0.10f, 0.12f, 0.2f, 0.505f, 0.18f, FitOrange);
        p.Layer = KitParts.Layers.Body;
        WashHull(p, w, d, h);
        CutOpen(p, CutSpec.Cabin(w, d, h) with { Deck = new Color(0.46f, 0.53f, 0.56f), Wall = new Color(0.76f, 0.80f, 0.79f, SurfPaint) }, (on, _) => WashDress(on, w, d));
        p.Floor = (new Vector3(0, 0, 0.35f), 0.3f);
    }

    private static void MedbayRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        const float wallM = 1.1f;
        p.OpenRoom(w, d, wallM, openSouth: false, doorM: 1.2f);
        p.Layer = KitParts.Layers.Inside;
        // the exam bed along the west wall
        float bx = -w / 2 + 0.75f;
        p.Box(0.8f, 0.08f, 2.0f, bx, KitFloorM + 0.7f, -0.2f, k.Steel);
        p.Box(0.74f, 0.12f, 1.94f, bx, KitFloorM + 0.8f, -0.2f, k.White);
        p.Box(0.5f, 0.08f, 0.3f, bx, KitFloorM + 0.9f, -1.0f, k.Pale);
        foreach (float z in new[] { -1.1f, 0.7f }) p.Box(0.08f, 0.66f, 0.08f, bx, KitFloorM + 0.33f, z, k.Dark);
        // the tall cabinet along the east wall: the room's tallest part
        p.Box(0.5f, h - KitFloorM, 1.8f, w / 2 - 0.4f, KitFloorM + (h - KitFloorM) / 2, -0.4f, k.White.Darkened(0.06f));
        p.Box(0.02f, h * 0.7f, 1.6f, w / 2 - 0.66f, KitFloorM + h * 0.45f, -0.4f, p.Accent);
        p.Layer = KitParts.Layers.Body;   // the cross is on the outer wall: it stays up with the roof off
        // the white cross on a teal plate, on the south wall's outer face beside the door
        float cx = -w / 4 - 0.2f, cy = wallM * 0.55f, cz = d / 2 + 0.02f;
        p.Box(0.8f, 0.8f, 0.02f, cx, cy, cz, p.Accent);
        p.Box(0.55f, 0.16f, 0.02f, cx, cy, cz + 0.015f, k.White);
        p.Box(0.16f, 0.55f, 0.02f, cx, cy, cz + 0.015f, k.White);
        p.ModuleHull(w, d, h);   // world graphics 2: the white hull (was a flat slab)
        p.Floor = (new Vector3(0.4f, 0, 0.3f), 0.7f);
    }

    private static void BlockWall(KitParts p, float w, float d, float h)
    {
        float len = Mathf.Max(w, d), thick = Mathf.Min(w, d);
        if (d > w) p.Turn = new Basis(Vector3.Up, Mathf.Pi / 2);   // laid north-south: build along x, then turn
        var browns = new[] { ViewStyle.Kit.Brick, ViewStyle.Kit.Brick.Lightened(0.12f), ViewStyle.Kit.Brick.Darkened(0.12f), p.Accent };
        const int courses = 3;
        float courseH = h / courses, block = 1.0f;
        for (int c = 0; c < courses; c++)
        {
            float x = -len / 2, y = courseH * (c + 0.5f), off = c % 2 == 1 ? block / 2 : 0;
            int i = 0;
            while (x < len / 2 - 0.01f)
            {
                float bw = Mathf.Min(i == 0 && off > 0 ? off : block, len / 2 - x);
                float inset = c * 0.04f;   // each course a little narrower, so the stack reads as stacked
                p.Box(bw - 0.04f, courseH - 0.04f, thick * 0.85f - inset, x + bw / 2, y, 0, browns[(i * 7 + c * 3) % browns.Length]);
                x += bw;
                i++;
            }
        }
    }

    private static void RadiatorArray(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        p.Skid(w, d);
        int panels = Mathf.Max(3, (int)(w / 0.9f));
        float span = w - 1.2f, step = span / panels, x0 = -w / 2 + 1.0f + step / 2;
        for (int i = 0; i < panels; i++)
        {
            float x = x0 + i * step;
            p.Box(0.06f, h - 0.4f, d * 0.8f, x, 0.2f + (h - 0.4f) / 2, 0, k.White);      // a fin panel, edge-on to the east-west line
            p.Box(0.1f, 0.06f, d * 0.82f, x, h - 0.17f, 0, p.Accent);                   // its header pipe cap
        }
        p.Cyl(0.05f, span, x0 - step / 2 + span / 2, 0.35f, -d * 0.3f, k.Dark, new Vector3(0, 0, 90), seg: 6);   // supply pipe
        p.Cyl(0.05f, span, x0 - step / 2 + span / 2, h - 0.25f, d * 0.3f, k.Dark, new Vector3(0, 0, 90), seg: 6); // return pipe
        p.Box(0.6f, 0.6f, 0.7f, -w / 2 + 0.45f, 0.48f, 0, p.Accent);                    // the pump box
    }

    private static void TubeJoint(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        float r = Mathf.Min(w, d) / 2;
        p.Box(0.36f, KitTubeM - 0.45f, 0.36f, 0, (KitTubeM - 0.45f) / 2, 0, k.Dark);   // the stand
        p.Cyl(r * 0.78f, 1.15f, 0, KitTubeM, 0, k.Pale, seg: 20);                      // the drum
        p.Cyl(r * 0.8f, 0.2f, 0, KitTubeM + 0.2f, 0, p.Accent, seg: 20);              // its band, in the accent
        p.Cyl(r * 0.5f, 0.06f, 0, KitTubeM + 0.6f, 0, p.Accent, seg: 16);             // the lid, so it reads from above
        foreach (var (x, z, rot) in new[] { (w / 2 - 0.08f, 0f, new Vector3(0, 0, 90)), (-w / 2 + 0.08f, 0f, new Vector3(0, 0, 90)), (0f, d / 2 - 0.08f, new Vector3(90, 0, 0)), (0f, -d / 2 + 0.08f, new Vector3(90, 0, 0)) })
        {
            p.Cyl(0.4f, 0.3f, x * 0.55f, KitTubeM, z * 0.55f, k.Pale, rot, seg: 16);   // the arm
            p.Cyl(0.47f, 0.12f, x, KitTubeM, z, k.Dark, rot, seg: 16);                 // the hatch collar at the port
        }
    }

    private static void HubRoom(KitParts p, float w, float d, float h)
    {
        HubInterior(p, w, d);
        p.Layer = KitParts.Layers.Body;
        p.ModuleHull(w, d, h);
    }

    private const float HubBedX = 3f, HubBedApart = 0.49f;   // the decks' beds on the 3 m steps
    private static void HubInterior(KitParts p, float w, float d, bool decks = false)
    {
        const float t = KitWallT;
        float y = KitFloorM, north = -d / 2 + t, south = d / 2 - t;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        // the west half is the mess, the east half sleeps the crew: two bunk beds, a third where the base has decks above
        var table = new Vector3(-w / 4, y, 0);
        float tableR = Mathf.Clamp(Mathf.Min(w, d) * 0.11f, 0.45f, 0.65f), bedX = w / 2 - t - 1.08f;
        RoundTable(p.Inside, table, tableR);
        foreach (float deg in new[] { 45f, 135f, 225f, 315f })
        {
            float a = Mathf.DegToRad(deg);
            p.Seat(table + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (tableR + 0.42f), deg + 180f);
        }
        bool steps = decks && p.Steps;
        if (steps)   // heads to the wall between two door spots, as in the first base: a bed never stands across a door
        {
            foreach (float s in Sides) p.Bunks(new Vector3(HubBedX + s * HubBedApart, y, north + 1.04f), 180f);
            p.Bunks(new Vector3(HubBedX, y, south - 1.04f), 0f);
        }
        else
        {
            p.Bunks(new Vector3(bedX, y, north + 0.52f), 90f);
            p.Bunks(new Vector3(bedX, y, south - 0.52f), 90f);
            if (decks) p.Bunks(new Vector3(bedX - 2.2f, y, south - 0.52f), 90f);
        }
        float len = steps ? 1.6f : Mathf.Min(2.0f, w / 2 - KitDoorM / 2 - 0.4f), gx = steps ? -3f : -(KitDoorM / 2 + 0.15f + len / 2);
        float deskX = steps ? 0 : -gx;
        GalleyRun(new Fit(p.Inside, new Vector3(gx, y, north + 0.02f), 0), len);
        CommandDesk(new Fit(p.Inside, new Vector3(deskX, y, north + 0.02f), 0), len);
        Chair(p.Inside, new Vector3(deskX, y, north + 1.0f), 180f);
        p.Places.Add((IndoorSpot.Desk, new Vector3(deskX, y, north + 1.0f), 180f));
        Lockers(new Fit(p.Inside, new Vector3(-w / 2 + t + 0.36f, y, south - 0.02f), 180), 0.64f, 1.75f, p.Accent);
        if (!decks) Lockers(new Fit(p.Inside, new Vector3(bedX - 1.55f, y, south - 0.02f), 180), 0.96f, 1.45f, p.Accent);
        if (p.Look == null) WallRun(new Fit(p.Inside, new Vector3(-(KitDoorM / 2 + 1.2f), y, south), 180), 1.9f, kit: true);   // on a wall that is cut away it would hang in the air
        if (steps)
        {
            Planter(new Fit(p.Inside, new Vector3(w / 2 - t - 0.34f, y, 0), 0), 0.5f, 0.7f);
            Couch(new Fit(p.Inside, new Vector3(0, y, south - 0.02f), 180), 1.75f);
            Planter(new Fit(p.Inside, new Vector3(4.6f, y, south - 0.34f), 0), 0.42f, 0.55f); Crates(new Fit(p.Inside, new Vector3(5.2f, y, north + 0.04f), 0));
        }
        else Planter(new Fit(p.Inside, new Vector3(bedX - 1.35f, y, north + 0.34f), 0), 0.5f, 0.7f);
        p.Floor = (new Vector3(0, 0, south - 0.75f), 0.5f);   // the free floor: the south aisle by the door
    }

    private static void GymRoom(KitParts p, float w, float d, float h)
    {
        var k = ViewStyle.Kit;
        var c = ViewStyle.Inside;
        float y = KitFloorM, qx = w / 4 + 0.1f, qz = d / 4 + 0.05f;
        p.PortRoom(w, d, ViewStyle.KitGymMat);
        p.Layer = KitParts.Layers.Inside;
        // the treadmill along x, its console at the west end; the runner faces west
        float tx = p.Steps ? 0 : -qx, tz = p.Steps ? -d / 2 + 0.60f : -qz;
        p.Box(1.5f, 0.18f, 0.7f, tx, y + 0.09f, tz, k.Dark);
        p.Box(1.3f, 0.03f, 0.5f, tx, y + 0.195f, tz, k.Dark.Lightened(0.25f));
        foreach (float z in new[] { -0.3f, 0.3f }) p.Box(0.05f, 1.0f, 0.05f, tx - 0.7f, y + 0.6f, tz + z, k.Steel);
        p.Box(0.12f, 0.3f, 0.65f, tx - 0.7f, y + 1.15f, tz, c.Screen.Darkened(0.2f));
        p.Station(new Vector3(tx + 0.3f, y + 0.21f, tz), -90f);
        // the bike, the rider facing north
        float bx = p.Steps ? w / 2 - 0.52f : qx, bz = p.Steps ? -d / 2 + 0.80f : -qz;
        p.Box(0.3f, 0.1f, 1.1f, bx, y + 0.05f, bz, k.Dark);
        p.Cyl(0.25f, 0.08f, bx, y + 0.4f, bz - 0.35f, k.Steel, new Vector3(0, 0, 90), seg: 16);   // the flywheel
        p.Box(0.08f, 0.7f, 0.08f, bx, y + 0.4f, bz + 0.2f, k.Steel);
        p.Cyl(0.15f, 0.06f, bx, y + 0.78f, bz + 0.2f, c.Chair, seg: 12);   // the seat
        p.Box(0.08f, 0.8f, 0.08f, bx, y + 0.5f, bz - 0.45f, k.Steel);
        p.Box(0.5f, 0.05f, 0.05f, bx, y + 0.92f, bz - 0.45f, k.Steel);   // the bars
        p.Places.Add((IndoorSpot.Saddle, new Vector3(bx, y, bz + 0.2f), 180f));
        // the weight bench along x with its barbell on two uprights
        float wx = p.Steps ? 0 : -qx, wz = p.Steps ? d / 2 - 0.80f : qz;
        p.Box(1.2f, 0.1f, 0.35f, wx, y + 0.45f, wz, c.Chair);
        foreach (float x in new[] { -0.5f, 0.5f }) p.Box(0.06f, 0.42f, 0.3f, wx + x, y + 0.21f, wz, k.Dark);
        foreach (float z in new[] { -0.4f, 0.4f }) p.Box(0.05f, 1.0f, 0.05f, wx - 0.45f, y + 0.5f, wz + z, k.Steel);
        p.Cyl(0.025f, 1.3f, wx - 0.45f, y + 0.95f, wz, k.Steel, new Vector3(90, 0, 0), seg: 6);
        foreach (float z in new[] { -0.6f, 0.6f }) p.Cyl(0.18f, 0.06f, wx - 0.45f, y + 0.95f, wz + z, k.Dark, new Vector3(90, 0, 0), seg: 12);
        // the dumbbell rack
        float rx = p.Steps ? -w / 2 + 0.36f : qx, rz = p.Steps ? d / 2 - 0.86f : qz + 0.2f;
        if (p.Steps)
        {
            p.Box(0.4f, 0.5f, 0.66f, rx, y + 0.25f, rz, k.Dark.Lightened(0.1f));
            for (int i = 0; i < 3; i++) p.Cyl(0.07f, 0.3f, rx, y + 0.56f, rz - 0.22f + i * 0.22f, k.Steel, new Vector3(0, 0, 90), seg: 8);
        }
        else
        {
            p.Box(0.9f, 0.5f, 0.4f, rx, y + 0.25f, rz, k.Dark.Lightened(0.1f));
            for (int i = 0; i < 3; i++) p.Cyl(0.07f, 0.3f, rx - 0.3f + i * 0.3f, y + 0.56f, rz, k.Steel, new Vector3(0, 0, 90), seg: 8);
        }
        p.Floor = (p.Steps ? new Vector3(1.4f, 0, 0) : Vector3.Zero, 0.5f);
        p.Layer = KitParts.Layers.Body;
        GymHull(p, w, d, h);
        CutOpen(p, CutSpec.Strapped(w, d, h) with { Deck = ViewStyle.KitGymMat.Lightened(0.10f) }, (on, _) => GymDress(on, w, d));
    }

    /// <summary>The common room (old hub_small): a table for six, a sofa corner, a green wall, and windows all round.</summary>
    private static void CommonRoom(KitParts p, float w, float d, float h)
    {
        float y = KitFloorM;
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        RoundTable(p.Inside, new Vector3(0, y, 0), 0.85f);
        for (int i = 0; i < 6; i++)
        {
            float a = Mathf.Tau * (i + 0.5f) / 6, x = Mathf.Cos(a) * 1.3f, z = Mathf.Sin(a) * 1.3f;
            Stool(p.Inside, new Vector3(x, y, z));
            p.Places.Add((IndoorSpot.Chair, new Vector3(x, y, z), Mathf.RadToDeg(Mathf.Atan2(-x, -z))));
        }
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var at = new Vector3(sx * (w / 2 - 0.55f), y, sz * (d / 2 - 0.55f));
                if (sx * sz > 0) Planter(new Fit(p.Inside, at, 0), 0.65f, 0.95f);
                else
                {
                    // an armchair in the corner, and a big screen on the end wall beside it
                    var f = new Fit(p.Inside, at, sz > 0 ? 180 : 0);
                    f.Box(0.72f, 0.24f, 0.66f, 0, 0.20f, 0, FitDark);
                    f.Box(0.52f, 0.12f, 0.56f, 0, 0.37f, 0.04f, FitCushion);
                    f.Box(0.72f, 0.50f, 0.14f, 0, 0.56f, -0.28f, FitCushion, pitch: -8);
                    foreach (float s in Sides) f.Box(0.11f, 0.24f, 0.62f, s * 0.33f, 0.42f, 0.02f, FitCushion.Darkened(0.15f));
                }
            }
        p.Floor = (new Vector3(0, 0, 0), 0.5f);
        p.Layer = KitParts.Layers.Body;
        CommonHull(p, w, d, h);
        CutOpen(p, CutSpec.Cabin(w, d, h, 0.42f, 0.36f), (on, _) => CommonDress(on, w, d));
    }

    private static void CorridorRoom(KitParts p, float w, float d, float h)
    {
        p.PortRoom(w, d, FloorOf(p.Accent));
        p.Layer = KitParts.Layers.Inside;
        bool alongX = w >= d;
        float len = Mathf.Max(w, d) - 2 * KitWallT - 0.3f;
        if (alongX) p.Box(len, 0.01f, 0.12f, 0, KitFloorM + 0.005f, 0, p.Accent.Lightened(0.2f));
        else p.Box(0.12f, 0.01f, len, 0, KitFloorM + 0.005f, 0, p.Accent.Lightened(0.2f));
        p.Floor = (Vector3.Zero, 0.4f);
        p.Layer = KitParts.Layers.Body;
        p.ModuleHull(w, d, h);
    }

    /// Where the category's stripe goes over a hull, from its middle: clear of the doors' collars.
    private static float HullBandX(float length) => length >= 5.6f ? Mathf.Min(Mathf.Max(length / 4, 1.5f), length / 2 - 0.6f) : length / 2 - 0.5f;

    private static List<Transform3D> HullWindows(float w, float d, float h)
    {
        var spots = new List<Transform3D>();
        float y0 = KitWallM + 0.08f, length = Mathf.Max(w, d), across = Mathf.Min(w, d);
        float r = Mathf.Min((h - y0) * 0.9f, across * 0.32f);
        var turn = w >= d ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi / 2);
        float bandX = HullBandX(length);
        const float windowDeg = 25f;
        for (float x = -length / 2 + 0.7f; x <= length / 2 - 0.6f; x += 0.9f)
        {
            if (Mathf.Abs(x) < KitDoorM / 2 + 0.35f || Mathf.Abs(Mathf.Abs(x) - bandX) < 0.52f) continue;
            foreach (float side in new[] { -1f, 1f })
            {
                float a = Mathf.DegToRad(windowDeg);
                var n = new Vector3(0, Mathf.Sin(a), side * Mathf.Cos(a));
                var at = new Vector3(x, h - r + Mathf.Sin(a) * (r + 0.02f), side * (across / 2 - r + Mathf.Cos(a) * (r + 0.02f)));
                var basis = new Basis(Vector3.Right, n.Cross(Vector3.Right), n);
                spots.Add(new Transform3D(turn * basis, turn * at));
            }
        }
        return spots;
    }

    private static (Vector2[] Points, Vector2[] Normals) HullProfile(float across, float y0, float h, float r, int arcSteps = 8)
    {
        var points = new List<Vector2> { new(-across / 2, y0) };
        var normals = new List<Vector2> { new(-1, 0) };
        foreach (var (cz, from, to) in new[] { (-across / 2 + r, 180f, 90f), (across / 2 - r, 90f, 0f) })
            for (int i = 0; i <= arcSteps; i++)
            {
                float a = Mathf.DegToRad(Mathf.Lerp(from, to, (float)i / arcSteps));
                var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                points.Add(new Vector2(cz, h - r) + n * r);
                normals.Add(n);
            }
        points.Add(new Vector2(across / 2, y0));
        normals.Add(new Vector2(1, 0));
        return (points.ToArray(), normals.ToArray());
    }

    private static ArrayMesh Extrude(Vector2[] profile, Vector2[] normals, float length, float offset)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var index = new List<int>();
        void Tri(int a, int b, int c, Vector3 n)
        {
            if ((verts[b] - verts[a]).Cross(verts[c] - verts[a]).Dot(n) > 0) index.AddRange([a, c, b]);
            else index.AddRange([a, b, c]);
        }
        float x0 = -length / 2, x1 = length / 2;
        var pts = new Vector2[profile.Length];
        for (int i = 0; i < profile.Length; i++) pts[i] = profile[i] + normals[i] * offset;
        for (int i = 0; i < pts.Length; i++)
            foreach (float x in new[] { x0, x1 })
            {
                verts.Add(new Vector3(x, pts[i].Y, pts[i].X));
                norms.Add(new Vector3(0, normals[i].Y, normals[i].X));
            }
        for (int i = 0; i < pts.Length - 1; i++)
        {
            int a = 2 * i, b = a + 1, c = a + 2, e = a + 3;
            var n = (norms[a] + norms[c]).Normalized();
            Tri(a, b, e, n);
            Tri(a, e, c, n);
        }
        var centre = Vector2.Zero;
        foreach (var p in pts) centre += p;
        centre /= pts.Length;
        foreach (float x in new[] { x0, x1 })
        {
            var n = new Vector3(Mathf.Sign(x), 0, 0);
            int c = verts.Count;
            verts.Add(new Vector3(x, centre.Y, centre.X));
            norms.Add(n);
            foreach (var p in pts) { verts.Add(new Vector3(x, p.Y, p.X)); norms.Add(n); }
            for (int i = 0; i < pts.Length; i++) Tri(c, c + 1 + i, c + 1 + (i + 1) % pts.Length, n);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = norms.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
