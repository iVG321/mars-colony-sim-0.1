namespace MarsColony.View.Models;

public static partial class Models
{
    /// <summary>The cargo lander, from the old game's look: a white drum on four legs with three engine bells, a hatch and stair to the south,
    /// equipment pods and gas tanks on its flanks, a dish on top. No inside: a lander is a ship, not a room the colony lives in.</summary>
    public static Model Lander()
    {
        var s = ViewStyle.Lander;
        var m = new Model();
        const float corner = 4.6f, flats = corner;
        const float baseY = 2.0f, bandTopY = 2.8f, roofY = 9.0f;
        Mesh Drum(params (float R, float Y)[] profile) => Lathe(profile, 0f, 360f, 32);
        m.Add(Drum((0f, baseY), (corner, baseY), (corner, bandTopY)), s.Band, Vector3.Zero, body: true);
        m.Add(Drum((corner, bandTopY), (corner, roofY)), s.Body, Vector3.Zero, body: true);
        m.Add(Drum((corner, roofY), (4.45f, 9.55f), (3.8f, 10.0f), (2.4f, 10.3f), (0f, 10.42f)), s.Body, Vector3.Zero, body: true);
        foreach (float ringY in new[] { bandTopY + 0.05f, 4.9f, 7.0f, roofY - 0.05f })
            m.Add(Drum((corner + 0.06f, ringY - 0.1f), (corner + 0.06f, ringY + 0.1f)), s.Body.Darkened(0.3f), Vector3.Zero, body: true);
        // four legs: a strut down and out to a hazard-striped pad, a hydraulic strut to its mid-point
        foreach (float yawDeg in new[] { 45f, 135f, 225f, 315f })
        {
            var dir = Radial(yawDeg);
            Vector3 top = dir * 3.2f + Vector3.Up * 2.1f, pad = dir * 4.3f + Vector3.Up * 0.25f;
            Vector3 knee = dir * 2.5f + Vector3.Up * baseY, hinge = top + (pad - top) * 0.6f;
            m.Add(new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.2f, Height = top.DistanceTo(pad) }, s.Leg, (top + pad) / 2, TiltTo(top - pad));
            m.Add(new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.09f, Height = knee.DistanceTo(hinge) }, s.Strut, (knee + hinge) / 2, TiltTo(knee - hinge));
            m.Add(new CylinderMesh { TopRadius = 0.65f, BottomRadius = 0.65f, Height = 0.12f }, s.Pad, dir * 4.3f + Vector3.Up * 0.06f);
            foreach (float barDeg in new[] { yawDeg + 45f, yawDeg - 45f })
                m.Add(new BoxMesh { Size = new Vector3(1.2f, 0.13f, 0.12f) }, s.Black, dir * 4.3f + Vector3.Up * 0.13f, new Vector3(0, barDeg, 0));
        }
        foreach (float yawDeg in new[] { 0f, 120f, 240f })
            m.Add(new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.8f, Height = 0.8f }, s.Bell, Radial(yawDeg) * 1.6f + Vector3.Up * 1.6f);
        // the south flat: orange stripes either side of the hatch, the hatch and its window, a logo
        foreach (float deg in new[] { -16f, 16f })
            m.Add(Lathe(new (float R, float Y)[] { (corner + 0.05f, 2.8f), (corner + 0.05f, 8.0f) }, deg - 2.2f, deg + 2.2f, 2), s.Stripe, Vector3.Zero);
        m.Add(RoundedPanel(1.5f, 2.2f, 0.14f, 0.3f, 12), s.Door, new Vector3(0, 3.2f, flats + 0.07f));
        m.Add(new BoxMesh { Size = new Vector3(0.6f, 0.45f, 0.16f) }, s.Window, new Vector3(0, 3.9f, flats + 0.14f), window: true);
        m.Add(new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.06f, RadialSegments = 3 }, s.Stripe, new Vector3(0, 8.85f, flats + 0.04f), new Vector3(90, 0, 0));
        // the stair from the hatch sill to the ground, its handrails and a landing grate
        var sill = new Vector3(0, baseY + 0.1f, flats + 0.1f);
        var foot = new Vector3(0, 0f, flats + 1.7f);
        var run = foot - sill;
        float len = run.Length(), tiltDeg = Mathf.RadToDeg(Mathf.Atan2(-run.Y, run.Z));
        var up = new Vector3(0, Mathf.Cos(Mathf.DegToRad(tiltDeg)), Mathf.Sin(Mathf.DegToRad(tiltDeg)));
        var stairTilt = new Vector3(tiltDeg, 0, 0);
        m.Add(new BoxMesh { Size = new Vector3(1.1f, 0.08f, len) }, s.Leg, (sill + foot) / 2 - up * 0.02f, stairTilt);
        for (int i = 0; i < 6; i++)
            m.Add(new BoxMesh { Size = new Vector3(1.1f, 0.06f, 0.26f) }, s.Leg, sill.Lerp(foot, (i + 0.5f) / 6) + up * 0.05f, stairTilt);
        foreach (float x in new[] { -0.6f, 0.6f })
            m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = len }, s.Pad, (sill + foot) / 2 + up * 0.9f + new Vector3(x, 0, 0), TiltTo(run));
        m.Add(new BoxMesh { Size = new Vector3(1.8f, 0.06f, 1.4f) }, s.Leg, new Vector3(0, 0.03f, flats + 1.9f));
        for (int i = 0; i < 3; i++)
            m.Add(new BoxMesh { Size = new Vector3(1.8f, 0.07f, 0.08f) }, s.Bell, new Vector3(0, 0.07f, flats + 1.4f + i * 0.4f));
        // pods and a vent to the west, two gas tanks to the east
        m.Add(new BoxMesh { Size = new Vector3(1.8f, 2.4f, 2.2f) }, s.Leg, new Vector3(-4.6f, 1.2f, -1.2f));
        m.Add(new BoxMesh { Size = new Vector3(1.6f, 1.6f, 1.6f) }, s.Leg, new Vector3(-4.7f, 0.8f, 2.0f));
        m.Add(new CylinderMesh { TopRadius = 0.18f, BottomRadius = 0.18f, Height = 1.0f }, s.Leg, new Vector3(-4.6f, 2.9f, -1.2f));
        foreach (float z in new[] { -1.2f, 1.0f })
            m.Add(new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 2.6f, RadialSegments = 24 }, s.Tank, new Vector3(5.0f, 1.3f, z));
        // on top: a docking ring, a dish on a stem, two whip antennas and a sensor box
        m.Add(new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.1f, Height = 0.3f, RadialSegments = 24 }, s.Leg, new Vector3(0, 10.55f, 0));
        m.Add(new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 1.0f }, s.Leg, new Vector3(1.6f, 10.9f, 0.8f));
        m.Add(new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.2f, Height = 0.4f, RadialSegments = 24 }, s.Tank, new Vector3(1.6f, 11.6f, 0.8f), new Vector3(-35, 0, 0));
        m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 2.4f }, s.Leg, new Vector3(-1.0f, 11.6f, -0.8f));
        m.Add(new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 2.4f }, s.Leg, new Vector3(-0.4f, 11.6f, -1.2f));
        m.Add(new BoxMesh { Size = new Vector3(0.8f, 0.5f, 0.8f) }, s.Leg, new Vector3(-1.8f, 10.65f, 1.2f));
        return m;
    }
}
