namespace MarsColony.Laws;

/// <summary>The line to Earth (comms): how far Earth is and how long light takes there. Both orbits as circles (the real gap swings a little
/// more, 0.37 to 2.68 AU), which is plenty for a delay told in minutes.</summary>
public static class Link
{
    /// <summary>The gap between Earth and Mars (AU) a time since they stood on opposite sides of the Sun; it repeats every synodic period.</summary>
    public static double DistanceAu(double sinceConjunctionS, double synodicS, double earthAu, double marsAu)
    {
        double angle = Math.PI + 2 * Math.PI * sinceConjunctionS / synodicS;
        return Math.Sqrt(earthAu * earthAu + marsAu * marsAu - 2 * earthAu * marsAu * Math.Cos(angle));
    }

    /// <summary>The blackout at or after t: when its middle is, in s (the first one's middle, then every synodic period).</summary>
    public static double BlackoutMiddle(double t, double firstS, double periodS, double lengthS)
        => t <= firstS + lengthS / 2 ? firstS : firstS + Math.Ceiling((t - firstS - lengthS / 2) / periodS) * periodS;
}
