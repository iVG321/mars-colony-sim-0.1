using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>Where a camera stands, in CameraRig's own numbers, so the player's camera can go and stand there too.</summary>
public readonly record struct CamPose(Vector3 Focus, float Distance, float YawDeg, float PitchDeg, float FovDeg);

/// <summary>What a picture is of: a middle, how far it reaches, how tall it stands; Box: the thing's own box, which is not in its own way;
/// Front: the way it looks (scene yaw, radians), or NaN; Who: the person it is of, or -1.</summary>
public sealed record Sitter(Vector3 At, float Radius, float Height)
{
    public int Box { get; init; } = -1;
    public float Front { get; init; } = float.NaN;
    public int Who { get; init; } = -1;
    /// <summary>For one who moves: how far they have gone since, at a time of the view's clock.</summary>
    public Func<double, Vector3>? Moved { get; init; }
}

/// <summary>People lined up for a picture: their feet, and the way they face (toward the camera).</summary>
public sealed record LineUp(IReadOnlyList<(int Index, Vector3 At)> Places, float Yaw);

/// <summary>A picture that could be taken: the pose, how good it should be (0 to 1), who is in it (Colonists list places), and the line-up.</summary>
public sealed record Framing(CamPose Pose, float Score, IReadOnlyList<int> People, LineUp? Posed);

/// <summary>
/// Finds the angle for a picture. It looks at the place as a photographer would: walks round the subject, crouches or climbs a little, and for
/// each spot asks: can I see it, or is a wall in the way? Who else is in it, and are they big enough to know? Where is the Sun? It works on
/// boxes round the buildings near by, never on the whole colony. Look, on the drawing thread, takes down what stands where; the walk round
/// (Round, LinedUp, Again: tens of ms in a big base) touches nothing but that, so it goes on another thread, one at a time.
/// </summary>
public sealed class Composer
{
    readonly record struct Box(Vector3 Min, Vector3 Max, int Id);
    readonly List<Box> _boxes = new();
    readonly List<(int I, Vector3 Feet)> _folk = new();
    ShotDef _shot = null!;
    Vector3 _sun;
    float _aspect, _reach;
    Vector3 _near;
    MarsColony.World.Land? _land;   // the ground as it was at the look: a new one is a new object
    /// <summary>A sitter that is a whole cluster: what stands within its radius is it.</summary>
    public const int AnyBox = -2;
    const float PersonM = 1.8f;
    const float FrameIn = 0.94f;   // of the picture's half: nothing that counts sits right at the edge

    /// <summary>Before a look round: what stands near the subject (reachM) and who is about. feet: where each colonist is drawn, NaN for one who is not.</summary>
    public void Look(ColonySnapshot s, BuildingLayer buildings, ShotDef shot, Vector3 near, float reachM, IReadOnlyList<Vector3> feet, float aspect, bool nobody, double now)
    {
        _shot = shot; _aspect = aspect; _land = OnLand.Now;
        _boxes.Clear(); _folk.Clear();
        for (int i = 0; i < s.Buildings.Count; i++)
        {
            var b = s.Buildings[i];
            if (Math.Abs(b.X - near.X) > reachM + b.HalfX || Math.Abs(-b.Y - near.Z) > reachM + b.HalfY) continue;
            float tall = buildings.HeightOfKind(b.Kind) * (b.Work is { } w ? 0.3f + 0.7f * (float)w.Done : 1), hx = (float)b.HalfX, hz = (float)b.HalfY;
            if (tall > 4 * Mathf.Max(hx, hz) || tall > 9 && hx < 6) hx = hz = 0.7f;   // a mast or a turbine: you see past it
            _boxes.Add(new Box(new Vector3((float)b.X - hx, (float)b.Z - 1, (float)-b.Y - hz), new Vector3((float)b.X + hx, (float)b.Z + tall, (float)-b.Y + hz), i));
        }
        foreach (var sh in Landers(s))
        {
            var at = new Vector3((float)sh.X, OnLand.At(sh.X, sh.Y), (float)-sh.Y);
            if (Mathf.Abs(at.X - near.X) < reachM + 5 && Mathf.Abs(at.Z - near.Z) < reachM + 5)
                _boxes.Add(new Box(at + new Vector3(-LanderR, 0, -LanderR), at + new Vector3(LanderR, LanderH, LanderR), LanderId - sh.Index));
        }
        foreach (var v in s.Vehicles)
        {
            var at = VehicleLayer.WorldOf(v, now).Origin;
            float r = (float)v.LengthM * 0.45f;
            if (Mathf.Abs(at.X - near.X) < reachM && Mathf.Abs(at.Z - near.Z) < reachM && at.DistanceTo(near) > 1) _boxes.Add(new Box(at - new Vector3(r, 0, r), at + new Vector3(r, 2, r), VehicleId));
        }
        if (!nobody)
            for (int i = 0; i < feet.Count && i < s.Colonists.Count; i++)
            {
                var c = s.Colonists[i];
                if (!c.Alive || !float.IsFinite(feet[i].X) || !c.Outside) continue;
                if (Mathf.Abs(feet[i].X - near.X) < reachM && Mathf.Abs(feet[i].Z - near.Z) < reachM) _folk.Add((i, feet[i]));
            }
        if (_folk.Count > MostFolk)   // the nearest: the rest are no bigger than a pixel or two
        {
            _folk.Sort((a, b) => a.Feet.DistanceSquaredTo(near).CompareTo(b.Feet.DistanceSquaredTo(near)));
            _folk.RemoveRange(MostFolk, _folk.Count - MostFolk);
        }
        float az = Mathf.DegToRad((float)s.SunAzimuthDeg), el = Mathf.DegToRad((float)s.SunElevationDeg);
        _sun = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), -Mathf.Cos(az) * Mathf.Cos(el));
    }

    const int MostFolk = 24;
    public const float LanderR = 5.2f, LanderH = 10.4f;
    public const int LanderId = -100;
    const int VehicleId = -50;
    /// <summary>The landers standing on the plain.</summary>
    public static IEnumerable<ShipSnap> Landers(ColonySnapshot s) => s.Earth == null ? Array.Empty<ShipSnap>() : s.Earth.Ships.Where(sh => sh.State == ShipState.Down || sh.CargoDown);

    /// <summary>The best few framings of a sitter, best first, from sides well apart.</summary>
    public List<Framing> Round(Sitter it, int most)
    {
        var found = new List<Framing>();
        float half = Mathf.Tan(Mathf.DegToRad((float)_shot.Fov) / 2);
        // far enough that it fills its share of the picture, whichever way it is the longer
        float dist = Mathf.Max(it.Height / 2 / (half * (float)_shot.Fill), it.Radius / (half * _aspect * (float)_shot.Fill));
        dist = Mathf.Max(dist, 4) + it.Radius * 0.5f;
        for (int k = 0; k < 24; k++)
            foreach (double pitch in _shot.Pitch)
                foreach (float side in Thirds)
                {
                    float yaw = k * 15 + 7;
                    var back = PhotoEye.At(new CamPose(Vector3.Zero, 1, yaw, (float)pitch, 0)).Basis;
                    // off the middle, a little; the ground takes the lower part and the sky the rest
                    var focus = it.At + Vector3.Up * it.Height * 0.5f + back.X * side * dist * half * _aspect + Vector3.Up * dist * half * 0.12f;
                    if (Judge(new CamPose(focus, dist, yaw, (float)pitch, (float)_shot.Fov), it, null) is { } f) found.Add(f);
                }
        return Apart(found, most);
    }
    static readonly float[] Thirds = [-0.16f, 0.16f];

    /// <summary>The same place as before, as it looks now (the album's series).</summary>
    public Framing? Again(CamPose p, Sitter it) => Judge(p, it, null);

    /// <summary>People lined up somewhere before a building or a ship: the best few, best first. who: Colonists list places, or -1 for a gap.</summary>
    public List<Framing> LinedUp(Sitter behind, IReadOnlyList<int> who, int most)
    {
        var found = new List<Framing>();
        int n = who.Count, rows = n <= 7 ? 1 : n <= 16 ? 2 : 3, wide = (n + rows - 1) / rows;
        const float apart = 0.92f, deep = 0.95f;
        float width = (wide - 1) * apart + 1.0f, half = Mathf.Tan(Mathf.DegToRad((float)_shot.Fov) / 2);
        float dist = Mathf.Max(width / 2 / (half * _aspect * (float)_shot.Fill), PersonM / 2 / (half * 0.44f)) + rows * deep;
        for (int k = 0; k < 24; k++)
            foreach (float off in StandOff)
            {
                float dir = Mathf.DegToRad(k * 15 + 7);
                var outward = new Vector3(Mathf.Sin(dir), 0, Mathf.Cos(dir));
                var mid = behind.At + outward * (behind.Radius + off);
                foreach (float turn in Turns)
                {
                    float yaw = dir + Mathf.DegToRad(turn);
                    var face = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var right = new Vector3(face.Z, 0, -face.X);
                    var places = new List<(int, Vector3)>(n);
                    float low = float.MaxValue, high = float.MinValue; bool clear = true;
                    for (int i = 0; i < n && clear; i++)
                    {
                        int row = i / wide, inRow = Math.Min(wide, n - row * wide), at = i % wide;
                        // no two stand quite in line
                        float loose = ((i * 7919) % 100 / 100f - 0.5f) * 0.22f;
                        var p = mid + right * ((at - (inRow - 1) / 2f) * apart + (row % 2) * apart * (inRow == wide && row > 0 ? 0.5f : 0)) - face * (row * deep + loose);
                        p.Y = Ground(p.X, -p.Z);
                        low = Mathf.Min(low, p.Y); high = Mathf.Max(high, p.Y);
                        foreach (var b in _boxes)
                            if (p.X > b.Min.X - 0.7f && p.X < b.Max.X + 0.7f && p.Z > b.Min.Z - 0.7f && p.Z < b.Max.Z + 0.7f) { clear = false; break; }
                        places.Add((who[i], p));
                    }
                    if (!clear || high - low > 0.7f) continue;
                    var group = new Sitter(mid with { Y = (low + high) / 2 } - face * ((rows - 1) * deep / 2), width / 2, PersonM + rows * 0.1f);
                    foreach (double pitch in _shot.Pitch)
                    {
                        double down = pitch + (rows - 1) * 5;   // over the first row's helmets
                        var pose = new CamPose(group.At + Vector3.Up * (PersonM * 0.5f + dist * half * 0.3f), dist, Mathf.RadToDeg(yaw), (float)down, (float)_shot.Fov);
                        if (Judge(pose, group, behind) is { } f)
                            found.Add(f with { People = who.Where(i => i >= 0).ToList(), Posed = new LineUp(places, yaw) });
                    }
                }
            }
        return Apart(found, most);
    }
    static readonly float[] StandOff = [4, 8, 13], Turns = [-22, 0, 22];

    static List<Framing> Apart(List<Framing> all, int most)
    {
        all.Sort((a, b) => b.Score.CompareTo(a.Score));
        var kept = new List<Framing>();
        foreach (var f in all)
        {
            if (kept.Count >= most) break;
            if (kept.All(o => Mathf.Abs(Mathf.AngleDifference(Mathf.DegToRad(o.Pose.YawDeg), Mathf.DegToRad(f.Pose.YawDeg))) > 0.5f || o.Pose.Focus.DistanceTo(f.Pose.Focus) > o.Pose.Distance)) kept.Add(f);
        }
        return kept;
    }

    /// <summary>How good the picture from here would be, or null when it would be none.</summary>
    Framing? Judge(CamPose p, Sitter it, Sitter? behind)
    {
        (_near, _reach) = (it.At, it.Radius);
        var at = PhotoEye.At(p);
        var eye = at.Origin;
        float ground = Ground(eye.X, -eye.Z);
        if (eye.Y < ground + 0.9f) return null;
        foreach (var b in _boxes)
            if (eye.X > b.Min.X - 1.2f && eye.X < b.Max.X + 1.2f && eye.Z > b.Min.Z - 1.2f && eye.Z < b.Max.Z + 1.2f && eye.Y < b.Max.Y + 1) return null;
        float half = Mathf.Tan(Mathf.DegToRad(p.FovDeg) / 2);

        // can it be seen: the middle, the top, both sides and low in front
        var side = at.Basis.X * it.Radius * 0.8f;
        var mid = it.At + Vector3.Up * it.Height * 0.55f;
        int seen = 0;
        for (int i = 0; i < 5; i++)
        {
            var q = i switch { 0 => mid, 1 => it.At + Vector3.Up * it.Height * 0.95f, 2 => mid + side, 3 => mid - side, _ => it.At + Vector3.Up * it.Height * 0.25f + (at.Basis.Z with { Y = 0 }).Normalized() * it.Radius * 0.6f };
            if (InFrame(at, q, half, out _) && Clear(eye, q, it.Box)) seen++;
            else if (i == 0) return null;
        }
        if (seen < 4) return null;

        // who is in it: big enough to be somebody, and not a helmet against the lens
        var people = new List<int>();
        float company = 0;
        foreach (var (i, feet) in _folk)
        {
            var chest = feet + Vector3.Up * PersonM * 0.7f;
            if (!InFrame(at, chest, half, out float d)) { if (d > 0 && d < 3 && chest.DistanceTo(eye) < 3) return null; continue; }
            if (d < 3) return null;
            float tall = PersonM / (2 * d * half);
            if (tall < 0.035f || !Clear(eye, chest, -1)) continue;
            people.Add(i);
            company += Mathf.Clamp(tall / 0.12f, 0.3f, 1);
        }
        if (behind == null && people.Count < _shot.People) return null;
        if (it.Who >= 0 && !people.Contains(it.Who)) return null;
        if (it.Who >= 0) { people.Remove(it.Who); people.Insert(0, it.Who); }
        float folk = behind != null || _shot.Want == 0 ? 1 : Mathf.Clamp(company / _shot.Want, 0, 1);

        // the light: how far the Sun stands from behind the camera (0) round to straight ahead (180)
        var toEye = (at.Basis.Z with { Y = 0 }).Normalized();
        float away = Mathf.RadToDeg((_sun with { Y = 0 }).Normalized().AngleTo(toEye));
        float light = _shot.Light switch
        {
            "front" => Bell(away, 38, 45), "back" => away < 150 ? 0 : 1 - (180 - away) / 45, _ => Bell(away, 62, 50),
        };
        if (_shot.Light == "back" && light <= 0) return null;

        // a corner shows a building's length and its face; its front is the side with the doors
        float angle = 1;
        if (!float.IsNaN(it.Front)) angle = Bell(Mathf.RadToDeg(Mathf.Abs(Mathf.AngleDifference(it.Front, Mathf.DegToRad(p.YawDeg)))), 38, 60);

        // what stands behind: the base says where this is. And nothing big and near in a corner of the picture
        float depth = 0, clutter = 0, far = it.At.DistanceTo(eye);
        foreach (var b in _boxes)
        {
            if (Of(b, it.Box)) continue;
            bool whole = InFrame(at, (b.Min + b.Max) / 2, half, out float d), any = false;
            if (d > far + it.Radius && whole) depth += Mathf.Clamp((b.Max - b.Min).Length() / (d * half) * 0.4f, 0, 0.5f);
            if (b.Max.Y - b.Min.Y < 1.5f) continue;
            // nearer than the subject: any corner of it that shows is in the way, half of one at the edge most of all
            for (int i = 0; i < 8 && !any; i++)
                any = InFrame(at, new Vector3((i & 1) == 0 ? b.Min.X : b.Max.X, (i & 2) == 0 ? b.Min.Y + 1 : b.Max.Y, (i & 4) == 0 ? b.Min.Z : b.Max.Z), half * 1.06f, out d) && d < far * 0.85f;
            if (any) clutter += whole ? 0.12f : 0.25f;
        }
        if (behind != null)
        {
            // the thing they stand in front of has to be in it
            if (!InFrame(at, behind.At + Vector3.Up * Mathf.Min(behind.Height * 0.4f, 3), half, out _)) return null;
            depth = 1;
        }
        float score = 0.28f * seen / 5 + 0.26f * light + 0.2f * folk + 0.14f * angle + 0.12f * Mathf.Min(depth, 1) - Mathf.Min(clutter, 0.35f);
        return new Framing(p, score, people, null);
    }

    /// <summary>Is this box the sitter's own?</summary>
    bool Of(Box b, int own) => b.Id == own || own == AnyBox && Mathf.Abs((b.Min.X + b.Max.X) / 2 - _near.X) < _reach && Mathf.Abs((b.Min.Z + b.Max.Z) / 2 - _near.Z) < _reach;

    float Ground(double x, double y) => _land == null ? 0 : (float)_land.HeightAt(x, y);

    static float Bell(float x, float best, float wide) { float d = (x - best) / wide; return Mathf.Exp(-d * d); }

    bool InFrame(Transform3D at, Vector3 q, float half, out float depth)
    {
        var v = q - at.Origin;
        depth = -v.Dot(at.Basis.Z);
        return depth > 0.1f && Mathf.Abs(v.Dot(at.Basis.Y)) < depth * half * FrameIn && Mathf.Abs(v.Dot(at.Basis.X)) < depth * half * _aspect * FrameIn;
    }

    /// <summary>Nothing between the eye and the point: no building (but not: own), no rise of the ground.</summary>
    bool Clear(Vector3 eye, Vector3 q, int own)
    {
        var way = q - eye;
        foreach (var b in _boxes)
        {
            if (Of(b, own)) continue;
            float t0 = 0, t1 = 0.985f;
            for (int a = 0; a < 3 && t0 <= t1; a++)
            {
                if (Mathf.Abs(way[a]) < 1e-6f) { if (eye[a] < b.Min[a] || eye[a] > b.Max[a]) t0 = 2; continue; }
                float u = (b.Min[a] - eye[a]) / way[a], v = (b.Max[a] - eye[a]) / way[a];
                t0 = Mathf.Max(t0, Mathf.Min(u, v)); t1 = Mathf.Min(t1, Mathf.Max(u, v));
            }
            if (t0 <= t1) return false;
        }
        for (float f = 0.1f; f < 0.95f; f += 0.12f)
        {
            var g = eye + way * f;
            if (g.Y < Ground(g.X, -g.Z) + 0.05f) return false;
        }
        return true;
    }
}
