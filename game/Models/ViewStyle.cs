namespace MarsColony.View.Models;

/// How the minimal view draws things (M1 Spec 4) [proposal; tune freely].

/// What a panel is for, which sets its accent: normal, a why card, a warning strip or an alarm.
public enum PanelRole { Normal, Card, Warning, Alarm, Help, Dev }

public static class ViewStyle
{


    public static Color ColourOf(double[] rgb, float lighten)
    {
        var c = new Color((float)rgb[0], (float)rgb[1], (float)rgb[2]);
        return lighten == 0 ? c : c.Lightened(lighten);
    }

    // Model colours (V1 Spec 2) [proposal; tune freely].
    public static readonly (Color Shell, Color Band, Color Dark, Color Window, Color Junction) Habitat =
        (new(0.76f, 0.74f, 0.69f), new(0.70f, 0.36f, 0.16f), new(0.22f, 0.23f, 0.26f), new(0.07f, 0.10f, 0.15f), new(0.50f, 0.51f, 0.54f));
    public static readonly (Color Panel, Color Frame, Color Line, Color Post) Solar =
        (new(0.05f, 0.11f, 0.33f), new(0.78f, 0.79f, 0.80f), new(0.24f, 0.28f, 0.38f), new(0.72f, 0.73f, 0.74f));   // world graphics 3: near-black navy cells on glass, fine silver lines (were a light blue and lavender)
    public static readonly (Color Frame, Color Mattress, Color Blanket, Color Pillow, Color Table, Color Chair, Color Desk, Color Screen, Color Tray, Color Plant) Inside =
        (new(0.45f, 0.47f, 0.50f), new(0.52f, 0.60f, 0.70f), new(0.80f, 0.45f, 0.25f), new(0.93f, 0.93f, 0.90f), new(0.86f, 0.84f, 0.78f),
         new(0.20f, 0.52f, 0.55f), new(0.60f, 0.62f, 0.64f), new(0.55f, 0.90f, 1.00f), new(0.85f, 0.85f, 0.88f), new(0.30f, 0.62f, 0.25f));

    /// <summary>The colonists' own colours, one each by who they are: the bands and pack lid of the suit outside, the coverall inside.</summary>
    public static readonly Color[] SuitBand = [new(0.95f, 0.42f, 0.10f), new(0.10f, 0.50f, 0.72f), new(0.93f, 0.72f, 0.12f), new(0.20f, 0.58f, 0.36f), new(0.80f, 0.16f, 0.16f), new(0.46f, 0.32f, 0.70f), new(0.10f, 0.62f, 0.62f), new(0.86f, 0.40f, 0.58f)];
    // the blankets, the beds' own colours (Models.Furniture.cs MadeBed), and the shower's curtain (View/CoverLayer.cs)
    public static readonly Color[] Blanket = [new(0.62f, 0.30f, 0.14f), new(0.16f, 0.30f, 0.38f), new(0.30f, 0.36f, 0.24f), new(0.42f, 0.40f, 0.38f)];
    public static readonly Color ShowerCurtain = new(0.84f, 0.85f, 0.82f);
    // the picture on a colonist's card (View/Portraits.cs): the wall behind them, and the lamps
    public static readonly Color PortraitWall = new(0.19f, 0.23f, 0.26f), PortraitKey = new(1.0f, 0.90f, 0.78f), PortraitFill = new(0.62f, 0.72f, 0.85f), PortraitRim = new(1.0f, 0.72f, 0.48f);
    public static readonly Color[] Coverall = [new(0.70f, 0.38f, 0.20f), new(0.22f, 0.36f, 0.52f), new(0.66f, 0.56f, 0.30f), new(0.30f, 0.46f, 0.36f), new(0.56f, 0.26f, 0.24f), new(0.40f, 0.36f, 0.52f), new(0.24f, 0.46f, 0.50f), new(0.52f, 0.54f, 0.56f)];
    /// <summary>The helmet lamps' and a rover's headlights' light on the ground at night.</summary>
    public static readonly Color EngineGlow = new(1f, 0.80f, 0.62f);
    public static readonly Color DustPuff = new(0.56f, 0.32f, 0.19f), VapourPuff = new(0.93f, 0.92f, 0.92f), WeldSpark = new(1f, 0.78f, 0.45f);
    public static readonly Color LampPool = new(1f, 0.90f, 0.74f);
    public static readonly Color[] Skin = [new(0.86f, 0.66f, 0.53f), new(0.58f, 0.39f, 0.28f), new(0.93f, 0.75f, 0.63f), new(0.38f, 0.25f, 0.18f), new(0.76f, 0.55f, 0.40f), new(0.47f, 0.31f, 0.22f)];
    public static readonly Color[] Hair = [new(0.13f, 0.10f, 0.09f), new(0.30f, 0.19f, 0.12f), new(0.08f, 0.07f, 0.07f), new(0.52f, 0.36f, 0.20f), new(0.32f, 0.14f, 0.08f), new(0.50f, 0.48f, 0.46f)];

    public const float InteriorAcrossM = 150f;   // was 60 m (review 2026-11-16)

    public static readonly Color CabinLight = new(1f, 0.86f, 0.66f);
    public const float CabinLightEnergy = 1.0f, CabinLightRangeM = 7f, CabinLightAttenuation = 2.2f;   // night lighting pass: was 1.6 with a soft tail that lit the ground round every open room at night

    public static readonly (Color Shell, Color Band, Color Dark, Color Window, Color Suit, Color Inside) Workshop =
        (new(0.84f, 0.85f, 0.86f), new(0.25f, 0.46f, 0.62f), new(0.22f, 0.23f, 0.26f), new(0.07f, 0.10f, 0.15f), new(0.93f, 0.93f, 0.90f), new(0.45f, 0.40f, 0.34f));
    public static readonly (Color Skid, Color Machine, Color Vessel, Color Tank, Color Methane, Color Oxygen, Color Water, Color Radiator, Color Dark) Sabatier =
        (new(0.74f, 0.70f, 0.64f), new(0.52f, 0.53f, 0.55f), new(0.70f, 0.71f, 0.74f), new(0.82f, 0.82f, 0.80f),
         new(0.90f, 0.50f, 0.16f), new(0.95f, 0.95f, 0.93f), new(0.55f, 0.56f, 0.58f), new(0.30f, 0.30f, 0.31f), new(0.20f, 0.20f, 0.22f));
    public static readonly (Color Base, Color Pale, Color Skid, Color Dark, Color Steel, Color Water, Color DirtyWater, Color Glass, Color White, Color Brick, Color Cabinet) Kit =
        (new(0.66f, 0.66f, 0.68f), new(0.86f, 0.86f, 0.84f), new(0.46f, 0.46f, 0.47f), new(0.20f, 0.20f, 0.22f), new(0.55f, 0.57f, 0.60f),
         new(0.32f, 0.58f, 0.88f), new(0.24f, 0.30f, 0.36f), new(0.62f, 0.84f, 0.96f), new(0.95f, 0.95f, 0.93f), new(0.50f, 0.36f, 0.25f), new(0.40f, 0.47f, 0.56f));
    public const float CrewWallTint = 0.10f, CrewRoofTint = 0.0f;   // world graphics 3: white hulls (target art), the category in the strips and the stripe by each band (slice 2: 0.18, 0.12; was 0.4, 0.5 and 0.72)
    public static readonly Color HullWhite = new(0.93f, 0.92f, 0.89f);
    public static Color CrewWall(Color accent) => HullWhite.Lerp(accent, CrewWallTint);
    public static Color CrewRoof(Color accent) => HullWhite.Lerp(accent, CrewRoofTint);

    public static readonly Color KitGymMat = new(0.22f, 0.30f, 0.44f);
    public static readonly (Color Skid, Color Dark, Color Steel, Color Shell, Color Gold, Color GoldDark, Color Fin, Color Accent, Color Machine, Color Filter,
        Color OxygenBand, Color CoBand, Color BufferBand, Color ArgonBand, Color Radiator, Color Seam, Color Frost, Color Foil, Color Brick, Color Hazard,
        Color HotGlow, Color ColdGlow, Color[] Lamp) AirLook =
        (new(0.60f, 0.60f, 0.61f), new(0.18f, 0.18f, 0.20f), new(0.62f, 0.64f, 0.67f), new(0.91f, 0.91f, 0.88f), new(0.88f, 0.69f, 0.24f),
         new(0.62f, 0.46f, 0.14f), new(0.34f, 0.35f, 0.37f), new(0.20f, 0.66f, 0.68f), new(0.50f, 0.52f, 0.56f), new(0.80f, 0.80f, 0.76f),
         new(0.95f, 0.74f, 0.16f), new(0.80f, 0.16f, 0.12f), new(0.25f, 0.62f, 0.66f), new(0.42f, 0.44f, 0.48f), new(0.94f, 0.94f, 0.92f),
         new(0.70f, 0.71f, 0.72f), new(0.90f, 0.94f, 0.97f), new(0.80f, 0.81f, 0.83f), new(0.62f, 0.27f, 0.18f), new(0.95f, 0.75f, 0.12f),
         new(1.0f, 0.48f, 0.10f), new(0.55f, 0.90f, 1.0f),
         [new(1.0f, 0.62f, 0.12f), new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f)]);
    public static readonly (Color Hull, Color Accent, Color Wheel, Color Tank, Color Pad, Color Post, Color Light) Rover =
        (new(0.88f, 0.87f, 0.83f), new(0.93f, 0.52f, 0.16f), new(0.14f, 0.14f, 0.16f), new(0.35f, 0.60f, 0.85f),
         new(0.42f, 0.41f, 0.40f), new(0.70f, 0.71f, 0.72f), new(0.35f, 0.90f, 0.45f));
    public static readonly (Color Glacier, Color Soil, Color Empty, Color Hint, Color HintSurveyed) Deposit =
        (new(0.70f, 0.88f, 1.00f, 0.55f), new(0.55f, 0.66f, 0.78f, 0.45f), new(0.45f, 0.45f, 0.45f, 0.35f),
         new(0.55f, 0.80f, 1.00f, 0.35f), new(0.55f, 0.60f, 0.65f, 0.15f));

    /// Ice mine (2026-12-08): a rich ice sheet's disc, and an ice pipeline (laid, planned, frozen). [proposal; tune freely]
    public static readonly (Color Sheet, Color PipeLaid, Color PipePlan, Color PipeFrozen) IceMine =
        (new(0.86f, 0.95f, 1.00f, 0.50f), new(0.30f, 0.62f, 0.95f), new(0.30f, 0.62f, 0.95f, 0.25f), new(0.95f, 0.30f, 0.25f));

    public static readonly (Color Salvage, Color Science, Color Done, Color Wreck, Color Rock) Site =
        (new(0.96f, 0.70f, 0.28f), new(0.45f, 0.72f, 1.00f), new(0.55f, 0.55f, 0.55f), new(0.62f, 0.62f, 0.66f), new(0.22f, 0.20f, 0.20f));

    // Camera (V2 Spec 3) [levers; tune freely]: perspective with a narrow vertical field of view; the zoom is the
    // ground the view spans across at the focus.
    public const float CameraFovDeg = 25f;
    public const float CameraDefaultAcrossM = 200f, CameraMinAcrossM = 15f, CameraMaxAcrossM = 3000f, CameraZoomStep = 1.15f;
    public const float CameraMinTiltDeg = 4f, CameraTiltStepDeg = 3f, CameraPanScreensPerS = 0.8f;
    public const bool CameraEdgePan = false;
    public const float IconAcrossM = 800f;
    public const float IconPx = 22f, IconPickPx = 14f, IconLabelPx = 16f;

    public const float BodyMarginPx = 6f, BodyPickMinWPx = 24f, BodyPickMinHPx = 40f, ColonistDotPx = 27f;

    public const float LanderFadeAlpha = 0.25f;

    public const ulong PebbleSeed = 0x9E3779B97F4A7C15;
    public static readonly Color StoneSide = new(0.64f, 0.58f, 0.57f);   // times the stone's colour: its sides, where no dust lies

    public static readonly Color IcyGroundRim = new(0.62f, 0.80f, 0.95f); // the edge of a field, shown while placing what must stand on one
    public static readonly Color Ground = new(0.54f, 0.34f, 0.23f); // Mars ochre, from the sketches (look pass: a touch less saturated, towards butterscotch)

    // Terrain (V2 Spec 5) [proposal; tune freely]: 250 m chunks with three levels of detail (quads a side: 2 m,
    // about 8 m and about 31 m spacing), switched by camera distance; boulders fade out beyond their range.
    public const float TerrainChunkM = 250f;
    public static readonly int[] TerrainLodCells = [125, 64, 32, 16];   // squares of 2, 4, 8 and 16 m. A triangle should cover a dozen pixels or more: the card shades small ones several times over (docs/journal/ground-every-zoom.md)
    public static readonly float[] TerrainLodRangeM = [450f, 1400f, 3000f];   // how far off each hands over to the next (metres from the camera, in the game's own lens)
    public static readonly int[] TerrainPadCells = [250, 128];     // near and middle level of a chunk with levelled ground on it: 1 m and 2 m, so a pad's edges and banks hold (the middle one a whole number of squares to a pixel of GroundSheets' land)
    public static readonly Color TerrainLevelled = new(0.47f, 0.31f, 0.22f);    // ground cut and filled: darker fines from under the bright dust
    public const float TerrainPadRangeM = 170f;   // the metre squares only close by, then 2 m as anywhere else
    public const float BoulderRangeM = 1400f, RubbleM = 0.9f, BigRockM = 2.4f;
    public const float TerrainBoxHalfHeightM = 80f;
    public const float TerrainSkirtM = 400f;
    public const float TerrainRingM = 4 * TerrainSkirtM;
    public const float TerrainFarM = 8 * TerrainRingM;   // the plain goes on to here, so a low view meets a horizon, not the end of the world
    public const float TerrainSkirtFade = 0.35f;
    public const float TerrainRingCellM = 100f;
    public static readonly Color TerrainCraterFloor = new(0.40f, 0.22f, 0.14f); // darker dust in crater floors
    public static readonly Color TerrainRim = new(0.68f, 0.43f, 0.29f);         // lighter, fresher rims
    public static readonly Color TerrainRock = new(0.42f, 0.36f, 0.32f);        // greyer rock on ridges and steep slopes
    public static readonly Color TerrainDune = new(0.34f, 0.24f, 0.19f);        // dark basaltic sand
    public static readonly Color TerrainCrack = new(0.24f, 0.13f, 0.08f);       // polygon cracks
    // shader pass 2, the morning frost (a look only): Viking Lander 2 photographed thin water frost on Utopia Planitia on winter mornings
    // (NASA, "Frost on Utopia Planitia"); ExoMars TGO's CaSSIS sees it for a few hours round sunrise in the coldest seasons, fringing polygon
    // troughs (Valantinas et al. 2024, Nature Geoscience). It starts below 185 K outside air, between the site's summer low (191 K, no frost at
    // VL2) and its winter low (160 K), and is fullest at 170 K (both assumptions); it lies in hollows, troughs, pole-facing slopes and rock shade
    public const float FrostStartK = 185f, FrostFullK = 170f;
    public static readonly Color TerrainFrost = new(0.86f, 0.86f, 0.9f);       // thin water frost: white with the faint blue of the ice
    // shader pass 2, a storm on the ground: dust streams over the plain at about the near-surface storm wind (Viking landers measured gusts of
    // 25-30 m/s in the 1977 storms; a look only, the streaks drift at a fraction of it so they read as motion at every zoom)
    public static readonly Vector2 StormWindMps = new(9f, 4f);
    public const float StormAloft = 3.2f;    // the big plumes seen from high up ride where it blows harder: some 30 m/s, as strong as Mars gets
    public const double StormPaceMost = 3;   // a storm blows faster with the game, up to this many times: more would flicker
    public static readonly Color Boulder = new(0.44f, 0.32f, 0.25f);
    // terrain slice 1 (2026-12-08), after HiRISE colour browse images: bright transverse ripples, ejecta a shade off the plain either way,
    // outcrop rock greyer and darker than the dust
    public static readonly Color TerrainRipple = new(0.72f, 0.52f, 0.36f);
    public static readonly Color TerrainEjectaLight = new(0.66f, 0.46f, 0.33f);
    public static readonly Color TerrainEjectaDark = new(0.38f, 0.26f, 0.20f);
    public static readonly Color OutcropRock = new(0.40f, 0.30f, 0.25f);
    public const double GhostGroundMarginM = 6;   // the ghost shows the blocked ground this far round its footprint

    public static readonly Color GridEdge = new(0.95f, 0.75f, 0.50f);
    public static readonly Color GridLine = new(0.58f, 0.33f, 0.20f);
    public static readonly Color GridLineMajor = new(0.86f, 0.62f, 0.45f);
    public static readonly Color Structure = new(0.62f, 0.62f, 0.64f);

    /// The category accents the old swatches gave the start's kinds: life support teal, power amber.
    public static readonly Color LifeSupportTeal = new(0.2f, 0.66f, 0.68f), PowerAmber = new(0.96f, 0.72f, 0.16f), SolarBlue = new(0.12f, 0.2f, 0.48f);

    public static readonly Color Disabled = new(0.42f, 0.42f, 0.42f);
    public static readonly Color ShedAmber = new(1.00f, 0.65f, 0.05f);
    public static readonly Color TierGhost = new(0.70f, 0.85f, 1.00f, 0.85f);   // the next base tier's ghost outline (base start): a soft, planned look
    public static readonly Color CableColour = new(0.10f, 0.09f, 0.08f);   // a laid ground cable (handoff/cables)
    public static readonly Color CableGood = new(0.35f, 0.85f, 0.40f);     // the cable tool's line, where the sim would take it
    public static readonly Color CableBad = new(0.90f, 0.25f, 0.20f);      // ...and where it refuses
    public const float CableHeightM = 0.08f;
    public const float CableWidthM = 0.16f;
    public static readonly Color FailedRed = new(0.90f, 0.10f, 0.10f);

    public static readonly HashSet<string> AnnouncedKinds = ["storm"];
    public const double AnnouncementS = 14, AnnouncementFadeS = 2;
    public const float AnnouncementTopPx = 100 + ChipRowPx;

    public const int ChipRowPx = 30;

    public const double FailedPulseS = 1.6;

    public const double RotorTipSpeedRatio = 5.0, RotorMaxRadS = 9.0;

    // Sky and light (M3 Spec 3) [proposal; tune freely]: display choices, not physics.
    public const double FullDaylightWm2 = 450;
    public const float LowSunFraction = 0.5f, NightLightEnergy = 0.07f, DayLightEnergy = 2.7f;   // slice 2: a brighter night (was 0.16)   // world graphics: a stronger sun, warm for longer (was 0.35, 0.05, 0.8)
    public const double TwilightH = 0.35;
    public const float DuskBlend = 0.3f;
    public static readonly Color DaySun = new(1f, 0.88f, 0.72f);
    public static readonly Color LowSun = new(1f, 0.82f, 0.64f);
    // the middle of the day in clear air (Ivo, 12-23: "somehow mid day is washed out"): the day's pale haze lay over the dark ground like milk, so
    // there is less of it under a high sun, and the sun is a touch warmer. Dawn, dusk and dust storms do not use these
    public static readonly Color NoonSun = new(1f, 0.84f, 0.67f);
    public const float NoonHaze = 0.5f;
    public static readonly Color NightLight = new(0.38f, 0.48f, 0.80f);   // slice 2: a cooler, clearer blue (was 0.30, 0.40, 0.70)
    public const float MinLightElevationDeg = 6f, NightLightElevationDeg = 55f;
    public const float VisualSunFloorDeg = 14f, VisualSunShare = 0.5f, VisualSunMaxDeg = 38f;

    // Sky (V2 Spec 4) [proposal; tune freely]: butterscotch-pink at the horizon, deeper towards the zenith; dusky
    // brown when the sun is low, with a blue glow around it; ochre and murky in dust; dark at night.
    public static readonly Color DaySkyHorizon = new(0.84f, 0.64f, 0.50f);
    public static readonly Color DaySkyZenith = new(0.50f, 0.34f, 0.26f);
    public static readonly Color DuskSkyHorizon = new(0.46f, 0.32f, 0.26f);
    public static readonly Color DuskSkyZenith = new(0.17f, 0.13f, 0.14f);
    public static readonly Color StormSkyHorizon = new(0.74f, 0.47f, 0.28f);
    public static readonly Color StormSkyZenith = new(0.46f, 0.25f, 0.13f);
    public static readonly Color NightSkyHorizon = new(0.045f, 0.04f, 0.06f);
    public static readonly Color NightSkyZenith = new(0.008f, 0.01f, 0.028f);
    public static readonly Color SunsetGlow = new(0.42f, 0.62f, 0.92f);
    public static readonly Color SunDisc = new(1f, 0.97f, 0.92f);
    public const float SunDiscDeg = 0.35f;
    public const float SunDiscExtinction = 0.6f;

    // Moons (V2 Spec 4) [cosmetic; values from NASA's planetary fact sheets]: circular equatorial orbits.
    public const double MarsRadiusKm = 3389.5, MarsSiderealDayS = 88642.66;
    public const double PhobosOrbitKm = 9376, PhobosPeriodS = 27553.8, PhobosDiameterKm = 22.2, PhobosPhaseRad = 2.0;
    public const double DeimosOrbitKm = 23463, DeimosPeriodS = 109074, DeimosDiameterKm = 12.4, DeimosPhaseRad = 4.5;
    public const float MoonMinDeg = 0.035f;
    public static readonly Color MoonColour = new(0.80f, 0.74f, 0.68f);

    // Distance haze (V2 Spec 4) [proposal; tune freely]: exponential fog whose density is HazeAtFocus divided by the
    // camera's distance to the focus, so the base always sits behind the same optical depth of haze at any zoom:
    // 0.07 in clear air (7% haze on the base, about a third over the far map at the default zoom).
    public const float HazeAtFocusClear = 0.07f, HazeTauPower = 1.1f, HazeSkyAffectStorm = 0.85f;
    public const float ShadowOpacity = 0.9f, StormShadowFade = 0.85f;   // world graphics: was 0.68, then 0.86 (slice 1)
    // a dust storm by night (Ivo, 27 Dec 2026: the haze by day "really breaks the immersion when it clears up"): the same haze in a dim rust brown, by the
    // storm's depth, and halos round what shines. By day none of these count
    public static readonly Color NightStormHorizon = new(0.310f, 0.200f, 0.140f), NightStormZenith = new(0.140f, 0.085f, 0.060f);
    public static readonly Color NightStormFill = new(0.60f, 0.49f, 0.45f), NightStormLight = new(0.64f, 0.53f, 0.48f);
    public const float NightStormHaze = 2.6f;                             // times as thick as the same storm's by day: dim haze hides less
    public static readonly float[] NightStormGlowLevels = [0f, 0.4f, 0.8f, 1f, 1f, 0.7f, 0f];   // how the glow round what shines is shared out then, narrow to wide: no more of it than in clear air
    // a yard lamp's own halo, this many times as wide as the lamp's glow in clear air, and its strength; the share of a lamp's or a window's light a thick streak of blowing dust keeps.
    // Ivo, 28 Dec 2026: a lamp in a storm is never brighter than on a clear night, less what the dust takes
    public const float NightStormHalo = 7f, NightStormHaloBright = 0.10f, NightStormDustShade = 0.45f;
    // dusk and dawn (the sun's height, degrees): the sun's beam goes from the first to the second while the night light comes up from the third to the second;
    // then the night light's shadows come in over the last so many degrees
    public const float SunFadesDeg = 2f, SunGoneDeg = -7f, NightLightFromDeg = 0f, NightShadowsInDeg = 4f;
    public static readonly Color StormHaze = new(0.78f, 0.45f, 0.26f);
    public const float StormSunTint = 0.6f, StormAmbientTint = 0.8f;

    // Beauty pass phase 1 (view only) [proposal; tune freely]: the shadows are filled by the sky, which scatters blue, so the shade is a cool
    // blue-grey (the sun is orange); four shadow splits keep the contact shadows sharp at the base and let them fade with range; SSAO darkens
    // the joins under the pads and by the walls; a filmic tone map keeps the bright dust from clipping.
    public static readonly Color SkyFill = new(0.72f, 0.64f, 0.64f);   // world graphics: a touch cooler than the sun, so the shade reads against the warm light (was 0.78, 0.64, 0.55)
    // free pass 12-22: the grade (AgX tone map), the sun on the horizon, and the night's fill
    public const float Exposure = 1.0f, GradeContrast = 1.12f, GradeSaturation = 1.05f;
    public const float LastLightBeam = 0.44f, LastLightShade = 0.40f;   // the sun on the horizon: how much of the beam is left, and how far the sky's fill drops, so lit windows stand out before dark
    public static readonly Color EmberSun = new(1f, 0.76f, 0.58f), NightFill = new(0.42f, 0.52f, 0.82f);
    public static readonly Color DuskFill = new(0.36f, 0.48f, 0.86f);
    public const float NightAmbientEnergy = 0.09f, DayAmbientEnergy = 0.62f, DuskAmbientBoost = 0.30f;   // world graphics: deeper shade by day (was 0.12, 0.5, 0.25)
    public const float ShadowSplit1 = 0.08f, ShadowSplit2 = 0.2f, ShadowSplit3 = 0.45f;   // shares of the way from the nearest ground in the picture to where the shadows end
    public const float SsaoRadiusM = 1.8f, SsaoIntensity = 2.2f, TonemapWhite = 1.2f;
    public static readonly Vector2 SsaoFadeM = new(80f, 135f);   // how far out the corner shade fades (the zoom, in the free lens's metres)
    public const float ShadowLongestM = 1500f;
    // How far the shadows go: past the farthest ground in the picture by this much (land that falls away lies further), and with the horizon in the picture at most so many times as far
    // as the spot looked at. They fade over the last bit of that, off the screen. ShadowCloseBy: the ground the first maps share, in the zoom's metres; what lies past it gets the last map.
    public const float ShadowPastView = 1.1f, ShadowHorizonTimes = 10f, ShadowFadeFrom = 0.95f, ShadowCloseBy = 2.6f;
    public const float ShadowSplit2Far = 0.25f, ShadowSplit3Far = 0.9f;   // the second and third split with much ground past that
    public const float SunAngularDeg = 0.45f, ShadowBlur = 1.0f;   // slice 2: crisper, so the long shadows keep their shape (were 0.9 and 1.4)

    // Night lights (look pass) [proposal; tune freely]: lit windows glow warm after dusk, and a porch lamp over each room washes its roof and the
    // ground round it, so the base reads as a lit place in a dark landscape.
    public static readonly Color WindowGlow = new(1f, 0.78f, 0.5f);
    public const float WindowGlowEnergy = 2.2f;
    public static readonly Color KitWindowGlass = new(0.06f, 0.09f, 0.14f);
    public static readonly Color PorchLight = new(1f, 0.82f, 0.6f);
    public const float PorchLightEnergy = 1.1f, PorchLightHeightM = 3.5f, PorchLightReachM = 4f;   // night lighting pass: reach was 6 m, and at scale the pools ran together into one orange carpet
    // Night lighting pass (2026-12-08) [proposal; tune freely].
    public const float IdleLightShare = 0.35f, CabinDarkShare = 0.12f;
    public const float IdleRoomDim = 0.12f;
    public const float ZoneNightShade = 0.3f;
    public const double CdraHalfCycleS = 8640;
    public static readonly Color WorkLight = new(1f, 0.62f, 0.32f);
    public const float WorkLightEnergy = 0.24f, WorkLightReachM = 3f, WorkLightMinW = 100f;

    public const float AlarmNightBoost = 2f, AirTintNightGlow = 0.5f, HatchNightGlow = 0.6f;

    // Contact shadow (look pass) [proposal; tune freely]: a soft darkening of the ground under and just round each model, so it sits in the dust
    // rather than on it.
    public const float ContactShadowStrength = 0.42f, ContactShadowReachM = 1.4f;
    public static bool SsaoOn = true;
    public static bool ShadowsOff, BuildingsOff;   // debug --view-off shadows,buildings: the frame-time split (scale-1000-3 phase 3)

    // World graphics slice 1 (2026-12-04) [proposal; tune freely]: regolith ground textures and white hull panels (WorldLook).
    public static bool WorldTextures = true;
    public const float RegolithGain = 1.0f;
    // World graphics slice 3 (HullLook): the shared hull material.
    public static readonly Color HullDust = new(0.78f, 0.60f, 0.46f);
    public const float HullDustAmount = 0.28f, HullGrime = 0.16f, HullEnvDay = 1.0f, HullEnvNight = 0.06f;
    public static readonly Vector3 HullSeamM = new(2.4f, 1.3f, 1.9f);
    public static readonly Color HullBand = new(0.95f, 0.53f, 0.14f);
    /// The dark steel a hull's sheets are bolted to (the paintings' frames).
    public static readonly Color HullFrame = new(0.30f, 0.29f, 0.28f);
    public static readonly (Color Navy, Color Radiator, Color Regolith, Color Beacon, Color Flood, Color Ops) Command =
        (new(0.11f, 0.17f, 0.31f), new(0.90f, 0.91f, 0.90f), new(0.56f, 0.33f, 0.21f, HullLook.Soil), new(1.0f, 0.16f, 0.10f), new(1.0f, 0.93f, 0.78f), new(1.0f, 0.62f, 0.15f));
    public static readonly (Color Frame, Color Fabric, Color Strap, Color Paving, Color Porch, Color Print) Hab =
        (new(0.62f, 0.64f, 0.66f), new(0.93f, 0.90f, 0.82f), new(0.74f, 0.70f, 0.62f), new(0.58f, 0.37f, 0.25f, HullLook.Soil), new(1.0f, 0.80f, 0.52f), new(0.47f, 0.36f, 0.30f));
    public static readonly (Color Band, Color Hatch, Color Hazard, Color Grate, Color Suit, Color Visor, Color Exit, Color[] Light) Lock =
        (new(0.16f, 0.36f, 0.72f), new(0.74f, 0.75f, 0.76f), new(0.95f, 0.75f, 0.12f), new(0.38f, 0.35f, 0.32f), new(0.92f, 0.91f, 0.87f), new(0.78f, 0.58f, 0.18f), new(0.66f, 0.17f, 0.11f),
         [new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f), new(1.0f, 0.62f, 0.12f)]);
    public static readonly (Color Hull, Color Slat, Color Crane, Color MarsSteel, Color Crate, Color[] Bottles, Color Weld, Color[] Light) Shop =
        (new(0.67f, 0.66f, 0.63f), new(0.60f, 0.62f, 0.64f), new(0.96f, 0.72f, 0.10f), new(0.34f, 0.31f, 0.29f), new(0.86f, 0.85f, 0.80f),
         [new(0.20f, 0.52f, 0.30f), new(0.22f, 0.36f, 0.66f), new(0.62f, 0.63f, 0.64f)], new(0.72f, 0.90f, 1.0f),
         [new(0.25f, 1.0f, 0.35f), new(1.0f, 0.58f, 0.08f), new(1.0f, 0.16f, 0.12f)]);
    public static readonly (Color EarthCell, Color EarthBack, Color Alu, Color MarsCell, Color Sinter, Color Backing,
        Color MarsFrame, Color Box, Color Cable, Color Tray, Color Grate, Color Robot, Color Cabinet, Color Pad, Color[] Led) SolarLook =
        (new(0.04f, 0.08f, 0.26f), new(0.80f, 0.82f, 0.84f), new(0.80f, 0.81f, 0.83f), new(0.05f, 0.14f, 0.30f), new(0.55f, 0.37f, 0.26f),
         new(0.12f, 0.13f, 0.16f),
         new(0.30f, 0.28f, 0.27f), new(0.16f, 0.16f, 0.18f), new(0.10f, 0.10f, 0.11f), new(0.50f, 0.51f, 0.52f), new(0.62f, 0.63f, 0.64f),
         new(0.96f, 0.76f, 0.12f), new(0.84f, 0.84f, 0.81f), new(0.50f, 0.32f, 0.22f),
         [new(0.10f, 0.45f, 0.16f), new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f), new(1.0f, 0.62f, 0.12f)]);
    public static readonly (Color Shell, Color Seam, Color Fin, Color Unit, Color Hazard, Color HazardDark, Color HighVolt, Color Copper, Color Pad,
        Color Berm, Color Rack, Color Container, Color[] Bar, Color[] Dot) BatteryLook =
        (new(0.91f, 0.91f, 0.88f), new(0.66f, 0.67f, 0.68f), new(0.30f, 0.31f, 0.33f), new(0.56f, 0.57f, 0.59f), new(0.95f, 0.75f, 0.12f),
         new(0.10f, 0.10f, 0.11f), new(0.96f, 0.44f, 0.08f), new(0.80f, 0.47f, 0.25f), new(0.50f, 0.42f, 0.36f), new(0.56f, 0.39f, 0.28f, HullLook.Soil),
         new(0.20f, 0.22f, 0.26f), new(0.86f, 0.86f, 0.83f),
         [new(0.07f, 0.08f, 0.09f), new(1.0f, 0.16f, 0.12f), new(1.0f, 0.62f, 0.12f), new(0.25f, 1.0f, 0.35f)],
         [new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f)]);
    public static readonly (Color Pad, Color Truss, Color TrussDark, Color Shield, Color Core, Color Foil, Color Box, Color Radiator, Color Panel,
        Color Coolant, Color Berm, Color Hazard, Color HazardDark, Color HighVolt, Color[] Lamp) ReactorLook =
        (new(0.50f, 0.42f, 0.36f), new(0.66f, 0.68f, 0.70f), new(0.22f, 0.23f, 0.25f), new(0.30f, 0.31f, 0.33f), new(0.78f, 0.79f, 0.80f),
         new(0.86f, 0.68f, 0.30f), new(0.90f, 0.90f, 0.87f), new(0.94f, 0.94f, 0.92f), new(0.24f, 0.25f, 0.27f), new(0.80f, 0.81f, 0.82f),
         new(0.56f, 0.39f, 0.28f, HullLook.Soil), new(0.95f, 0.75f, 0.12f), new(0.10f, 0.10f, 0.11f), new(0.96f, 0.44f, 0.08f),
         [new(1.0f, 0.62f, 0.12f), new(0.55f, 0.85f, 1.0f), new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f), new(0.08f, 0.08f, 0.09f)]);
    public static readonly float[] SolarDustSteps = [0.96f, 0.88f, 0.75f];
    public static readonly float[] SolarDustTint = [0f, 0.12f, 0.24f, 0.4f];
    public static readonly Color SolarDust = new(0.62f, 0.44f, 0.31f);
    public const float GroundShadeMin = 0.62f, GroundShadeM = 1.6f;
    public static readonly Color CutEdge = new(0.20f, 0.20f, 0.21f, HullLook.Matte);
    public static readonly Color CutDeck = new(0.58f, 0.56f, 0.53f);
    public const float CutRimM = 0.55f;

    // Dust devils (V2 Spec 4) [cosmetic; tune freely]: up to DustDevilsPerSolMax a sol, between 13:00 and 17:00 (as
    // shares of the sol), 0.3–2 km from the base, drifting with the breeze for 5 to 20 of the player's seconds at 1x (life and speed are as seen on the screen); none while the dust is a fifth of the
    // way to the storm's peak or more.
    public const int DustDevilsPerSolMax = 6;
    public const double DustDevilFromSol = 0.54, DustDevilToSol = 0.70;
    public const double DustDevilMinLifeS = 5, DustDevilMaxLifeS = 20;
    public const double DustDevilMinDistM = 300, DustDevilMaxDistM = 2000;
    public const double DustDevilMinSpeedMps = 30, DustDevilMaxSpeedMps = 150;
    public const double DustDevilMinHeightM = 240, DustDevilMaxHeightM = 1200;
    public const float DustDevilMaxStorm = 0.2f;
    public const ulong DustDevilSeed = 0xD0571DE7115EEDUL;
    public static readonly Color DustDevil = new(0.78f, 0.56f, 0.40f);

    // The resource-flow arrows (design/resource-flow-arrows.md section 3): one colour per resource, and the line style carries the resource
    // too (solid, dotted, dashed), so the picture reads without colour.
    public static readonly Color FlowStarved = new("#EB3434");
    public static Color FlowColour(string resource) => resource switch
    {
        "power" => new Color("#F2C94C"),
        "clean_water" => new Color("#4DA3FF"),
        "dirty_water" => new Color("#A07850"),
        "o2" => new Color("#7CFC8A"),
        "co2" => new Color("#C9D1D9"),
        "methane" => new Color("#B388FF"),
        "heat" => new Color("#FF8A4C"),
        "cabin_vapour" => new Color("#B8C7D9"),
        _ => Colors.White,
    };

}
