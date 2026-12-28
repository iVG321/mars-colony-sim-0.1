using Godot;

namespace MarsColony.View.Models;

/// <summary>What the colony makes, a piece of each as it lies stacked on a marked spot (data header stacks, View/HeapLayer.cs). Origin: the middle of its foot.</summary>
public static partial class Models
{
    private static readonly Dictionary<string, ArrayMesh> GoodsMeshes = new(StringComparer.Ordinal);

    public static ArrayMesh Goods(string resource)
    {
        if (GoodsMeshes.TryGetValue(resource, out var made)) return made;
        var parts = new List<(Mesh, Transform3D, Color)>();
        void Box(float x, float y, float z, float ax, float ay, float az, Color c, float pitch = 0) =>
            parts.Add((new BoxMesh { Size = new Vector3(x, y, z) }, new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), 0, 0)), new Vector3(ax, ay, az)), c));
        void Can(float r, float high, float ay, Color c) => parts.Add((new CylinderMesh { TopRadius = r, BottomRadius = r, Height = high, RadialSegments = 16, Rings = 1 }, new Transform3D(Basis.Identity, new Vector3(0, ay, 0)), c));
        Color steel = ViewStyle.Kit.Steel, frame = ViewStyle.HullFrame, white = ViewStyle.HullWhite, clip = ViewStyle.HullBand, plate = ViewStyle.Shop.MarsSteel;
        switch (resource)
        {
            case "beams":   // one steel section, 2.2 m
                Box(2.2f, 0.025f, 0.15f, 0, 0.0125f, 0, steel); Box(2.2f, 0.025f, 0.15f, 0, 0.1475f, 0, steel.Lightened(0.06f)); Box(2.2f, 0.11f, 0.03f, 0, 0.08f, 0, steel.Darkened(0.18f));
                break;
            case "steel":   // three billets strapped together
                for (int i = 0; i < 3; i++) Box(1.2f, 0.105f, 0.10f, 0.02f * (i - 1), 0.0525f, (i - 1) * 0.112f, plate.Lightened(0.05f * i));
                foreach (float s in Sides) Box(0.045f, 0.115f, 0.35f, s * 0.38f, 0.0575f, 0, clip);
                break;
            case "glass":   // a pane in its edge frame, leaning on the next
                Box(1.0f, 0.82f, 0.018f, 0, 0.42f, 0, new Color(0.55f, 0.72f, 0.74f), -5); Box(1.04f, 0.05f, 0.03f, 0, 0.025f, 0.036f, frame, -5); Box(1.04f, 0.04f, 0.028f, 0, 0.835f, -0.036f, frame, -5);
                break;
            case "panels":   // a wall panel lying flat, steel skins over foam
                Box(1.6f, 0.014f, 1.0f, 0, 0.007f, 0, white.Darkened(0.12f)); Box(1.56f, 0.034f, 0.96f, 0, 0.031f, 0, new Color(0.80f, 0.70f, 0.48f, HullLook.Matte)); Box(1.6f, 0.014f, 1.0f, 0, 0.055f, 0, white);
                break;
            case "bricks":   // a strapped cube of them, every other course turned
                for (int y = 0; y < 4; y++)
                    for (int i = 0; i < 6; i++)
                    {
                        bool turned = y % 2 == 1; float a = (i % 3 - 1) * 0.177f, b = (i / 3 - 0.5f) * 0.266f;
                        Box(turned ? 0.256f : 0.168f, 0.122f, turned ? 0.168f : 0.256f, turned ? b : a, 0.064f + y * 0.13f, turned ? a : b, IndBrick.Darkened(0.06f * ((i + y * 2) % 4)));
                    }
                foreach (float s in Sides) Box(0.04f, 0.53f, 0.54f, s * 0.13f, 0.265f, 0, clip);
                break;
            case "polymer":
                Can(0.21f, 0.60f, 0.30f, white); foreach (float y in new[] { 0.02f, 0.21f, 0.40f, 0.58f }) Can(0.22f, 0.03f, y, frame); Can(0.045f, 0.03f, 0.615f, steel);
                break;
            default:   // a trunk
                Box(0.60f, 0.38f, 0.44f, 0, 0.19f, 0, frame.Lightened(0.10f)); Box(0.62f, 0.05f, 0.46f, 0, 0.28f, 0, frame.Darkened(0.25f));
                foreach (float s in Sides) { Box(0.06f, 0.39f, 0.46f, s * 0.22f, 0.195f, 0, frame.Darkened(0.25f)); Box(0.07f, 0.10f, 0.03f, s * 0.11f, 0.27f, 0.235f, clip); }
                break;
        }
        return GoodsMeshes[resource] = MeshMerge.Build(parts);
    }
}
