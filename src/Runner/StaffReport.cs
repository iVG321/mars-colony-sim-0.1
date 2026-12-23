using System.Globalization;
using MarsColony.Snapshot;

namespace MarsColony.Runner;

/// <summary>--workers: who works where, looked at once a sim hour: each building's workers by day (7 to 21 h) against its places, its care,
/// the player's number, and how many of the crew had no place. Then what the grown crew's sol went on, day and night: hours a head on their
/// feet, and at each thing they do once they are there.</summary>
static class StaffReport
{
    static readonly Dictionary<string, (double At, int Places, double Care, double LowCare, int N, int Staff)> Of = new(StringComparer.Ordinal);
    static double _free; static int _hours, _crew;
    static readonly Dictionary<string, double> Doing = new(StringComparer.Ordinal);
    static double _heads;

    public static void Look(ColonySnapshot s)
    {
        foreach (var c in s.Colonists)
        {
            if (!c.Alive || c.Child) continue;
            _heads++;
            bool onFeet = c.T1 > c.T0 && s.TimeS > c.T0 && s.TimeS < c.T1 && c.Doing is not (CrewDoing.Sleeping or CrewDoing.Driving);
            string key = onFeet ? "on their feet" : c.Doing.ToString();
            Doing[key] = Doing.GetValueOrDefault(key) + 1;
        }
        if (s.LocalHour is < 7 or >= 21) return;
        _hours++; _crew = s.Crew.Alive;
        foreach (var b in s.Buildings)
        {
            if (b.OperateSeats <= 0 || b.Work != null) continue;
            string key = b.Name + (b.Staff >= 0 ? " (" + b.Id + ")" : "");
            var v = Of.GetValueOrDefault(key, (0, 0, 0, 1, 0, -1));
            double care = b.Care?.Level ?? double.NaN;
            Of[key] = (v.At + b.Operating, v.Places + b.OperateSeats, v.Care + care, double.IsNaN(care) ? v.LowCare : Math.Min(v.LowCare, care), v.N + 1, b.Staff);
        }
        _free += s.Colonists.Count(c => c.Alive && c.Job is not CrewJob.Operate);
    }

    public static void Say()
    {
        var inv = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Format(inv, "  workers by day: {0} crew, {1:0.0} of them not at a workplace", _crew, _free / Math.Max(1, _hours)));
        foreach (var (name, v) in Of.OrderBy(k => k.Key, StringComparer.Ordinal))
            Console.WriteLine(string.Format(inv, "    {0,-28} {1:0.00} of {2:0.0} places{3}{4}", name, v.At / Math.Max(1, _hours), v.Places / (double)Math.Max(1, _hours),
                double.IsNaN(v.Care) ? "" : string.Format(inv, ", care {0:0}% (lowest {1:0}%)", v.Care / v.N * 100, v.LowCare * 100), v.Staff >= 0 ? $", number {v.Staff}" : ", auto"));
        Console.WriteLine("  a sol's hours a head: " + string.Join(", ", Doing.OrderByDescending(d => d.Value).Select(d => string.Format(inv, "{0} {1:0.00}", d.Key, d.Value / Math.Max(1, _heads) * 24))));
        Of.Clear(); _free = 0; _hours = 0; Doing.Clear(); _heads = 0;
    }
}
