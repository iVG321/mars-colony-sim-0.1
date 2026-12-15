namespace MarsColony.Game.View;

/// The glyph set in the engine: textures from <see cref="GlyphTable"/>'s bytes, and the mark floating over a unit in Critical (a red hexagon with its
/// pictogram, a slow pulse that stops under reduced motion).
public static class Glyphs
{
    private static readonly Dictionary<(Pictogram?, Severity, int), Texture2D> Textures = new();
    public static void ReleaseTextures() { foreach (var t in Textures.Values) t.Dispose(); Textures.Clear(); }

    public static Texture2D Texture(GlyphSpec spec, int px)
    {
        var key = (spec.Picture, spec.Severity, px);
        if (Textures.TryGetValue(key, out var t)) return t;
        var image = Image.CreateFromData(px, px, false, Image.Format.Rgba8, GlyphTable.Rgba(spec, px));
        return Textures[key] = ImageTexture.CreateFromImage(image);
    }

    public static Texture2D Texture(Pictogram? picture, Severity severity, GlyphPlace place)
    {
        var spec = GlyphTable.Spec(picture, severity, place);
        return Texture(spec, spec.SizePx);
    }

    public static Sprite3D MakeMark() => new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        FixedSize = true,
        PixelSize = Icons.FixedPixelSize(GlyphTable.LargePx, GlyphTable.LargePx),
        NoDepthTest = true,
        Shaded = false,
        Offset = new Vector2(0, GlyphTable.LargePx / 2f),   // it stands on its position, as the labels do
        RenderPriority = 11,
        TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
        Visible = false,
    };

    public static void ShowCritical(Sprite3D mark, bool visible, Pictogram? picture)
    {
        mark.Visible = visible;
        if (!visible) return;
        var spec = GlyphTable.Spec(picture, Severity.Critical, GlyphPlace.World);
        mark.Texture = Texture(spec, spec.SizePx);
        var (alpha, scale) = GlyphTable.Pulse(spec, Time.GetTicksMsec() / 1000.0, GameSettings.ReducedMotion);
        mark.Modulate = new Color(1, 1, 1, alpha);
        mark.Scale = Vector3.One * scale;
    }

    public static bool Under(Sprite3D mark, Camera3D camera, Vector2 screen)
    {
        if (!mark.Visible || camera.IsPositionBehind(mark.GlobalPosition)) return false;
        var centre = camera.UnprojectPosition(mark.GlobalPosition) - new Vector2(0, GlyphTable.LargePx / 2f);
        return centre.DistanceTo(screen) <= GlyphTable.LargePx / 2f;
    }
}
