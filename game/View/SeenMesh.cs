namespace MarsColony.View;

/// <summary>
/// Many copies of one mesh, of which only those the camera can see (or whose shadow it can) go to the graphics card. Godot culls a MultiMesh
/// whole: with 250 bases on the plain, one in view had all 250 drawn, and again for every shadow. The packed list is only written when
/// it changes, so a small colony costs nothing here.
/// </summary>
public sealed class SeenMesh
{
    // where the camera looks, once a frame for all of them
    static Plane[] s_planes = Array.Empty<Plane>();
    static Transform3D s_at;
    static float s_fov, s_shadowPerM, s_lens = 1;
    static int s_version;
    const float MarginM = 4;   // the camera moves on after this is asked

    /// <summary>Once a frame, before any See: the camera, and how far a metre of height throws its shadow.</summary>
    public static void Look(Camera3D camera, float shadowPerM)
    {
        shadowPerM = Mathf.Ceil(shadowPerM * 2) / 2;   // in steps, so a moving sun does not rewrite the lists every frame
        if (camera.GlobalTransform == s_at && camera.Fov == s_fov && shadowPerM == s_shadowPerM) return;
        s_at = camera.GlobalTransform; s_fov = camera.Fov; s_shadowPerM = shadowPerM;
        s_lens = Mathf.Tan(Mathf.DegToRad(s_fov) / 2) / Mathf.Tan(Mathf.DegToRad(CameraRig.FreeFovDeg) / 2);
        s_planes = camera.GetFrustum().ToArray();
        s_version++;
    }

    /// <summary>Can the camera see something this big here, or its shadow?</summary>
    public static bool Sees(Vector3 at, float radius, float height)
    {
        float r = radius + height * s_shadowPerM + MarginM;
        foreach (var p in s_planes) if (p.DistanceTo(at) > r) return false;
        return true;
    }

    /// <summary>How far off a thing this big looks (m to its near side, through the free camera's lens: a long lens brings it closer).</summary>
    static float Away(Vector3 at, float radius) => Mathf.Max(0, at.DistanceTo(s_at.Origin) - radius) * s_lens;

    readonly MultiMesh _mesh;
    readonly int _stride;   // floats a copy: 12 for the place, 4 more with a colour, 4 more with custom data
    readonly float _radius, _height;
    float[] _packed = Array.Empty<float>();
    int[] _shown = Array.Empty<int>();
    int _count = -1, _seenAt = -1;
    bool _dirty;
    readonly List<int> _left = new();   // copies something else draws for now

    /// <summary>Only the copies that look this far off are drawn: a mesh made with detail for close by, and a plain one for the rest.</summary>
    public (float FromM, float ToM) Range { get; init; } = (0, float.MaxValue);

    /// <summary>Every copy's floats, as MultiMesh.Buffer has them. Write here, then Changed().</summary>
    public float[] All { get; private set; } = Array.Empty<float>();

    /// <param name="part">How the mesh sits in what is placed (its size counts, not where).</param>
    public SeenMesh(MultiMesh mesh, Transform3D part)
    {
        _mesh = mesh;
        _stride = 12 + (mesh.UseColors ? 4 : 0) + (mesh.UseCustomData ? 4 : 0);
        var box = new Transform3D(part.Basis, Vector3.Zero) * mesh.Mesh.GetAabb();
        for (int i = 0; i < 8; i++) _radius = Mathf.Max(_radius, box.GetEndpoint(i).Length());
        _height = Mathf.Max(0, box.End.Y);
    }

    public void Resize(int copies)
    {
        if (_mesh.InstanceCount != copies) _mesh.InstanceCount = copies;
        All = new float[copies * _stride]; _packed = new float[copies * _stride]; _shown = new int[copies];
        _count = -1; _left.Clear(); Changed();
    }

    public void Changed() { _dirty = true; Version++; }

    /// <summary>Another number: the floats are other ones.</summary>
    public int Version { get; private set; }
    public MultiMesh Mesh => _mesh;
    public int Stride => _stride;

    /// <summary>This copy is drawn elsewhere for now (Roofs), or here again.</summary>
    public void Leave(int copy, bool left) { if (left) _left.Add(copy); else _left.Remove(copy); _dirty = true; }

    /// <summary>Would this copy be drawn now: is it in view, and as far off as it is made for?</summary>
    public bool Shown(int copy)
    {
        int o = copy * _stride;
        var at = new Vector3(All[o + 3], All[o + 7], All[o + 11]);
        if (!Sees(at, _radius, _height)) return false;
        if (Range.ToM == float.MaxValue && Range.FromM <= 0) return true;
        float away = Away(at, _radius);
        return away >= Range.FromM && away < Range.ToM;
    }

    /// <summary>Once a frame: packs the copies in view, when what is in view or a copy itself has changed.</summary>
    public void See()
    {
        if (!_dirty && _seenAt == s_version) return;
        _seenAt = s_version;
        int n = 0;
        bool same = !_dirty;
        for (int i = 0; i < _shown.Length; i++)
        {
            if (!Shown(i) || _left.Count > 0 && _left.Contains(i)) continue;
            if (same && (n >= _count || _shown[n] != i)) same = false;
            _shown[n++] = i;
        }
        if (same && n == _count) return;
        _count = n; _dirty = false;
        for (int k = 0; k < n; k++) Array.Copy(All, _shown[k] * _stride, _packed, k * _stride, _stride);
        if (_packed.Length > 0) _mesh.Buffer = _packed;
        _mesh.VisibleInstanceCount = n;
    }
}
