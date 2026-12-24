using Godot;

namespace MarsColony.View.Models;

/// <summary>The cloth View/CoverLayer.cs lays over people: flat sheets, given their folds by cover.gdshader.</summary>
public static partial class Models
{
    private const float ShowerFrontM = 0.52f, ShowerRailM = 1.91f, ShowerSillM = 0.02f;   // from where they stand (WashBooth): the rail before them, how high it is over their feet, and where the curtain ends

    /// <summary>x from -1 to 1 across the bed, z from 0 at the feet to 1 at the chest.</summary>
    public static ArrayMesh Blanket() => Sheet(20, 28, (u, v) => new Vector3(u * 2 - 1, 0, v), Vector3.Up);

    /// <summary>The curtain drawn across the shower, metres from where they stand.</summary>
    public static ArrayMesh ShowerCurtain() => Sheet(60, 4, (u, v) => new Vector3((u - 0.5f) * 0.835f, Mathf.Lerp(ShowerSillM, ShowerRailM, v), ShowerFrontM), Vector3.Back);

    private static ArrayMesh Sheet(int across, int along, Func<float, float, Vector3> at, Vector3 faces)
    {
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var index = new List<int>();
        for (int j = 0; j <= along; j++)
            for (int i = 0; i <= across; i++)
            {
                float u = i / (float)across, v = j / (float)along;
                verts.Add(at(u, v)); uvs.Add(new Vector2(u, v));
                if (i == across || j == along) continue;
                int b = j * (across + 1) + i, up = b + across + 1;
                index.AddRange([b, up, up + 1, b, up + 1, b + 1]);
            }
        return Baked(verts, verts.Select(_ => faces).ToList(), uvs, uvs, index);
    }
}
