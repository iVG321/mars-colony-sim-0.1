namespace MarsColony.View;

/// <summary>The box a left drag draws over the world to pick colonists.</summary>
public sealed partial class BoxMarquee : Control
{
    static readonly Color Pick = new(0.3f, 0.95f, 0.85f), Away = new(1f, 0.38f, 0.28f);
    Rect2 _r; Color _ink = Pick;

    public BoxMarquee() { MouseFilter = MouseFilterEnum.Ignore; Visible = false; }

    /// <summary>Away: what is in it goes (Cancel sites).</summary>
    public void Show(Vector2 a, Vector2 b, bool away = false)
    {
        _r = new Rect2(a, Vector2.Zero).Expand(b);
        _ink = away ? Away : Pick;
        Visible = true;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(_r, _ink with { A = 0.08f });
        DrawRect(_r, _ink with { A = 0.85f }, false, 1.5f);
    }
}
