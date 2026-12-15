namespace MarsColony.Game.View;

/// Debug sheet ("--glyph-sheet", with "--shots"): every glyph at both sizes on regolith and on the dark UI, to compare with the mock-up.
public partial class GlyphSheet : CanvasLayer
{
    public override void _Ready()
    {
        Layer = 100;
        var bands = new HBoxContainer();
        bands.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        bands.AddThemeConstantOverride(Names.Of("separation"), 0);
        bands.AddChild(Band(new Color(0.70f, 0.35f, 0.17f)));
        bands.AddChild(Band(new Color(0.086f, 0.10f, 0.13f)));
        AddChild(bands);
    }

    private static Control Band(Color background)
    {
        var band = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        band.AddThemeStyleboxOverride(Names.Of("panel"), new StyleBoxFlat { BgColor = background });
        var grid = new GridContainer { Columns = GlyphTable.Severities.Count * 2 };
        grid.AddThemeConstantOverride(Names.Of("h_separation"), 22);
        grid.AddThemeConstantOverride(Names.Of("v_separation"), 22);
        foreach (var p in GlyphTable.Pictograms)
            foreach (var s in GlyphTable.Severities)
                foreach (int px in new[] { GlyphTable.SmallPx, GlyphTable.LargePx })
                    grid.AddChild(new TextureRect { Texture = Glyphs.Texture(GlyphTable.Spec(p, s, GlyphPlace.Hud), px), StretchMode = TextureRect.StretchModeEnum.KeepCentered, CustomMinimumSize = new Vector2(52, 52) });
        var margin = new MarginContainer();
        foreach (var side in new[] { "margin_left", "margin_top" }) margin.AddThemeConstantOverride(Names.Of(side), 40);
        margin.AddChild(grid);
        band.AddChild(margin);
        return band;
    }
}
