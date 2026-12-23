using System.IO;
using System.Threading.Tasks;
using MarsColony.Data;

namespace MarsColony.View;

/// <summary>
/// HALE-9's camera: a second eye on the same world, drawn once when it is asked to and never otherwise. The picture comes back from the
/// graphics card a few frames later, and a pool thread shrinks it, looks whether it is any good and writes it out, so the game never waits.
/// </summary>
public sealed partial class PhotoEye : Node
{
    readonly SubViewport _view;
    readonly CameraAttributesPractical _lens = new();
    readonly AlbumRules _rules;
    public Camera3D Camera { get; }
    /// <summary>A picture is on its way.</summary>
    public bool Busy { get; private set; }
    /// <summary>The window is not being drawn at all (--album-check): leave it so.</summary>
    public bool WindowOff { get; init; }

    public PhotoEye(AlbumRules rules, double sharp)
    {
        _rules = rules;
        _view = new SubViewport { Size = new Vector2I((int)(rules.Width * sharp), (int)(rules.Height * sharp)), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, GuiDisableInput = true };
        Camera = new Camera3D { Near = 0.1f, Far = 9000f, Attributes = _lens };
        _view.AddChild(Camera);
        AddChild(_view);
    }

    public override void _Ready()
    {
        // drawn the way the window is, so the card has no new shaders to build at the moment of the picture
        var win = GetTree().Root;
        _view.Msaa3D = win.Msaa3D; _view.ScreenSpaceAA = win.ScreenSpaceAA; _view.UseDebanding = win.UseDebanding;
        RenderingServer.ViewportSetParentViewport(_view.GetViewportRid(), default);   // on its own: a child of the window is not drawn while the window is not
    }

    /// <summary>Where the camera stands for a pose.</summary>
    public static Transform3D At(CamPose p)
    {
        var basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(-p.PitchDeg), Mathf.DegToRad(p.YawDeg), 0));
        return new Transform3D(basis, p.Focus + basis.Z * p.Distance);
    }

    public void Aim(CamPose p, float blur)
    {
        Camera.Fov = p.FovDeg;
        Camera.GlobalTransform = At(p);
        Camera.ForceUpdateTransform();   // drawn in this very frame
        _lens.DofBlurFarEnabled = blur > 0;
        _lens.DofBlurFarDistance = p.Distance * 1.7f;
        _lens.DofBlurFarTransition = p.Distance * 2;
        _lens.DofBlurAmount = Mathf.Max(blur, 0.01f);
    }

    /// <summary>Draws what the camera sees, now, and nothing else.</summary>
    public void Warm()
    {
        var root = GetTree().Root.GetViewportRid();
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        RenderingServer.ViewportSetActive(root, false);
        RenderingServer.ForceDraw(swapBuffers: false);
        RenderingServer.ViewportSetActive(root, !WindowOff);
        _view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
    }

    /// <summary>Takes it now. done: on a pool thread, null when the print is no good (and why).</summary>
    public void Take(string file, Action<string?> done)
    {
        Busy = true;
        Warm();
        int w = _view.Size.X, h = _view.Size.Y;
        void Develop(Image img) => Task.Run(() =>
        {
            string? wrong;
            try { wrong = Print(img, file); }
            catch (Exception e) { wrong = "not written: " + e.Message; }
            Callable.From(() => { Busy = false; done(wrong); }).CallDeferred();
        });
        var rd = RenderingServer.GetRenderingDevice();
        var tex = rd != null ? RenderingServer.TextureGetRdTexture(_view.GetTexture().GetRid()) : default;
        if (rd != null && tex.IsValid && rd.TextureGetFormat(tex).Format == RenderingDevice.DataFormat.R8G8B8A8Unorm
            && rd.TextureGetDataAsync(tex, 0, Callable.From((byte[] data) => Develop(Image.CreateFromData(w, h, false, Image.Format.Rgba8, data)))) == Error.Ok) return;
        Develop(_view.GetTexture().GetImage());   // an older card's way: it waits for the picture
    }

    /// <summary>The print from what the camera saw: shrunk, its corners a little darker. Null when it is good and written, else what is wrong with it.</summary>
    string? Print(Image img, string file)
    {
        img.Convert(Image.Format.Rgb8);
        if (img.GetWidth() != _rules.Width) img.Resize(_rules.Width, _rules.Height, Image.Interpolation.Lanczos);
        var px = img.GetData();
        int w = img.GetWidth(), h = img.GetHeight();
        double sum = 0, sq = 0; int n = 0;
        for (int y = h / 40; y < h; y += h / 40)
            for (int x = w / 60; x < w; x += w / 60)
            {
                int o = (y * w + x) * 3;
                double l = (0.299 * px[o] + 0.587 * px[o + 1] + 0.114 * px[o + 2]) / 255;
                sum += l; sq += l * l; n++;
            }
        double mean = sum / n, spread = Math.Sqrt(Math.Max(0, sq / n - mean * mean));
        if (mean < _rules.DarkMean) return $"too dark ({mean:0.00})";
        if (mean > _rules.BrightMean) return $"too bright ({mean:0.00})";
        if (spread < _rules.LeastContrast) return $"nothing to see ({spread:0.000})";
        if (Hole(px, w, h)) return "a glint the card could not count";
        for (int y = 0; y < h; y++)
        {
            float v = (2f * y / h - 1) * (2f * y / h - 1);
            for (int x = 0; x < w; x++)
            {
                float u = 2f * x / w - 1, far = Math.Max(0, (u * u + v) * 0.5f - 0.35f);
                int keep = (int)(256 * (1 - 0.42f * far)), o = (y * w + x) * 3;
                px[o] = (byte)(px[o] * keep >> 8); px[o + 1] = (byte)(px[o + 1] * keep >> 8); px[o + 2] = (byte)(px[o + 2] * keep >> 8);
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        return Image.CreateFromData(w, h, false, Image.Format.Rgb8, px).SaveJpg(file, (float)_rules.Jpg) is var err && err == Error.Ok ? null : "not written: " + err;
    }

    /// <summary>A pixel the card made no number of (a mirror glint far off) comes out as a jet black dot in a white glow. Nothing on Mars looks like that.</summary>
    static bool Hole(byte[] px, int w, int h)
    {
        for (int y = 0; y < h; y += 2)
            for (int x = GlowPx; x < w - GlowPx; x += 2)
                if (Lit(x, y) == 0 && Lit(x + 1, y) == 0 && (Lit(x - GlowPx, y) > 650 || Lit(x + GlowPx, y) > 650)) return true;
        return false;

        int Lit(int x, int y) { int o = (y * w + x) * 3; return px[o] + px[o + 1] + px[o + 2]; }
    }
    const int GlowPx = 9;
}
