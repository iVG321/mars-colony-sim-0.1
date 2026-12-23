using System.IO;

namespace MarsColony.View;

/// <summary>--clips DIR: every clip of data/motions.json on both figures, at six moments each, as pictures; then the game closes. For looking at
/// a clip or a tool without waiting for somebody to do it.</summary>
public sealed partial class ClipSheet : Node3D
{
    const int Moments = 6, PerSheet = 8;
    readonly string _dir;
    readonly Clip[] _clips = Motions.Book.Clips.Values.ToArray();
    readonly MultiMesh[] _mm = new MultiMesh[2];
    int _sheet, _wait;

    public ClipSheet(string dir) => _dir = dir;

    public override void _Ready()
    {
        Directory.CreateDirectory(_dir);
        foreach (var c in _clips.Where(c => c.Walk)) GD.Print($"a step of {c.Name}: {c.StepM[0]:0.00} m in a suit, {c.StepM[1]:0.00} m indoors");
        AddChild(new WorldEnvironment { Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color(0.42f, 0.38f, 0.35f), AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.6f } });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 40, 0), LightEnergy = 1.4f, ShadowEnabled = true });
        AddChild(new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 9.6f, Position = new Vector3(0, 10, 16), RotationDegrees = new Vector3(-12, 0, 0), Far = 80, Current = true });
        for (int k = 0; k < 2; k++)
        {
            _mm[k] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = Models.Models.CrewFigure(k == 0, true), InstanceCount = Moments * PerSheet };
            AddChild(new MultiMeshInstance3D { Multimesh = _mm[k], MaterialOverride = CrewLayer.Figure(k == 0, true) });
        }
        Lay();
    }

    // a clip a row: suits on the left half, overalls on the right, turned a little so the arms can be seen
    void Lay()
    {
        for (int n = 0; n < PerSheet; n++)
            for (int m = 0; m < Moments; m++)
                for (int k = 0; k < 2; k++)
                {
                    int at = n * Moments + m, which = _sheet * PerSheet + n;
                    bool there = which < _clips.Length;
                    var clip = _clips[Math.Min(which, _clips.Length - 1)];
                    var place = new Vector3((k == 0 ? -7.6f : 0.8f) + m * 1.35f, 10.25f - n * 1.18f, 0);
                    _mm[k].SetInstanceTransform(at, new Transform3D(new Basis(Vector3.Up, 0.75f).Scaled(there ? Vector3.One * 0.62f : Vector3.Zero), place));
                    _mm[k].SetInstanceColor(at, CrewLayer.Colours(at, k == 0) with { A = 1 + (int)clip.Tool });
                    _mm[k].SetInstanceCustomData(at, CrewLayer.InClip(clip, clip.LongS * m / (Moments - (clip.Once ? 1 : 0)), at * 0.618f % 1));
                }
        _wait = 6;
    }

    public override void _Process(double delta)
    {
        if (--_wait > 0) return;
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_dir, $"clips{_sheet}.png"));
        GD.Print($"clips{_sheet}: {string.Join(", ", _clips.Skip(_sheet * PerSheet).Take(PerSheet).Select(c => c.Name))}");
        if (++_sheet * PerSheet >= _clips.Length) { GetTree().Quit(); SetProcess(false); return; }
        Lay();
    }
}
