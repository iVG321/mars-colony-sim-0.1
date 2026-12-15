namespace MarsColony.Game.View;

/// How the minimal view draws things (M1 Spec 4) [proposal; tune freely].
public enum UiStyle { Expanse, Nostromo, CleanHud, Aero }

/// What a panel is for, which sets its accent: normal, a why card, a warning strip or an alarm.
public enum PanelRole { Normal, Card, Warning, Alarm, Help, Dev }

public static class ViewStyle
{
    public static float HeightM(string idOrKind) => KindLook.HeightM(idOrKind);

    public static float LabelHeightM(string idOrKind) => KindLook.LabelHeightM(idOrKind);

    public static Color ColourOf(double[] rgb, float lighten)
    {
        var c = new Color((float)rgb[0], (float)rgb[1], (float)rgb[2]);
        return lighten == 0 ? c : c.Lightened(lighten);
    }

    // Model colours (V1 Spec 2) [proposal; tune freely].
    public static readonly (Color Body, Color Band, Color Stripe, Color Leg, Color Strut, Color Pad, Color Black, Color Bell, Color Tank, Color Window, Color Door, Color Comms) Lander =
        (new(0.93f, 0.92f, 0.89f), new(0.34f, 0.33f, 0.32f), new(0.93f, 0.45f, 0.12f),   // slice 2: white panels, a dark foot band (were cream and rust)
         new(0.55f, 0.56f, 0.58f), new(0.26f, 0.27f, 0.29f),
         new(0.95f, 0.78f, 0.15f), new(0.10f, 0.10f, 0.11f), new(0.48f, 0.49f, 0.50f), new(0.93f, 0.93f, 0.91f), new(0.11f, 0.17f, 0.26f),
         new(0.40f, 0.42f, 0.45f), new(0.72f, 0.72f, 0.68f));
    public static readonly (Color Shell, Color Band, Color Dark, Color Window, Color Junction) Habitat =
        (new(0.76f, 0.74f, 0.69f), new(0.70f, 0.36f, 0.16f), new(0.22f, 0.23f, 0.26f), new(0.07f, 0.10f, 0.15f), new(0.50f, 0.51f, 0.54f));
    public static readonly (Color Panel, Color Frame, Color Line, Color Post) Solar =
        (new(0.05f, 0.11f, 0.33f), new(0.78f, 0.79f, 0.80f), new(0.24f, 0.28f, 0.38f), new(0.72f, 0.73f, 0.74f));   // world graphics 3: near-black navy cells on glass, fine silver lines (were a light blue and lavender)
    public static readonly (Color Frame, Color Mattress, Color Blanket, Color Pillow, Color Table, Color Chair, Color Desk, Color Screen, Color Tray, Color Plant) Inside =
        (new(0.45f, 0.47f, 0.50f), new(0.52f, 0.60f, 0.70f), new(0.80f, 0.45f, 0.25f), new(0.93f, 0.93f, 0.90f), new(0.86f, 0.84f, 0.78f),
         new(0.20f, 0.52f, 0.55f), new(0.60f, 0.62f, 0.64f), new(0.55f, 0.90f, 1.00f), new(0.85f, 0.85f, 0.88f), new(0.30f, 0.62f, 0.25f));

    public static readonly Color[] Skin = [new(0.87f, 0.70f, 0.58f), new(0.60f, 0.43f, 0.32f), new(0.95f, 0.80f, 0.68f), new(0.42f, 0.30f, 0.22f)];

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

    public const int PebblesPerChunk = 6000;
    public const float PebbleMinM = 0.08f, PebbleMaxM = 0.28f;
    public const ulong PebbleSeed = 0x9E3779B97F4A7C15;
    public static readonly Color Pebble = new(0.36f, 0.19f, 0.11f);

    public static readonly Color Ground = new(0.54f, 0.34f, 0.23f); // Mars ochre, from the sketches (look pass: a touch less saturated, towards butterscotch)

    // Terrain (V2 Spec 5) [proposal; tune freely]: 250 m chunks with three levels of detail (quads a side: 2 m,
    // about 8 m and about 31 m spacing), switched by camera distance; boulders and pebbles fade out beyond their range.
    public const float TerrainChunkM = 250f;
    public static readonly int[] TerrainLodCells = [125, 64, 8];   // terrain slice 3: the middle level at ~4 m, so a scarp does not jump at the LOD seam
    public static readonly float[] TerrainLodRangeM = [650f, 4500f]; // the ~8 m level covers the map at full zoom-out
    public const float PebbleRangeM = 650f, BoulderRangeM = 1400f;
    public const float TerrainBoxHalfHeightM = 80f;
    public const float TerrainSkirtM = 400f;
    public const float TerrainRingM = 4 * TerrainSkirtM;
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
    public static readonly Color Boulder = new(0.33f, 0.25f, 0.21f);
    // terrain slice 1 (2026-12-08), after HiRISE colour browse images: bright transverse ripples, ejecta a shade off the plain either way,
    // outcrop rock greyer and darker than the dust
    public static readonly Color TerrainRipple = new(0.72f, 0.52f, 0.36f);
    public static readonly Color TerrainEjectaLight = new(0.66f, 0.46f, 0.33f);
    public static readonly Color TerrainEjectaDark = new(0.38f, 0.26f, 0.20f);
    public static readonly Color OutcropRock = new(0.30f, 0.24f, 0.21f);
    public const double GhostGroundMarginM = 6;   // the ghost shows the blocked ground this far round its footprint

    public static readonly Color GridEdge = new(0.95f, 0.75f, 0.50f);
    public static readonly Color GridLine = new(0.58f, 0.33f, 0.20f);
    public static readonly Color GridLineMajor = new(0.86f, 0.62f, 0.45f);
    public static readonly Color Structure = new(0.62f, 0.62f, 0.64f);

    public static Color KindColour(string kind) =>
        KindLook.Swatch(kind) is { } rgb ? ColourOf(rgb, KindLook.Lighten(kind, "swatch_lighten")) : new Color(0.75f, 0.75f, 0.30f);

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
    public const float LowSunFraction = 0.5f, NightLightEnergy = 0.07f, DayLightEnergy = 1.25f;   // slice 2: a brighter night (was 0.16)   // world graphics: a stronger sun, warm for longer (was 0.35, 0.05, 0.8)
    public const double TwilightH = 0.35;
    public const float DuskBlend = 0.3f;
    public static readonly Color DaySun = new(1f, 0.88f, 0.72f);
    public static readonly Color LowSun = new(1f, 0.66f, 0.42f);
    public static readonly Color NightLight = new(0.38f, 0.48f, 0.80f);   // slice 2: a cooler, clearer blue (was 0.30, 0.40, 0.70)
    public const float MinLightElevationDeg = 6f, NightLightElevationDeg = 55f;
    public const float VisualSunFloorDeg = 14f, VisualSunShare = 0.35f, VisualSunMaxDeg = 26f;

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
    public static readonly Color StormHaze = new(0.78f, 0.45f, 0.26f);
    public const float StormSunTint = 0.6f, StormAmbientTint = 0.8f;

    // Beauty pass phase 1 (view only) [proposal; tune freely]: the shadows are filled by the sky, which scatters blue, so the shade is a cool
    // blue-grey (the sun is orange); four shadow splits keep the contact shadows sharp at the base and let them fade with range; SSAO darkens
    // the joins under the pads and by the walls; a filmic tone map keeps the bright dust from clipping.
    public static readonly Color SkyFill = new(0.72f, 0.64f, 0.64f);   // world graphics: a touch cooler than the sun, so the shade reads against the warm light (was 0.78, 0.64, 0.55)
    public static readonly Color DuskFill = new(0.36f, 0.48f, 0.86f);
    public const float NightAmbientEnergy = 0.09f, DayAmbientEnergy = 0.34f, DuskAmbientBoost = 0.2f;   // world graphics: deeper shade by day (was 0.12, 0.5, 0.25)
    public const float ShadowSplit1 = 0.05f, ShadowSplit2 = 0.12f, ShadowSplit3 = 0.3f;
    public const float SsaoRadiusM = 1.5f, SsaoIntensity = 1.5f, TonemapWhite = 1.2f;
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
    public const float RegolithTileM = 7f, RegolithGain = 1.0f;
    // World graphics slice 3 (HullLook): the shared hull material.
    public static readonly Color HullDust = new(0.78f, 0.60f, 0.46f);
    public const float HullDustAmount = 0.28f, HullGrime = 0.16f, HullEnvDay = 1.0f, HullEnvNight = 0.06f;
    public static readonly Vector3 HullSeamM = new(2.4f, 1.3f, 1.9f);
    public static readonly Color HullBand = new(0.95f, 0.53f, 0.14f);
    public static readonly (Color Navy, Color Radiator, Color Regolith, Color Beacon, Color Flood, Color Ops) Command =
        (new(0.11f, 0.17f, 0.31f), new(0.90f, 0.91f, 0.90f), new(0.56f, 0.33f, 0.21f), new(1.0f, 0.16f, 0.10f), new(1.0f, 0.93f, 0.78f), new(1.0f, 0.62f, 0.15f));
    public static readonly (Color Frame, Color Fabric, Color Strap, Color Paving, Color Porch, Color Print) Hab =
        (new(0.62f, 0.64f, 0.66f), new(0.93f, 0.90f, 0.82f), new(0.74f, 0.70f, 0.62f), new(0.58f, 0.37f, 0.25f), new(1.0f, 0.80f, 0.52f), new(0.47f, 0.36f, 0.30f));
    public static readonly (Color Band, Color Hatch, Color Hazard, Color Grate, Color Suit, Color Visor, Color[] Light) Lock =
        (new(0.16f, 0.36f, 0.72f), new(0.74f, 0.75f, 0.76f), new(0.95f, 0.75f, 0.12f), new(0.36f, 0.37f, 0.38f), new(0.92f, 0.91f, 0.87f), new(0.78f, 0.58f, 0.18f),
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
         new(0.10f, 0.10f, 0.11f), new(0.96f, 0.44f, 0.08f), new(0.80f, 0.47f, 0.25f), new(0.50f, 0.42f, 0.36f), new(0.56f, 0.39f, 0.28f),
         new(0.20f, 0.22f, 0.26f), new(0.86f, 0.86f, 0.83f),
         [new(0.07f, 0.08f, 0.09f), new(1.0f, 0.16f, 0.12f), new(1.0f, 0.62f, 0.12f), new(0.25f, 1.0f, 0.35f)],
         [new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f)]);
    public static readonly (Color Pad, Color Truss, Color TrussDark, Color Shield, Color Core, Color Foil, Color Box, Color Radiator, Color Panel,
        Color Coolant, Color Berm, Color Hazard, Color HazardDark, Color HighVolt, Color[] Lamp) ReactorLook =
        (new(0.50f, 0.42f, 0.36f), new(0.66f, 0.68f, 0.70f), new(0.22f, 0.23f, 0.25f), new(0.30f, 0.31f, 0.33f), new(0.78f, 0.79f, 0.80f),
         new(0.86f, 0.68f, 0.30f), new(0.90f, 0.90f, 0.87f), new(0.94f, 0.94f, 0.92f), new(0.24f, 0.25f, 0.27f), new(0.80f, 0.81f, 0.82f),
         new(0.56f, 0.39f, 0.28f), new(0.95f, 0.75f, 0.12f), new(0.10f, 0.10f, 0.11f), new(0.96f, 0.44f, 0.08f),
         [new(1.0f, 0.62f, 0.12f), new(0.55f, 0.85f, 1.0f), new(0.25f, 1.0f, 0.35f), new(1.0f, 0.16f, 0.12f), new(0.08f, 0.08f, 0.09f)]);
    public static readonly float[] SolarDustSteps = [0.96f, 0.88f, 0.75f];
    public static readonly float[] SolarDustTint = [0f, 0.12f, 0.24f, 0.4f];
    public static readonly Color SolarDust = new(0.62f, 0.44f, 0.31f);
    public const float GroundShadeMin = 0.62f, GroundShadeM = 1.6f;
    public static readonly Color CutDeck = new(0.58f, 0.56f, 0.53f);
    public const float CutRimM = 0.55f;

    // Dust devils (V2 Spec 4) [cosmetic; tune freely]: up to DustDevilsPerSolMax a sol, between 13:00 and 17:00 (as
    // shares of the sol), 0.3–2 km from the base, drifting slowly with the breeze for 5–20 minutes; none while the dust is a fifth of the
    // way to the storm's peak or more.
    public const int DustDevilsPerSolMax = 6;
    public const double DustDevilFromSol = 0.54, DustDevilToSol = 0.70;
    public const double DustDevilMinLifeS = 300, DustDevilMaxLifeS = 1200;
    public const double DustDevilMinDistM = 300, DustDevilMaxDistM = 2000;
    public const double DustDevilMinSpeedMps = 0.5, DustDevilMaxSpeedMps = 2.5;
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
        _ => Ink,
    };

    // UI style (mission-control overlay) [proposal; tune freely]: one switch restyles every panel, card and HUD strip.
    public static readonly Color Accent = new(0.36f, 0.80f, 0.90f);
    public static readonly Color Ok = new(0.55f, 0.9f, 0.55f);
    public static readonly Color Warning = new(1f, 0.72f, 0.15f);
    public static readonly Color Alarm = new(1f, 0.32f, 0.28f);
    public static readonly Color Ink = new(0.88f, 0.92f, 0.94f);
    public static readonly Color InkDim = new(0.58f, 0.64f, 0.68f);


    public static UiStyle Ui { get; private set; } = UiStyle.Expanse;
    public static event Action? Changed;

    public static string UiName(UiStyle u) => u switch { UiStyle.Expanse => "A Expanse", UiStyle.Nostromo => "B Nostromo", UiStyle.CleanHud => "C Clean HUD", _ => "D Aero" };

    public static bool TrySetUi(string letter)
    {
        UiStyle? u = letter.Trim().ToLowerInvariant() switch { "a" => UiStyle.Expanse, "b" => UiStyle.Nostromo, "c" => UiStyle.CleanHud, "d" => UiStyle.Aero, _ => null };
        if (u is null) return false;
        SetUi(u.Value);
        return true;
    }

    public static void SetUi(UiStyle u)
    {
        Ui = u;
        UiSkin.Refresh();
        ApplyTheme();
        Changed?.Invoke();
    }

    public static void CycleUi() => SetUi((UiStyle)(((int)Ui + 1) % 4));

    public static StyleBox Panel(PanelRole role = PanelRole.Normal) => UiSkin.For(role);

    private static Font? s_baseFont;
    private static int? s_baseSize;
    private static StyleBox? s_baseHoverPressed;
    private static Color? s_basePressedInk, s_baseHoverPressedInk;
    private static readonly Dictionary<(string Name, string Type), StyleBox?> s_baseBoxes = [];
    private static Color? s_baseTipInk;

    private static void AeroBox(Theme t, string name, string type, StyleBox box)
    {
        if (!s_baseBoxes.ContainsKey((name, type))) s_baseBoxes[(name, type)] = t.HasStylebox(name, type) ? t.GetStylebox(name, type) : null;
        t.SetStylebox(name, type, box);
    }

    private static void ApplyAeroDefaults(Theme t)
    {
        var tip = Aero.Panel(7);
        tip.Shadow = false;
        tip.GlossPx = 14;
        tip.Top = Aero.GlassTop with { A = 1 };   // opaque: a tooltip sits over words and must never let them through
        tip.Bottom = Aero.GlassBottom with { A = 1 };
        AeroBox(t, "panel", "TooltipPanel", tip.Margins(9, 5));
        s_baseTipInk ??= t.GetColor("font_color", "TooltipLabel");
        t.SetColor("font_color", "TooltipLabel", Ink);
        foreach (var type in new[] { "PanelContainer", "Panel", "PopupPanel", "PopupMenu" }) AeroBox(t, "panel", type, Aero.Panel(CardLookRadius).Margins(8, 6));
        foreach (var name in new[] { "embedded_border", "embedded_unfocused_border" }) AeroBox(t, name, "Window", Aero.Panel(CardLookRadius));
        foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
        {
            AeroBox(t, "scroll", bar, Aero.FlatBox(new Color(0, 0, 0, 0.18f), new Color(0, 0, 0, 0), 4));
            AeroBox(t, "grabber", bar, Aero.Gel(null, 4, 0.6f));
            AeroBox(t, "grabber_highlight", bar, Aero.Gel(null, 4, 0.9f));
            AeroBox(t, "grabber_pressed", bar, Aero.Gel(Aero.Aqua, 4, 0.8f));
        }
        AeroBox(t, "background", "ProgressBar", Aero.Inset(5));
        AeroBox(t, "fill", "ProgressBar", Aero.Gel(Aero.Aqua, 5, 0.9f));
        AeroBox(t, "normal", "LineEdit", Aero.Inset(6).Margins(6, 3));
        AeroBox(t, "focus", "LineEdit", Aero.FlatBox(new Color(0, 0, 0, 0), Aero.Aqua with { A = 0.7f }, 6));
    }

    private const float CardLookRadius = CardLook.CardRadius + 2;

    public static void ApplyTheme()
    {
        var t = ThemeDB.GetDefaultTheme();
        s_baseFont ??= t.DefaultFont;
        t.DefaultFont = Ui switch
        {
            UiStyle.Nostromo => new SystemFont { FontNames = ["Consolas", "DejaVu Sans Mono", "Liberation Mono", "Courier New", "monospace"] },
            UiStyle.Aero => new SystemFont { FontNames = Aero.Faces, FontWeight = 600 },   // Segoe UI Semibold: humanist, and as heavy as the default face
            _ => s_baseFont,
        };
        s_baseSize ??= t.DefaultFontSize;
        t.DefaultFontSize = Ui == UiStyle.Nostromo ? 13 : s_baseSize.Value; // a monospace face is wider: a smaller size keeps the panels' widths
        s_baseHoverPressed ??= t.GetStylebox("hover_pressed", "Button");
        s_basePressedInk ??= t.GetColor("font_pressed_color", "Button");
        s_baseHoverPressedInk ??= t.GetColor("font_hover_pressed_color", "Button");
        bool glass = Ui == UiStyle.CleanHud;
        StyleBoxFlat Btn(float fill, float border) => new()
        {
            BgColor = new Color(Accent.R, Accent.G, Accent.B, fill),
            BorderColor = new Color(Accent.R, Accent.G, Accent.B, border),
            BorderWidthLeft = glass ? 0 : 1, BorderWidthRight = glass ? 0 : 1, BorderWidthTop = glass ? 0 : 1, BorderWidthBottom = glass ? 0 : 1,
            CornerRadiusTopLeft = glass ? 4 : 0, CornerRadiusTopRight = glass ? 4 : 0, CornerRadiusBottomLeft = glass ? 4 : 0, CornerRadiusBottomRight = glass ? 4 : 0,
            ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 3, ContentMarginBottom = 3,
        };
        if (Ui == UiStyle.Aero)
        {
            // gel pills: neutral glass, aqua gel while a toggle is on (the speed buttons, the tool buttons)
            t.SetStylebox("normal", "Button", Aero.Gel(null, 11, 0.8f).Margins(10, 3));
            t.SetStylebox("hover", "Button", Aero.Gel(null, 11, 1.1f).Margins(10, 3));
            t.SetStylebox("pressed", "Button", Aero.Gel(Aero.Aqua, 11, 0.9f).Margins(10, 3));
            t.SetStylebox("hover_pressed", "Button", Aero.Gel(Aero.Aqua, 11, 1f).Margins(10, 3));
            t.SetStylebox("disabled", "Button", Aero.Gel(null, 11, 0.3f).Margins(10, 3));
            t.SetStylebox("focus", "Button", new StyleBoxEmpty());
            t.SetColor("font_pressed_color", "Button", Aero.GelInk);
            t.SetColor("font_hover_pressed_color", "Button", Aero.GelInk);
            ApplyAeroDefaults(t);
            return;
        }
        foreach (var ((name, type), box) in s_baseBoxes)
        {
            if (box != null) t.SetStylebox(name, type, box);
            else t.ClearStylebox(name, type);
        }
        s_baseBoxes.Clear();
        if (s_baseTipInk is { } tipInk) t.SetColor("font_color", "TooltipLabel", tipInk);
        // back from Aero: the engine theme's own pressed colours and hover-pressed box, as they were before any style touched them
        if (s_baseHoverPressed != null) t.SetStylebox("hover_pressed", "Button", s_baseHoverPressed);
        if (s_basePressedInk is { } ink) t.SetColor("font_pressed_color", "Button", ink);
        if (s_baseHoverPressedInk is { } hink) t.SetColor("font_hover_pressed_color", "Button", hink);
        t.SetStylebox("normal", "Button", Btn(0.08f, 0.35f));
        t.SetStylebox("hover", "Button", Btn(0.18f, 0.7f));
        t.SetStylebox("pressed", "Button", Btn(0.30f, 0.9f));
        t.SetStylebox("disabled", "Button", Btn(0.03f, 0.15f));
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
    }

    public static (Color Colour, string Cue) State(DeviceStatus d)
    {
        if (d.Failed) return (FailedRed, "FAILED");
        if (!d.Enabled) return (Disabled, "off");
        if (d.Shed) return (ShedAmber, "shed");
        var c = KindColour(d.Kind);
        return d.Running ? (c, "running") : (c.Darkened(0.55f), "idle");
    }
}
