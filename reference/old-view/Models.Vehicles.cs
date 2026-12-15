namespace MarsColony.Game.View;

/// The driverless vehicle kinds' own looks (regolith digger job, 2026-12-11): each kind's devices.json view.model names one of these. The model
/// points along +x like the rover's.
/// - digger: NASA RASSOR 2.0 / IPEx: a low box body on four wheels with an arm at each end, each holding a bucket drum (a hollow cylinder with
///   scoops round it) that dig in opposite directions; a camera mast.
/// - hauler: a squat driverless tractor (a sensor head, no cab) pulling a big tipping bin on six wheels.
/// - survey: a light four-wheeled rover with a tall ground-radar mast and a dish.
/// - crew_rover: two-rover start (2026-12-11), an LTV/Chariot-style open deck on six wheels: four seats in two rows, a light mast, a dirt
///   bin over the tail and a LANCE-style dozer blade across the nose.
public static partial class Models
{
    private static readonly Color DgDrum = new(0.56f, 0.55f, 0.53f), DgDust = new(0.62f, 0.42f, 0.28f), HlBin = new(0.78f, 0.52f, 0.2f);

    private static void Wheel(AirParts p, Vector3 hub, float r, float w, float side)
    {
        p.Cyl(r, w, hub, RvTyre, 14, Vector3.Back);
        p.Cyl(r * 0.8f, w + 0.02f, hub, RvTyre.Lightened(0.1f), 14, Vector3.Back);
        p.Cyl(r * 0.45f, 0.06f, hub + new Vector3(0, 0, side * (w / 2 + 0.02f)), RvGrey, 10, Vector3.Back);
    }

    private static ArrayMesh DiggerBody()
    {
        var p = new AirParts();
        // the body: a low white box with a gold-foil battery bay and an orange stripe
        p.Box(new Vector3(0.95f, 0.34f, 0.62f), new Vector3(0, 0.42f, 0), RvWhite);
        p.Box(new Vector3(0.97f, 0.07f, 0.64f), new Vector3(0, 0.5f, 0), RvOrange);
        p.Box(new Vector3(0.5f, 0.08f, 0.5f), new Vector3(0, 0.63f, 0), RvGold);
        foreach (float x in new[] { -0.34f, 0.34f })
            foreach (float z in new[] { -1f, 1f })
                Wheel(p, new Vector3(x, 0.24f, z * 0.42f), 0.24f, 0.16f, z);
        // the two arms and their bucket drums, one at each end, lowered to the ground
        foreach (float end in new[] { -1f, 1f })
        {
            var shoulder = new Vector3(end * 0.45f, 0.5f, 0);
            var drum = new Vector3(end * 1.0f, 0.3f, 0);
            foreach (float z in new[] { -0.22f, 0.22f }) p.Strut(shoulder + new Vector3(0, 0, z), drum + new Vector3(-end * 0.05f, 0.05f, z), 0.045f, RvGrey);
            p.Cyl(0.1f, 0.62f, shoulder, RvDark, 10, Vector3.Back);   // the shoulder actuator
            p.Cyl(0.29f, 0.66f, drum, DgDrum, 16, Vector3.Back);
            p.Cyl(0.3f, 0.06f, drum + new Vector3(0, 0, 0.33f), RvGrey, 16, Vector3.Back);
            p.Cyl(0.3f, 0.06f, drum + new Vector3(0, 0, -0.33f), RvGrey, 16, Vector3.Back);
            for (int k = 0; k < 8; k++)   // the scoops round the drum, dusty
            {
                float a = k * Mathf.Tau / 8 + (end > 0 ? 0 : Mathf.Tau / 16);
                p.Box(new Vector3(0.12f, 0.05f, 0.6f), drum + new Vector3(Mathf.Cos(a) * 0.3f, Mathf.Sin(a) * 0.3f, 0), DgDust, new Vector3(0, 0, Mathf.RadToDeg(a) + 90));
            }
        }
        // the camera mast and its stereo head, a whip antenna
        p.Cyl(0.03f, 0.5f, new Vector3(0.25f, 0.85f, 0), RvGrey, 6);
        p.Box(new Vector3(0.12f, 0.1f, 0.3f), new Vector3(0.27f, 1.12f, 0), RvDark);
        p.Cyl(0.012f, 0.7f, new Vector3(-0.35f, 0.95f, 0.22f), RvDark, 4);
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static ArrayMesh DiggerLamps()
    {
        var p = new AirParts();
        foreach (float z in new[] { -0.07f, 0.07f }) p.Box(new Vector3(0.03f, 0.04f, 0.05f), new Vector3(0.34f, 1.12f, z), new Color(1f, 0.96f, 0.85f));
        p.Box(new Vector3(0.04f, 0.04f, 0.04f), new Vector3(-0.35f, 1.31f, 0.22f), new Color(1f, 0.55f, 0.1f));   // the beacon on the whip: driverless at work
        return MeshMerge.Build(p.Parts);
    }

    private static ArrayMesh HaulerBody()
    {
        var p = new AirParts();
        p.Box(new Vector3(3.6f, 0.3f, 1.5f), new Vector3(-0.2f, 0.75f, 0), RvDark);   // the chassis
        foreach (float x in new[] { -1.4f, -0.3f, 1.1f })
            foreach (float z in new[] { -1f, 1f })
                Wheel(p, new Vector3(x, 0.5f, z * 0.95f), 0.5f, 0.38f, z);
        // the tractor's head: a short white box with its sensor bar, no cab
        p.Box(new Vector3(0.9f, 0.8f, 1.5f), new Vector3(1.15f, 1.3f, 0), RvWhite);
        p.Box(new Vector3(0.92f, 0.14f, 1.52f), new Vector3(1.15f, 1.5f, 0), RvOrange);
        p.Box(new Vector3(0.16f, 0.16f, 1.2f), new Vector3(1.62f, 1.55f, 0), RvDark);
        p.Cyl(0.03f, 0.6f, new Vector3(1.0f, 2.0f, 0.5f), RvGrey, 6);
        p.Box(new Vector3(0.14f, 0.12f, 0.24f), new Vector3(1.0f, 2.33f, 0.5f), RvDark);
        // the bin: tapered sides, a tailgate, a dusty load line
        p.Box(new Vector3(2.4f, 0.12f, 1.7f), new Vector3(-0.7f, 0.96f, 0), HlBin);
        foreach (float z in new[] { -1f, 1f }) p.Box(new Vector3(2.4f, 0.9f, 0.08f), new Vector3(-0.7f, 1.45f, z * 0.88f), HlBin, new Vector3(z * -8, 0, 0));
        p.Box(new Vector3(0.08f, 0.9f, 1.7f), new Vector3(0.48f, 1.45f, 0), HlBin);
        p.Box(new Vector3(0.08f, 0.9f, 1.7f), new Vector3(-1.88f, 1.45f, 0), HlBin.Darkened(0.1f));
        p.Box(new Vector3(2.3f, 0.05f, 1.62f), new Vector3(-0.7f, 1.55f, 0), DgDust);
        for (float x = -1.6f; x < 0.4f; x += 0.5f)
            foreach (float z in new[] { -1f, 1f }) p.Box(new Vector3(0.06f, 0.9f, 0.04f), new Vector3(x, 1.45f, z * 0.93f), HlBin.Darkened(0.2f));
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static ArrayMesh HaulerLamps()
    {
        var p = new AirParts();
        foreach (float z in new[] { -0.5f, 0.5f }) p.Box(new Vector3(0.04f, 0.1f, 0.2f), new Vector3(1.61f, 1.2f, z), new Color(1f, 0.96f, 0.85f));
        p.Box(new Vector3(0.1f, 0.08f, 0.1f), new Vector3(1.15f, 1.75f, 0), new Color(1f, 0.55f, 0.1f));
        return MeshMerge.Build(p.Parts);
    }

    private static ArrayMesh SurveyBody()
    {
        var p = new AirParts();
        p.Box(new Vector3(1.6f, 0.4f, 1.0f), new Vector3(0, 0.65f, 0), RvWhite);
        p.Box(new Vector3(1.62f, 0.08f, 1.02f), new Vector3(0, 0.75f, 0), RvOrange);
        p.Box(new Vector3(0.9f, 0.1f, 0.8f), new Vector3(-0.2f, 0.9f, 0), RvPanel);   // the solar deck
        foreach (float x in new[] { -0.6f, 0.6f })
            foreach (float z in new[] { -1f, 1f })
                Wheel(p, new Vector3(x, 0.32f, z * 0.62f), 0.32f, 0.22f, z);
        // the radar mast and dish, the ground-penetrating radar sled under the tail
        p.Cyl(0.04f, 1.4f, new Vector3(0.5f, 1.55f, 0), RvGrey, 6);
        p.Box(new Vector3(0.14f, 0.12f, 0.36f), new Vector3(0.52f, 2.28f, 0), RvDark);
        p.Cyl(0.03f, 0.5f, new Vector3(-0.55f, 1.15f, 0.3f), RvGrey, 6);
        p.Cyl(0.25f, 0.05f, new Vector3(-0.55f, 1.42f, 0.3f), RvWhite, 12, new Vector3(0.5f, 1, 0), top: 0.3f);
        p.Box(new Vector3(0.6f, 0.08f, 0.8f), new Vector3(-0.95f, 0.3f, 0), RvGold);
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static ArrayMesh SurveyLamps()
    {
        var p = new AirParts();
        foreach (float z in new[] { -0.1f, 0.1f }) p.Box(new Vector3(0.03f, 0.05f, 0.06f), new Vector3(0.6f, 2.28f, z), new Color(1f, 0.96f, 0.85f));
        return MeshMerge.Build(p.Parts);
    }

    private static ArrayMesh CrewRoverBody()
    {
        var p = new AirParts();
        p.Box(new Vector3(4.6f, 0.28f, 1.9f), new Vector3(0, 0.85f, 0), RvDark);       // the chassis
        p.Box(new Vector3(4.4f, 0.08f, 1.95f), new Vector3(0, 1.03f, 0), RvWhite);      // the open deck
        p.Box(new Vector3(4.42f, 0.06f, 1.97f), new Vector3(0, 0.97f, 0), RvOrange);
        foreach (float x in new[] { -1.7f, 0f, 1.7f })
            foreach (float z in new[] { -1f, 1f })
            {
                Wheel(p, new Vector3(x, 0.55f, z * 1.2f), 0.55f, 0.36f, z);
                p.Box(new Vector3(1.1f, 0.06f, 0.44f), new Vector3(x, 1.16f, z * 1.2f), RvWhite);   // fender
            }
        // four seats in two rows: a pan and a back each, facing the nose
        foreach (float x in new[] { 0.75f, -0.35f })
            foreach (float z in new[] { -0.45f, 0.45f })
            {
                p.Box(new Vector3(0.55f, 0.12f, 0.6f), new Vector3(x, 1.3f, z), RvGrey);
                p.Box(new Vector3(0.1f, 0.8f, 0.6f), new Vector3(x - 0.3f, 1.62f, z), RvGrey, new Vector3(0, 0, 10));
            }
        p.Box(new Vector3(0.3f, 0.5f, 1.2f), new Vector3(1.45f, 1.32f, 0), RvDark);    // the control stand
        p.Box(new Vector3(0.6f, 0.05f, 1.0f), new Vector3(-0.1f, 1.08f, 0), RvGold);    // the battery lid
        // the dirt bin over the tail, its load line dusty
        p.Box(new Vector3(1.1f, 0.08f, 1.8f), new Vector3(-1.65f, 1.12f, 0), HlBin);
        foreach (float z in new[] { -1f, 1f }) p.Box(new Vector3(1.1f, 0.55f, 0.06f), new Vector3(-1.65f, 1.42f, z * 0.88f), HlBin);
        p.Box(new Vector3(0.06f, 0.55f, 1.8f), new Vector3(-2.2f, 1.42f, 0), HlBin.Darkened(0.1f));
        p.Box(new Vector3(0.06f, 0.55f, 1.8f), new Vector3(-1.1f, 1.42f, 0), HlBin);
        p.Box(new Vector3(1.0f, 0.05f, 1.7f), new Vector3(-1.65f, 1.5f, 0), DgDust);
        // the dozer blade: two push arms and a curved plate (three angled strips) with a dusty cutting edge
        foreach (float z in new[] { -0.6f, 0.6f }) p.Strut(new Vector3(1.9f, 0.85f, z), new Vector3(2.75f, 0.5f, z), 0.07f, RvGrey);
        p.Cyl(0.08f, 1.4f, new Vector3(2.1f, 0.95f, 0), RvDark, 8, Vector3.Back);    // the lift ram's cross tube
        p.Box(new Vector3(0.08f, 0.28f, 2.5f), new Vector3(2.82f, 0.26f, 0), RvOrange, new Vector3(0, 0, 18));
        p.Box(new Vector3(0.08f, 0.28f, 2.5f), new Vector3(2.86f, 0.52f, 0), RvOrange);
        p.Box(new Vector3(0.08f, 0.26f, 2.5f), new Vector3(2.82f, 0.77f, 0), RvOrange, new Vector3(0, 0, -18));
        p.Box(new Vector3(0.14f, 0.06f, 2.5f), new Vector3(2.93f, 0.13f, 0), DgDust);
        // the light mast and its antenna
        p.Cyl(0.035f, 1.1f, new Vector3(1.2f, 1.85f, 0.85f), RvGrey, 6);
        p.Box(new Vector3(0.12f, 0.1f, 0.4f), new Vector3(1.22f, 2.42f, 0.85f), RvDark);
        p.Cyl(0.012f, 0.9f, new Vector3(-2.1f, 2.0f, -0.8f), RvDark, 4);
        return MeshMerge.Build(p.Parts, groundShade: ViewStyle.WorldTextures);
    }

    private static ArrayMesh CrewRoverLamps()
    {
        var p = new AirParts();
        foreach (float z in new[] { 0.72f, 0.98f }) p.Box(new Vector3(0.03f, 0.06f, 0.08f), new Vector3(1.29f, 2.42f, z), new Color(1f, 0.96f, 0.85f));
        foreach (float z in new[] { -0.8f, 0.8f }) p.Box(new Vector3(0.04f, 0.08f, 0.16f), new Vector3(2.31f, 1.0f, z), new Color(1f, 0.96f, 0.85f));
        return MeshMerge.Build(p.Parts);
    }

    private static Model Kind(ArrayMesh body, ArrayMesh lamps)
    {
        var m = new Model();
        m.AddKitMesh(body, ViewStyle.Rover.Accent, body: true);
        m.AddKitMesh(lamps, ViewStyle.Rover.Accent, body: false, lamp: true);
        return m;
    }

    private static Model Digger() => Kind(DiggerBody(), DiggerLamps());
    private static Model Hauler() => Kind(HaulerBody(), HaulerLamps());
    private static Model SurveyRover() => Kind(SurveyBody(), SurveyLamps());
    private static Model CrewRover() => Kind(CrewRoverBody(), CrewRoverLamps());
}
