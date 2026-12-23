namespace MarsColony.View.Models;

/// <summary>Which layer a model part is drawn in: the body tints with state; trim keeps its colour; the roof hides in a cutaway;
/// the floor and furniture show only in a cutaway; windows glow at night with power; lamps are always lit.</summary>
public enum PartLayer { Body, Trim, Roof, RoofTrim, Floor, Window, Lamp }

/// <summary>One part of a model: a mesh at a place in the model's frame. Colour null = the mesh carries its own vertex colours
/// (alpha = surface: 0 matte, 0.5 glass, 1 metal).</summary>
public sealed record ModelPart(Mesh Mesh, Transform3D At, Color? Colour, PartLayer Layer, float Surface, bool InRoof = false)
{
    /// <summary>Turns a second about the part's own z axis while the building runs (a rotor); 0 stands still.</summary>
    public float Spin { get; init; }
}

/// <summary>
/// A model as a list of parts (rewritten from the old game's Model node for M1): nothing here is a scene node, so the
/// view can draw every building of a kind as one instanced mesh per part (BuildingLayer), 4 colonists or 1000.
/// The old builders call the same Add methods they always did.
/// </summary>
public sealed class Model
{
    public readonly List<ModelPart> Parts = new();
    public float FloorY { get; private set; }
    /// <summary>Where it lets off gas while it runs (stack tops, model frame, their bore in metres): FxLayer draws the plume.</summary>
    public readonly List<(Vector3 At, float R)> Vents = new();

    internal void Add(Mesh mesh, Color colour, Vector3 position, Vector3 rotationDeg = default, bool body = false, bool roof = false, bool window = false,
        (Color Colour, float Energy)? ownGlow = null, bool panel = true, float surface = -1f)
    {
        var at = new Transform3D(Basis.FromEuler(rotationDeg * (Mathf.Pi / 180f)), position);
        var layer = window ? PartLayer.Window : roof ? (body ? PartLayer.Roof : PartLayer.RoofTrim) : body ? PartLayer.Body : PartLayer.Trim;
        if (ownGlow != null && !window) layer = PartLayer.Lamp;
        Parts.Add(new ModelPart(MeshMerge.Edged(mesh), at, colour, layer, !panel ? 0f : surface >= 0 ? surface : 0.7f, roof));
    }

    internal void AddRoof(Node3D node) => AddNode(node, PartLayer.Roof);

    internal void AddFloorNode(Node3D node) => AddNode(node, PartLayer.Floor);

    void AddNode(Node3D node, PartLayer layer)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            Color? c = mi.MaterialOverride is StandardMaterial3D sm ? sm.AlbedoColor : null;
            Parts.Add(new ModelPart(MeshMerge.Edged(mi.Mesh), mi.Transform, c ?? Colors.White, layer, 0.7f));
        }
        node.QueueFree();
    }

    internal void AddCutShell(Mesh mesh, Color colour, Vector3 position) => Parts.Add(new ModelPart(MeshMerge.Edged(mesh), new Transform3D(Basis.Identity, position), colour, PartLayer.Floor, 0f));

    internal void AddFloor(Mesh mesh, Color colour, Vector3 position) => Parts.Add(new ModelPart(MeshMerge.Edged(mesh), new Transform3D(Basis.Identity, position), colour, PartLayer.Floor, 0f));

    internal void AddFurniture(IReadOnlyList<(Mesh Mesh, Transform3D At, Color Colour)> parts) =>
        Parts.Add(new ModelPart(MeshMerge.Build(parts), Transform3D.Identity, null, PartLayer.Floor, 0f));

    internal void AddKitMesh(Mesh mesh, Color accent, bool body, bool roof = false, bool floor = false, bool window = false, bool lamp = false)
    {
        if (Models.VentsOf.TryGetValue(mesh, out var vents)) Vents.AddRange(vents);
        var layer = lamp ? PartLayer.Lamp : window ? PartLayer.Window : floor ? PartLayer.Floor : roof ? (body ? PartLayer.Roof : PartLayer.RoofTrim) : body ? PartLayer.Body : PartLayer.Trim;
        Parts.Add(new ModelPart(mesh, Transform3D.Identity, null, layer, 0f, roof));
    }

    internal void AddRotor(Mesh mesh, Vector3 hub, float turnsPerS) =>
        Parts.Add(new ModelPart(mesh, new Transform3D(Basis.Identity, hub), null, PartLayer.Trim, 0f) { Spin = turnsPerS });

    internal void Interior(float floorY, Vector3 floorCentre, float ringM, bool cabinLight = true) => FloorY = floorY;

    internal void AddBunk(Vector3 mattress, float yawDeg) { }
    internal void AddChair(Vector3 seat, float yawDeg) { }
    internal void AddStation(Vector3 floor, float yawDeg) { }
}

/// <summary>The old game's procedural models, at true scale (1 unit = 1 m), for the M1 start's buildings.</summary>
public static partial class Models
{
    /// <summary>The vents of a baked body, kept beside its shared mesh.</summary>
    internal static readonly Dictionary<Mesh, List<(Vector3 At, float R)>> VentsOf = new();

    /// <summary>The model for a building header's model name and footprint (metres), or a plain box for one with no art yet.</summary>
    public static Model For(string model, float w, float d, float h, Color accent, string? variant = null) => model switch
    {
        "habitat_h1" => Habitat(accent, 1),
        "habitat_inflatable" => KitModel("inflatable", w, d, h, accent, variant),   // the habitat ladder (Models.Homes.cs)
        "habitat_vault" or "habitat_gallery" or "habitat_complex" => KitModel("buried_home", w, d, h, accent, variant),
        "passage" or "passage_buried" => KitModel("tube", w, d, h, accent, variant),
        "command_hub" or "command_hub_2" or "command_hub_3" or "grow_module" or "wind_turbine" or "comms_mast" or "laser_link" or "cargo_pad" or "charging_pad" => KitModel(model, w, d, h, accent, variant),
        "digger" or "smelter" or "workshop" or "metal_shop" or "supply_works" or "storage_yard" or "hamster_wheel" or "polymer_plant" or "slag_heap" or "press" => KitModel(model, w, d, Math.Max(h, 2.6f), accent, variant),   // Models.Industry.cs
        "ice_drill" or "ice_melter" or "water_recycler" or "water_tank" or "dig_site" or "soil_oven" or "ice_well" or "ice_pipeline" => KitModel(model, w, d, h, accent, variant),   // Models.Water.cs
        "oxygen_unit" or "oxygen_unit_twin" or "oxygen_works" or "stack_skid" or "gas_works" or "air_plant" or "amine_scrubber" or "gas_tanks" => AirModel(model, w, d, accent),   // Models.Air.cs
        "greenhouse" or "grow_bay" or "farm_hall" => KitModel("grow_room", w, d, GreenHeight(model), accent, model),   // the food ladder (Models.Food.cs)
        "algae_tanks" or "protein_plant" or "food_works" => FoodSkidModel(model, w, d, accent),
        "wash_booth" or "gym_room" or "common_room" or "science_lab" => KitModel(model, w, d, h, accent, variant),   // rooms people use in their own time (Models.Kit.cs)
        "airlock" => KitModel("suitport_shell", w, d, 3.3f, accent, null, 1),
        "airlock_mars" => KitModel("suitport_shell", w, d, 3.3f, accent, null, 3),   // the Mars-built lock: the vessel's T3 look (brick berm, Mars steel)
        "solar_tile" => SolarModel(w, d),
        "battery_bank" => BatteryModel(w, d),
        "battery_hall" => BatteryModel(w, d, BatteryForm.Hall),
        "water_works" => AirModel(model, w, d, ViewStyle.Kit.Water),
        "solar_array" => SolarModel(w, d, SolarForm.Block),
        "regolith_panel" => SolarModel(w, d, SolarForm.Regolith),
        "radiator_field" => ReactorModel(w, d, ReactorForm.Field),
        "kilopower" => ReactorModel(w, d, ReactorForm.Kilopower),
        "surface_reactor" => ReactorModel(w, d, ReactorForm.Kilopower, berm: true, bigRadiator: true),   // the 40 kW unit: banked, a second radiator
        "fission_plant" => ReactorModel(w, d, ReactorForm.Plant, berm: true),
        "reactor_radiator" => ReactorModel(w, d, ReactorForm.Panel),
        _ => Plain(w, d, h),
    };

    private static Model Plain(float w, float d, float h)
    {
        var m = new Model();
        m.Add(new BoxMesh { Size = new Vector3(w, h, d) }, ViewStyle.Structure, new Vector3(0, h / 2, 0), body: true);
        return m;
    }

    private static ArrayMesh RoundedPanel(float w, float h, float depth, float radius, int segments)
    {
        var outline = new List<Vector2>();   // counter-clockwise, from the bottom-right corner
        float hw = w / 2 - radius, hh = h / 2 - radius;
        Vector2[] centres = [new(hw, -hh), new(hw, hh), new(-hw, hh), new(-hw, -hh)];
        for (int c = 0; c < 4; c++)
            for (int k = 0; k <= segments; k++)
            {
                float a = Mathf.DegToRad(-90 + 90 * c + 90f * k / segments);
                outline.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var index = new List<int>();
        float zf = depth / 2, zb = -depth / 2;
        // the two faces: a fan from the centre (Godot's front faces wind clockwise, so each face's winding is set to match)
        void Cap(float z, Vector3 n, bool front)
        {
            int c = verts.Count;
            verts.Add(new Vector3(0, 0, z));
            normals.Add(n);
            foreach (var p in outline) { verts.Add(new Vector3(p.X, p.Y, z)); normals.Add(n); }
            for (int i = 0; i < outline.Count; i++)
            {
                int a = c + 1 + i, b = c + 1 + (i + 1) % outline.Count;
                if (front) index.AddRange([c, b, a]);
                else index.AddRange([c, a, b]);
            }
        }
        Cap(zf, Vector3.Back, front: true);   // Godot: Back is +z, the face the camera sees from the south
        Cap(zb, Vector3.Forward, front: false);
        // the sides: each outline edge, facing outwards
        for (int i = 0; i < outline.Count; i++)
        {
            var p0 = outline[i];
            var p1 = outline[(i + 1) % outline.Count];
            var e = (p1 - p0).Normalized();
            var n = new Vector3(e.Y, -e.X, 0);
            int v = verts.Count;
            verts.AddRange([new Vector3(p0.X, p0.Y, zf), new Vector3(p1.X, p1.Y, zf), new Vector3(p0.X, p0.Y, zb), new Vector3(p1.X, p1.Y, zb)]);
            normals.AddRange([n, n, n, n]);
            index.AddRange([v, v + 1, v + 2, v + 1, v + 3, v + 2]);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = index.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static Vector3 Radial(float yawDeg) => new(Mathf.Sin(Mathf.DegToRad(yawDeg)), 0, Mathf.Cos(Mathf.DegToRad(yawDeg)));

    private static ArrayMesh Lathe(IReadOnlyList<(float R, float Y)> profile, float fromDeg, float toDeg, int segments, bool flat = false)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();
        var outward = new (float R, float Y)[profile.Count];
        for (int j = 0; j < profile.Count; j++)
        {
            // the outward normal in the (radius, height) plane: the profile's direction turned to its right
            var before = profile[Mathf.Max(j - 1, 0)];
            var after = profile[Mathf.Min(j + 1, profile.Count - 1)];
            float dr = after.R - before.R, dy = after.Y - before.Y, len = Mathf.Sqrt(dr * dr + dy * dy);
            outward[j] = len > 0 ? (dy / len, -dr / len) : (1f, 0f);
        }
        float Angle(int k) => fromDeg + (toDeg - fromDeg) * k / segments;
        Vector3 Point(int j, int k) => Radial(Angle(k)) * profile[j].R + Vector3.Up * profile[j].Y;
        if (flat)
        {
            for (int j = 0; j < profile.Count - 1; j++)
                for (int k = 0; k < segments; k++)
                {
                    var n = (Radial((Angle(k) + Angle(k + 1)) / 2) * ((outward[j].R + outward[j + 1].R) / 2)
                             + Vector3.Up * ((outward[j].Y + outward[j + 1].Y) / 2)).Normalized();
                    int b = verts.Count;
                    foreach (var p in new[] { Point(j, k), Point(j + 1, k), Point(j + 1, k + 1), Point(j, k + 1) })
                    {
                        verts.Add(p);
                        normals.Add(n);
                    }
                    indices.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                }
        }
        else
        {
            for (int j = 0; j < profile.Count; j++)
                for (int k = 0; k <= segments; k++)
                {
                    verts.Add(Point(j, k));
                    normals.Add(Radial(Angle(k)) * outward[j].R + Vector3.Up * outward[j].Y);
                }
            for (int j = 0; j < profile.Count - 1; j++)
                for (int k = 0; k < segments; k++)
                {
                    int bl = j * (segments + 1) + k, br = bl + 1, tl = bl + segments + 1, tr = tl + 1;
                    indices.AddRange(new[] { bl, tl, tr, bl, tr, br });
                }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static ArrayMesh CutHull(float length, float halfWidth, float highM)
    {
        const float wallM = 0.12f, bellyM = 0.3f;
        var parts = new List<(Mesh, Transform3D, Color)>();
        var along = Basis.FromEuler(new Vector3(0, 0, Mathf.Pi / 2));
        foreach (float side in new[] { -1f, 1f })
        {
            parts.Add((new BoxMesh { Size = new Vector3(length, highM, wallM) }, new Transform3D(Basis.Identity, new Vector3(0, highM / 2, side * halfWidth)), Colors.White));
            parts.Add((new CylinderMesh { TopRadius = bellyM, BottomRadius = bellyM, Height = length, RadialSegments = 12 }, new Transform3D(along, new Vector3(0, 0, side * halfWidth)), Colors.White));
            parts.Add((new BoxMesh { Size = new Vector3(wallM, highM, 2 * halfWidth) }, new Transform3D(Basis.Identity, new Vector3(side * length / 2, highM / 2, 0)), Colors.White));
        }
        return MeshMerge.Build(parts);
    }

    private static void HabitatInside(Model m, float floorY)
    {
        var c = ViewStyle.Inside;
        var parts = new List<(Mesh, Transform3D, Color)>();
        foreach (float z in new[] { 1.55f, -1.55f })
        {
            var foot = new Vector3(4.3f, floorY, z);
            DoubleBunk(parts, foot, 90f);
            m.AddBunk(foot + new Vector3(0, BunkLowM, 0), 90f);
            m.AddBunk(foot + new Vector3(0, BunkHighM, 0), 90f);
        }
        parts.Add((new BoxMesh { Size = new Vector3(1.4f, 0.05f, 0.8f) }, At(0.2f, floorY + 0.74f, 0), c.Table));
        parts.Add((new BoxMesh { Size = new Vector3(0.12f, 0.7f, 0.12f) }, At(0.2f, floorY + 0.36f, 0), c.Frame));
        foreach (float z in new[] { 0.75f, -0.75f })
            foreach (float x in new[] { -0.2f, 0.6f })
            {
                float face = z > 0 ? 180f : 0f;
                var seat = new Vector3(x, floorY, z);
                Chair(parts, seat, face);
                m.AddChair(seat, face);
            }
        // the galley: a counter with a water dispenser on the north wall
        parts.Add((new BoxMesh { Size = new Vector3(2.0f, 0.9f, 0.6f) }, At(-2.3f, floorY + 0.45f, -1.75f), c.Desk));
        parts.Add((new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 0.5f }, At(-1.6f, floorY + 1.15f, -1.8f), c.Screen.Darkened(0.3f)));
        // a work desk with a screen on the south wall
        parts.Add((new BoxMesh { Size = new Vector3(1.4f, 0.05f, 0.6f) }, At(-2.3f, floorY + 0.74f, 1.75f), c.Desk));
        parts.Add((new BoxMesh { Size = new Vector3(0.7f, 0.45f, 0.05f) }, At(-2.3f, floorY + 1.05f, 1.98f), c.Screen));
        m.AddFurniture(parts);
        m.Interior(floorY, new Vector3(-2.2f, floorY, 0), 0.7f);
    }

    private const float BunkLowM = 0.45f, BunkHighM = 1.45f;

    private static Transform3D At(float x, float y, float z) => new(Basis.Identity, new Vector3(x, y, z));

    private static void DoubleBunk(List<(Mesh, Transform3D, Color)> parts, Vector3 foot, float yawDeg)
    {
        var c = ViewStyle.Inside;
        var frame = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), foot);
        foreach (float level in new[] { BunkLowM, BunkHighM })
        {
            parts.Add((new BoxMesh { Size = new Vector3(0.92f, 0.08f, 2.0f) }, frame * At(0, level - 0.16f, 0), c.Frame));
            parts.Add((new BoxMesh { Size = new Vector3(0.84f, 0.12f, 1.92f) }, frame * At(0, level - 0.06f, 0), c.Mattress));
            parts.Add((new BoxMesh { Size = new Vector3(0.86f, 0.03f, 1.1f) }, frame * At(0, level + 0.005f, -0.35f), c.Blanket));
            parts.Add((new BoxMesh { Size = new Vector3(0.6f, 0.08f, 0.32f) }, frame * At(0, level + 0.04f, 0.74f), c.Pillow));
        }
        foreach (float x in new[] { -0.44f, 0.44f })
            foreach (float z in new[] { -0.98f, 0.98f })
                parts.Add((new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = BunkHighM + 0.25f, RadialSegments = 6 }, frame * At(x, (BunkHighM + 0.25f) / 2, z), c.Frame));
    }

    private static void Chair(List<(Mesh, Transform3D, Color)> parts, Vector3 seat, float yawDeg)
    {
        var c = ViewStyle.Inside;
        var frame = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)), seat);
        parts.Add((new BoxMesh { Size = new Vector3(0.46f, 0.06f, 0.46f) }, frame * At(0, 0.44f, 0), c.Chair));
        parts.Add((new BoxMesh { Size = new Vector3(0.46f, 0.5f, 0.06f) }, frame * At(0, 0.72f, -0.22f), c.Chair));
        parts.Add((new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.06f, Height = 0.42f, RadialSegments = 8 }, frame * At(0, 0.21f, 0), c.Frame));
    }

    private static void Stool(List<(Mesh, Transform3D, Color)> parts, Vector3 seat)
    {
        var c = ViewStyle.Inside;
        parts.Add((new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = 0.06f, RadialSegments = 12 }, At(seat.X, seat.Y + 0.44f, seat.Z), c.Chair));
        parts.Add((new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.08f, Height = 0.42f, RadialSegments = 8 }, At(seat.X, seat.Y + 0.21f, seat.Z), c.Frame));
    }

    private static void RoundTable(List<(Mesh, Transform3D, Color)> parts, Vector3 at, float radiusM)
    {
        var c = ViewStyle.Inside;
        parts.Add((new CylinderMesh { TopRadius = radiusM, BottomRadius = radiusM, Height = 0.05f, RadialSegments = 24 }, At(at.X, at.Y + 0.74f, at.Z), c.Table));
        parts.Add((new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.25f, Height = 0.72f, RadialSegments = 12 }, At(at.X, at.Y + 0.36f, at.Z), c.Frame));
    }


    private static void ShellStrip(Model m, Color accent, float r, float axisY, float along, float length, bool alongX)
    {
        const float bandM = 0.55f, thickM = 0.08f, below = 0.12f;   // the band, and the sine of its angle below the axis
        var strip = accent.Darkened(0.3f);   // a shade under the accent, so it reads on the tinted shell
        float across = Mathf.Sqrt(1 - below * below) * (r + 0.02f), yAt = axisY - below * (r + 0.02f), tiltDeg = Mathf.RadToDeg(Mathf.Asin(below));
        foreach (float side in new[] { -1f, 1f })
        {
            if (alongX)
                m.Add(new BoxMesh { Size = new Vector3(length, bandM, thickM) }, strip, new Vector3(along, yAt, side * across), new Vector3(side * tiltDeg, 0, 0), roof: true);
            else
                m.Add(new BoxMesh { Size = new Vector3(thickM, bandM, length) }, strip, new Vector3(side * across, yAt, along), new Vector3(0, 0, -side * tiltDeg), roof: true);
        }
    }

    private static Vector3 TiltTo(Vector3 axis)
    {
        var q = new Quaternion(Vector3.Up, axis.Normalized());
        return new Basis(q).GetEuler() * (180f / Mathf.Pi);
    }
}
