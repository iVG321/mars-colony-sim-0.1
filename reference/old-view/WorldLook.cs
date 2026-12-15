namespace MarsColony.Game.View;

/// The world graphics pass's shared textures (slice 1, 2026-12-04): four regolith ground textures, each loaded once and shared by the terrain's one
/// shader material.
public static class WorldLook
{
    private static Texture2D? _dusty, _gravel, _rocky, _sparse;

    private static Texture2D Load(ref Texture2D? slot, string name) => slot ??= GD.Load<Texture2D>($"res://art/world/{name}.jpg");

    public static Texture2D Dusty => Load(ref _dusty, "ground_regolith_dusty_02");
    public static Texture2D Gravel => Load(ref _gravel, "ground_regolith_gravel_01");
    public static Texture2D Rocky => Load(ref _rocky, "ground_regolith_rocky_04");
    public static Texture2D Sparse => Load(ref _sparse, "ground_regolith_sparse_03");
}
