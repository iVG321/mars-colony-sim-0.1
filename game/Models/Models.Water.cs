using Godot;

namespace MarsColony.View.Models;

/// <summary>The water chain's looks (m1-ice, 12-19): ice drill, ice melter, water recycler box, water tank farm. Clean placeholders on the kit
/// parts, after the old game's water pass (reference/old-view/Models.Water.cs: the drill's reel, mast and ice bin, the melter's hopper and melt
/// tank, the recovery box, the bermed tank row), rebuilt small in the 0.1 style so they bake once per kind like the industry chain.</summary>
public static partial class Models
{
    static readonly Color WaterIce = new(0.84f, 0.91f, 0.97f), WaterBlue = new(0.26f, 0.52f, 0.86f), WaterReel = new(0.88f, 0.52f, 0.14f),
        WaterTubing = new(0.26f, 0.27f, 0.29f), WaterSpoil = new(0.46f, 0.36f, 0.30f), WaterBerm = new(0.55f, 0.37f, 0.26f),
        WaterHeat = new(1.0f, 0.42f, 0.10f), WaterGauge = new(0.35f, 0.70f, 1.0f);
}
