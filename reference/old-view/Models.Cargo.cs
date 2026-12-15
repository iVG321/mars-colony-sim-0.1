namespace MarsColony.Game.View;

/// Cargo (props pass, Ivo 2026-12-08: real crates and tanks in place of boxes), for the supply pad by the lander, the supply pile and the boxes the
/// crew carry.
public static partial class Models
{
    private static readonly Color CgWhite = new(0.88f, 0.87f, 0.84f), CgRib = new(0.78f, 0.77f, 0.74f), CgFrame = new(0.3f, 0.31f, 0.33f),
        CgOrange = new(0.93f, 0.48f, 0.14f), CgAlu = new(0.62f, 0.63f, 0.64f), CgStrap = new(0.92f, 0.72f, 0.16f), CgLabel = new(0.95f, 0.95f, 0.93f);

    private static ArrayMesh? _crate, _pallet, _straps;
    private static readonly ArrayMesh?[] _tanks = new ArrayMesh?[3];

    public static readonly Color[] TankBands = [new(0.25f, 0.55f, 0.9f), new(0.3f, 0.7f, 0.35f), new(0.95f, 0.95f, 0.95f)];

    public static ArrayMesh CargoCrate() => _crate ??= Cargo(CrateLook);

    public static ArrayMesh CargoPallet() => _pallet ??= Cargo(PalletLook);

    public static ArrayMesh CargoStraps() => _straps ??= Cargo(StrapsLook);

    public static ArrayMesh CargoTank(int fluid) => _tanks[fluid = Math.Clamp(fluid, 0, 2)] ??= Cargo(p => TankLook(p, TankBands[fluid]));

    private static ArrayMesh Cargo(Action<AirParts> look)
    {
        var p = new AirParts();
        look(p);
        var mesh = MeshMerge.Build(p.Parts, groundShade: false);
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1f, MetallicSpecular = 0.15f });
        return mesh;
    }

    private static void CrateLook(AirParts p)
    {
        const float W = 0.6f, H = 0.5f, D = 0.6f, E = 0.035f;
        p.Box(new Vector3(W - 0.02f, H - 0.02f, D - 0.02f), Vector3.Zero, CgWhite);
        // the frame on the twelve edges
        foreach (float y in new[] { -H / 2 + E / 2, H / 2 - E / 2 })
        {
            p.Box(new Vector3(W, E, E), new Vector3(0, y, -D / 2 + E / 2), CgFrame);
            p.Box(new Vector3(W, E, E), new Vector3(0, y, D / 2 - E / 2), CgFrame);
            p.Box(new Vector3(E, E, D), new Vector3(-W / 2 + E / 2, y, 0), CgFrame);
            p.Box(new Vector3(E, E, D), new Vector3(W / 2 - E / 2, y, 0), CgFrame);
        }
        foreach (float x in new[] { -W / 2 + E / 2, W / 2 - E / 2 })
            foreach (float z in new[] { -D / 2 + E / 2, D / 2 - E / 2 })
                p.Box(new Vector3(E, H, E), new Vector3(x, 0, z), CgFrame);
        // ribs on two faces, the orange band round the middle, latches and the lid's label
        for (int i = -1; i <= 1; i++)
        {
            p.Box(new Vector3(0.025f, H - 0.08f, D + 0.004f), new Vector3(i * 0.15f, 0, 0), CgRib);
            p.Box(new Vector3(W + 0.004f, H - 0.08f, 0.025f), new Vector3(0, 0, i * 0.15f), CgRib);
        }
        p.Box(new Vector3(W + 0.008f, 0.06f, D + 0.008f), new Vector3(0, 0.07f, 0), CgOrange);
        foreach (float x in new[] { -0.15f, 0.15f }) p.Box(new Vector3(0.06f, 0.08f, 0.02f), new Vector3(x, 0.17f, D / 2 + 0.01f), CgFrame);
        p.Box(new Vector3(0.26f, 0.006f, 0.16f), new Vector3(0, H / 2 + 0.002f, 0), CgLabel);
    }

    private static void PalletLook(AirParts p)
    {
        const float W = 1.8f, D = 1.2f;
        p.Box(new Vector3(W, 0.04f, D), new Vector3(W / 2, 0.1f, D / 2), CgAlu);
        foreach (float z in new[] { 0.1f, D / 2, D - 0.1f }) p.Box(new Vector3(W, 0.08f, 0.14f), new Vector3(W / 2, 0.04f, z), CgAlu.Darkened(0.2f));
    }

    private static void StrapsLook(AirParts p)
    {
        const float D = 1.2f;
        foreach (float x in new[] { 0.45f, 1.35f })
        {
            p.Box(new Vector3(0.05f, 1.02f, 0.012f), new Vector3(x, 0.63f, -0.006f), CgStrap);
            p.Box(new Vector3(0.05f, 1.02f, 0.012f), new Vector3(x, 0.63f, D + 0.006f), CgStrap);
            p.Box(new Vector3(0.05f, 0.012f, D + 0.02f), new Vector3(x, 1.126f, D / 2), CgStrap);
        }
    }

    private static void TankLook(AirParts p, Color band)
    {
        const float R = 0.55f, L = 1.6f, Y = 0.78f;
        p.Cyl(R, L, new Vector3(0, Y, 0), CgWhite, 16, Vector3.Right);
        p.Ball(R, new Vector3(-L / 2, Y, 0), CgWhite);
        p.Ball(R, new Vector3(L / 2, Y, 0), CgWhite);
        p.Cyl(R + 0.012f, 0.16f, new Vector3(0.3f, Y, 0), band, 16, Vector3.Right);
        p.Cyl(R + 0.012f, 0.05f, new Vector3(-0.35f, Y, 0), CgOrange, 16, Vector3.Right);
        foreach (float x in new[] { -0.55f, 0.55f })   // the cradle's two saddles on a base frame
        {
            p.Box(new Vector3(0.16f, 0.42f, 1.0f), new Vector3(x, 0.27f, 0), CgFrame);
            p.Box(new Vector3(0.2f, 0.06f, 1.15f), new Vector3(x, 0.03f, 0), CgFrame);
        }
        p.Box(new Vector3(1.3f, 0.06f, 0.1f), new Vector3(0, 0.05f, -0.5f), CgFrame);
        p.Box(new Vector3(1.3f, 0.06f, 0.1f), new Vector3(0, 0.05f, 0.5f), CgFrame);
        p.Cyl(0.05f, 0.2f, new Vector3(-0.1f, Y + R + 0.08f, 0), CgAlu, 8);   // valve and gauge
        p.Cyl(0.09f, 0.04f, new Vector3(-0.1f, Y + R + 0.2f, 0), CgFrame, 10);
        p.Cyl(0.06f, 0.03f, new Vector3(0.12f, Y + R + 0.03f, 0.08f), CgLabel, 10, Vector3.Back);
    }
}
