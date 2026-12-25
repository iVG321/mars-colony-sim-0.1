using System.IO;

namespace MarsColony.View;

/// <summary>The console's signs (art/signs/NAME.svg, white): drawn at the very size they are shown at, so they stay sharp at any window and
/// interface size, and tinted by whoever draws them. A building group's sign has the group's own name; one without a file gets "other".</summary>
public static class Signs
{
    static readonly Dictionary<(string, int), Texture2D?> _made = new();
    static readonly Dictionary<string, string?> _files = new(StringComparer.Ordinal);

    static string? File(string name)
    {
        if (_files.TryGetValue(name, out var svg)) return svg;
        string path = Path.Combine(ProjectSettings.GlobalizePath("res://art/signs"), name + ".svg");
        return _files[name] = System.IO.File.Exists(path) ? System.IO.File.ReadAllText(path) : name == "other" ? null : File("other");
    }

    /// <summary>The sign in a square of <paramref name="px"/>, its top left corner at <paramref name="at"/>.</summary>
    public static void Draw(CanvasItem ci, string name, Vector2 at, float px, Color ink)
    {
        int real = Mathf.RoundToInt(px * GameSettings.ShownScale);
        if (!_made.TryGetValue((name, real), out var tex))
        {
            var img = new Image();
            tex = File(name) is { } svg && img.LoadSvgFromString(svg, real / 24f) == Error.Ok ? ImageTexture.CreateFromImage(img) : null;
            _made[(name, real)] = tex;
        }
        if (tex != null) ci.DrawTextureRect(tex, new Rect2(at, new Vector2(px, px)), false, ink);
    }
}
