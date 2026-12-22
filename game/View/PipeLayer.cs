using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>The buried water pipes: a low bank of turned soil from each standing pump house to the base, with a marker post now and then.
/// Made again only when a pump house comes or goes.</summary>
public sealed partial class PipeLayer : Node3D
{
    string _shown = "";
    readonly MultiMeshInstance3D _bank = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, _posts = new();
    const float StepM = 6f, PostEveryM = 48f;

    public override void _Ready() { AddChild(_bank); AddChild(_posts); }

    public void Apply(ColonySnapshot s)
    {
        var ends = s.Buildings.Where(b => b.PipeKm > 0 && b.Work == null).ToList();
        string key = string.Join(";", ends.Select(b => b.Id));
        if (key == _shown) return;
        _shown = key;
        var bank = new List<Transform3D>(); var posts = new List<Transform3D>();
        foreach (var b in ends)
        {
            double dx = b.PipeX - b.X, dy = b.PipeY - b.Y, len = Math.Sqrt(dx * dx + dy * dy);
            // it ends at the first building of the base it meets
            double stop = len;
            foreach (var o in s.Buildings.Where(o => !o.OwnGrid && o.Work == null))
                for (double t = len * 0.5; t < stop; t += 2)
                    if (Math.Abs(b.X + dx * t / len - o.X) < o.HalfX + 0.5 && Math.Abs(b.Y + dy * t / len - o.Y) < o.HalfY + 0.5) { stop = t; break; }
            float yaw = (float)Math.Atan2(dy, dx);
            for (double t = 2.5; t < stop; t += StepM)
            {
                double x0 = b.X + dx * t / len, y0 = b.Y + dy * t / len, x1 = b.X + dx * Math.Min(stop, t + StepM) / len, y1 = b.Y + dy * Math.Min(stop, t + StepM) / len;
                float g0 = OnLand.At(x0, y0), g1 = OnLand.At(x1, y1);
                var basis = new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, Mathf.Atan2(g1 - g0, StepM));
                bank.Add(new Transform3D(basis, new Vector3((float)(x0 + x1) / 2, (g0 + g1) / 2 + 0.02f, -(float)(y0 + y1) / 2)));
                if ((int)(t / PostEveryM) != (int)((t - StepM) / PostEveryM)) posts.Add(new Transform3D(Basis.Identity, new Vector3((float)x0, g0 + 0.6f, -(float)y0)));
            }
        }
        Fill(_bank, bank, new PrismMesh { Size = new Vector3(0.9f, 0.3f, StepM * 1.05f) }, new Color(0.40f, 0.20f, 0.12f), bank: true);
        Fill(_posts, posts, new BoxMesh { Size = new Vector3(0.1f, 1.2f, 0.1f) }, new Color(0.26f, 0.52f, 0.86f), bank: false);
    }

    static void Fill(MultiMeshInstance3D to, List<Transform3D> at, Mesh mesh, Color c, bool bank)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = at.Count };
        for (int k = 0; k < at.Count; k++) mm.SetInstanceTransform(k, bank ? at[k] * new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(0, 0.12f, 0)) : at[k]);
        to.Multimesh = mm;
        to.MaterialOverride = new StandardMaterial3D { AlbedoColor = c, Roughness = 1f };
    }
}
