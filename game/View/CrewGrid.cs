namespace MarsColony.View;

/// <summary>
/// Where the colonists are drawn, bucketed on a ground grid, so hover, picks and the drag box look at the few colonists near the
/// mouse instead of all of them. Rebuilt from the crew layer's drawn positions a few times a second (a colonist walks a few
/// centimetres of screen between rebuilds; queries pad their area by a margin for it). View only.
/// </summary>
public sealed class CrewGrid
{
    const float CellM = 4f;
    readonly Dictionary<long, List<int>> _cells = new();
    readonly Stack<List<int>> _spare = new();
    Vector3[] _pos = Array.Empty<Vector3>();
    bool[] _alive = Array.Empty<bool>();
    int _count;

    public int Count => _count;
    public Vector3 Position(int i) => _pos[i];
    public bool Alive(int i) => _alive[i];

    static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

    /// <summary>Re-buckets every colonist from the drawn positions (one pass, no allocation once warm).</summary>
    public void Rebuild(Vector3[] pos, bool[] alive, int count)
    {
        foreach (var l in _cells.Values) { l.Clear(); _spare.Push(l); }
        _cells.Clear();
        _pos = pos; _alive = alive; _count = count;
        for (int i = 0; i < count; i++)
        {
            var key = Key(Mathf.FloorToInt(pos[i].X / CellM), Mathf.FloorToInt(pos[i].Z / CellM));
            if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = _spare.Count > 0 ? _spare.Pop() : new List<int>();
            list.Add(i);
        }
    }

    /// <summary>Every colonist whose drawn spot falls in the ground box (scene x, z), padded by margin metres.</summary>
    public void Query(float x0, float z0, float x1, float z1, float margin, List<int> into)
    {
        into.Clear();
        int cx0 = Mathf.FloorToInt((Mathf.Min(x0, x1) - margin) / CellM), cx1 = Mathf.FloorToInt((Mathf.Max(x0, x1) + margin) / CellM);
        int cz0 = Mathf.FloorToInt((Mathf.Min(z0, z1) - margin) / CellM), cz1 = Mathf.FloorToInt((Mathf.Max(z0, z1) + margin) / CellM);
        if ((long)(cx1 - cx0 + 1) * (cz1 - cz0 + 1) > _cells.Count * 4L)
        {
            // a box bigger than the crowd: walk the occupied cells instead of the empty ground
            foreach (var (key, list) in _cells)
            {
                int cx = (int)(key >> 32), cz = (int)(uint)key;
                if (cx >= cx0 && cx <= cx1 && cz >= cz0 && cz <= cz1) into.AddRange(list);
            }
            return;
        }
        for (int cx = cx0; cx <= cx1; cx++)
            for (int cz = cz0; cz <= cz1; cz++)
                if (_cells.TryGetValue(Key(cx, cz), out var list)) into.AddRange(list);
    }
}
