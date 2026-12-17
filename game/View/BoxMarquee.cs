namespace MarsColony.View;

/// <summary>The box a left drag draws over the world to pick colonists.</summary>
public sealed partial class BoxMarquee : Control
{
    Rect2 _r;

    public BoxMarquee() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    public void Show(Vector2 a, Vector2 b)
    {
        _r = new Rect2(a, Vector2.Zero).Expand(b);
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(_r, new Color(0.3f, 0.95f, 0.85f, 0.08f));
        DrawRect(_r, new Color(0.3f, 0.95f, 0.85f, 0.85f), false, 1.5f);
    }
}
