namespace MarsColony.View.Models;

/// The surface a vertex colour's alpha carries into the parts shader (from the old hull look): metal, glass or matte.
public static class HullLook
{
    public const float Metal = 1f, Glass = 0.5f, Matte = 0f;

    public static Color Glazed(Color c) => c with { A = Glass };
    public static Color Dull(Color c) => c with { A = Matte };
}
