using MarsColony.Core.Radiation;
using MarsColony.Core.Readouts;
using MarsColony.Core.Simulation;

namespace MarsColony.Game.View;

/// The pictures of what a colonist is doing. Dot is the fallback for an activity the table does not know.
public enum ActivityPicture { Dot, Walker, Bed, Chair, ForkAndKnife, Hammer, Wrench, Flask, Clipboard, Rover, Hourglass, Cross }

/// An activity's look: its picture, the colour of the chip behind it (white ink on it), and the word for its tooltip.
public readonly record struct ActivityLook(ActivityPicture Picture, (float R, float G, float B) Colour, string Word);

/// The one table from an <see cref="Activity"/> to its look, and the pictures themselves, free of the engine so the tests compile them (Category CrewCard).
public static class ActivityGlyphs
{
    public const int ChipPx = 32;
    public const float Units = GlyphTable.Units;

    private const float Half = 1f, Fine = 0.8f, Heavy = 1.7f;   // half widths: the set's 2-unit line, the fork's tines, the bold cross and wrench shaft

    private static readonly (float, float, float) Work = (0.70f, 0.40f, 0.08f), Study = (0.09f, 0.47f, 0.57f), Rest = (0.29f, 0.31f, 0.68f), Food = (0.18f, 0.50f, 0.24f), Move = (0.36f, 0.40f, 0.48f), Stop = (0.76f, 0.15f, 0.14f);

    private static readonly Dictionary<Activity, ActivityLook> Table = new()
    {
        [Activity.Resting] = new(ActivityPicture.Chair, Rest, "resting"),
        [Activity.Sleeping] = new(ActivityPicture.Bed, Rest, "sleeping"),
        [Activity.Working] = new(ActivityPicture.Wrench, Work, "working"),
        [Activity.Building] = new(ActivityPicture.Hammer, Work, "building"),
        [Activity.Researching] = new(ActivityPicture.Flask, Study, "researching"),
        [Activity.Checking] = new(ActivityPicture.Clipboard, Study, "checking"),
        [Activity.Eating] = new(ActivityPicture.ForkAndKnife, Food, "eating"),
        [Activity.Walking] = new(ActivityPicture.Walker, Move, "walking"),
        [Activity.Driving] = new(ActivityPicture.Rover, Move, "driving"),
        [Activity.Wandering] = new(ActivityPicture.Hourglass, Move, "waiting"),   // the sim sets it only when a colonist is stuck or waiting with nothing to do
        [Activity.Dead] = new(ActivityPicture.Cross, Stop, "dead"),
    };

    private static readonly ActivityLook Unknown = new(ActivityPicture.Dot, Move, "");

    public static ActivityLook Of(Activity activity) => Table.GetValueOrDefault(activity, Unknown);

    public static float[] Coverage(ActivityPicture picture, int px)
    {
        const int samples = 4;
        var cover = new float[px * px];
        for (int py = 0; py < px; py++)
            for (int qx = 0; qx < px; qx++)
            {
                int hits = 0;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                        if (Ink(picture, (qx + (sx + 0.5f) / samples) / px * Units, (py + (sy + 0.5f) / samples) / px * Units)) hits++;
                cover[py * px + qx] = hits / (float)(samples * samples);
            }
        return cover;
    }

    public static byte[] Rgba(ActivityPicture picture, int px)
    {
        var cover = Coverage(picture, px);
        var bytes = new byte[px * px * 4];
        for (int i = 0; i < cover.Length; i++)
        {
            bytes[i * 4] = bytes[i * 4 + 1] = bytes[i * 4 + 2] = 255;
            bytes[i * 4 + 3] = (byte)MathF.Round(cover[i] * 255);
        }
        return bytes;
    }

    private static bool Line(float x, float y, float half, params (float X, float Y)[] path)
    {
        for (int i = 1; i < path.Length; i++)
            if (GlyphTable.Segment(x, y, path[i - 1].X, path[i - 1].Y, path[i].X, path[i].Y) <= half) return true;
        return false;
    }

    private static bool Solid(float x, float y, params (float X, float Y)[] corners) => GlyphTable.Polygon(corners, x, y) <= 0;


    private static bool Ink(ActivityPicture picture, float x, float y)
    {
        switch (picture)
        {
            case ActivityPicture.Walker:   // a figure in mid stride
                return GlyphTable.Circle(x, y, 13.5f, 4.6f, 2.4f) <= 0
                    || Line(x, y, Half, (12.5f, 9f), (10.8f, 14.2f))
                    || Line(x, y, Half, (7.5f, 12.5f), (9.4f, 9.6f), (12.5f, 9f), (15f, 11.6f), (18f, 12.4f))
                    || Line(x, y, Half, (10.8f, 14.2f), (14.8f, 16.6f), (15.8f, 21f))
                    || Line(x, y, Half, (10.8f, 14.2f), (9.2f, 18f), (5.4f, 21f));
            case ActivityPicture.Bed:      // a bed from the side, the pillow at the head, with a Z over it
                return Line(x, y, Half, (3.5f, 10.5f), (3.5f, 20.5f))
                    || Line(x, y, Half, (3.5f, 17.5f), (20.5f, 17.5f))
                    || Line(x, y, Half, (20.5f, 13.5f), (20.5f, 20.5f))
                    || Line(x, y, Half, (11f, 13.5f), (20.5f, 13.5f))
                    || GlyphTable.RoundRect(x, y, 5.5f, 12f, 4.5f, 3.6f, 1.2f) <= 0
                    || Line(x, y, Half, (11.5f, 3.5f), (18f, 3.5f), (11.5f, 9.5f), (18f, 9.5f));
            case ActivityPicture.Chair:    // a chair from the side: leaning back, seat, two legs
                return Line(x, y, Half, (6.5f, 3.5f), (8.5f, 13.5f))
                    || Line(x, y, Half, (8.5f, 13.5f), (18f, 13.5f))
                    || Line(x, y, Half, (8.5f, 13.5f), (6.8f, 20.5f))
                    || Line(x, y, Half, (17f, 13.5f), (18.2f, 20.5f));
            case ActivityPicture.ForkAndKnife:
                return Line(x, y, Fine, (4.6f, 3.5f), (4.6f, 9.5f)) || Line(x, y, Fine, (8f, 3.5f), (8f, 9.5f)) || Line(x, y, Fine, (11.4f, 3.5f), (11.4f, 9.5f))
                    || Line(x, y, Half, (4.6f, 9.5f), (6f, 12.5f), (10f, 12.5f), (11.4f, 9.5f))
                    || Line(x, y, Half, (8f, 12.5f), (8f, 20.5f))
                    || Line(x, y, Half, (16.5f, 3.5f), (16.5f, 20.5f))
                    || Solid(x, y, (16.5f, 3f), (20.5f, 8f), (20.5f, 13.5f), (16.5f, 13.5f));
            case ActivityPicture.Hammer:   // a hammer leaning the other way from the spanner: a square head, a long handle
                float along = ((x - 9f) + (y - 8f)) / MathF.Sqrt(2f), across = ((x - 9f) - (y - 8f)) / MathF.Sqrt(2f);
                return (MathF.Abs(along) <= 3f && MathF.Abs(across) <= 7f) || Line(x, y, Heavy, (10f, 9f), (19.5f, 19.5f));
            case ActivityPicture.Wrench:   // a spanner on the diagonal, its jaw open at the top right
                if (MathF.Abs((x - 16.6f) - (7.4f - y)) <= 2.2f && (x - 16.6f) + (7.4f - y) >= -0.6f) return false;   // the jaw's slot
                return GlyphTable.Circle(x, y, 16.6f, 7.4f, 5f) <= 0 || Line(x, y, Heavy, (14f, 10f), (5f, 19f));
            case ActivityPicture.Flask:    // a conical flask with liquid in it
                return Line(x, y, Half, (9f, 3.5f), (15f, 3.5f))
                    || Line(x, y, Half, (10.4f, 3.5f), (10.4f, 9f), (4.5f, 20.5f), (19.5f, 20.5f), (13.6f, 9f), (13.6f, 3.5f))
                    || Solid(x, y, (8.4f, 14.5f), (15.6f, 14.5f), (19.5f, 20.5f), (4.5f, 20.5f));
            case ActivityPicture.Clipboard: // a clipboard with a tick
                return MathF.Abs(GlyphTable.RoundRect(x, y, 5f, 5f, 14f, 16.5f, 2f)) <= Half
                    || GlyphTable.RoundRect(x, y, 8.5f, 2.5f, 7f, 4.5f, 1f) <= 0
                    || Line(x, y, Half, (8.6f, 13.8f), (11f, 16.6f), (15.6f, 10.8f));
            case ActivityPicture.Rover:    // a rover from the side: cab and bonnet on two wheels, with an aerial
                return GlyphTable.Circle(x, y, 7.5f, 18.2f, 3f) <= 0 || GlyphTable.Circle(x, y, 17f, 18.2f, 3f) <= 0
                    || Line(x, y, Half, (3f, 13.5f), (3f, 7.5f), (13.5f, 7.5f), (16.5f, 10.5f), (21f, 10.5f), (21f, 13.5f), (3f, 13.5f))
                    || Line(x, y, Half, (6.5f, 7.5f), (6.5f, 3.6f)) || GlyphTable.Circle(x, y, 6.5f, 3.4f, 1.6f) <= 0;
            case ActivityPicture.Hourglass:
                return Line(x, y, Half, (5.5f, 3.5f), (18.5f, 3.5f)) || Line(x, y, Half, (5.5f, 20.5f), (18.5f, 20.5f))
                    || Line(x, y, Half, (7.5f, 3.5f), (7.5f, 6.5f), (11f, 12f), (7.5f, 17.5f), (7.5f, 20.5f))
                    || Line(x, y, Half, (16.5f, 3.5f), (16.5f, 6.5f), (13f, 12f), (16.5f, 17.5f), (16.5f, 20.5f))
                    || Solid(x, y, (12f, 15f), (15.4f, 20.5f), (8.6f, 20.5f));
            case ActivityPicture.Cross:
                return Line(x, y, Heavy, (5.5f, 5.5f), (18.5f, 18.5f)) || Line(x, y, Heavy, (18.5f, 5.5f), (5.5f, 18.5f));
            default:
                return GlyphTable.Circle(x, y, 12f, 12f, 3.5f) <= 0;
        }
    }
}

/// What one square of the crew card shows.
public sealed record CrewFace(string Initial, string NameRole, string State, bool Lab, ActivityLook Look, CardTone Tone, CardChrome Chrome, bool Selected, string Tooltip, string HealthTip, string RadiationTip, CardTone RadiationTone, string Role, string Name = "");

/// The crew card's rules, free of the engine (Category CrewCard): what a square says, and how many fit across.
public static class CrewRules
{
    public const float SquareMinPx = 92, SquareGapPx = 8;   // about 100 px, so the right column takes three across even with its scrollbar (handoff/rover-command)

    public const int PersonalCrewMax = 8;

    public static CardTone Tone(Activity activity, double health) => activity == Activity.Dead ? CardTone.Critical : CardRules.Health(health);

    public static CardTone Tone(MissingTone tone) => tone switch
    {
        MissingTone.Critical => CardTone.Critical,
        MissingTone.Warning => CardTone.Warning,
        MissingTone.Notice => CardTone.Neutral,
        _ => CardTone.Ok,
    };

    public static string HealthTip(double health, IReadOnlyList<MissingLine>? missing) =>
        string.Join("\n", new[] { $"Health {health * 100:0}%" }.Concat((missing ?? []).Select(m => m.Text)));

    public static CrewFace Face(ColonistStatus c, double health, int? selected, IReadOnlyList<MissingLine>? missing = null)
    {
        var tone = CardRules.Worst([Tone(c.Activity, health), .. (missing ?? []).Select(m => Tone(m.Tone))]);
        string state = PlainWords.Of(c.DoingLine);   // "Checking battery bank 1", not the raw id
        var (radiationTip, radiationTone) = Radiation(c.Radiation);
        return new CrewFace(c.Name.Length > 0 ? c.Name[..1].ToUpperInvariant() : "?", CardRules.Caps($"{c.Name} · {c.Role}"), state, c.Lab, ActivityGlyphs.Of(c.Activity), tone, CardRules.Chrome(tone), c.Index == selected,
            Tip(c), HealthTip(health, missing), radiationTip, radiationTone, c.Role, c.Name);
    }

    public static (CardTone Tone, bool Trouble) Glance(ColonistStatus c, double health, MissingTone worstMissing)
    {
        var tone = (CardTone)Math.Max((int)Tone(c.Activity, health), (int)Tone(worstMissing));   // CardRules.Worst of the two: the lines' tones top out at their worst
        return (tone, tone >= CardTone.Warning || Radiation(c.Radiation).Tone >= CardTone.Warning);   // NeedsAttention's rule
    }

    public static (string Tip, CardTone Tone) Radiation(RadiationLevel level) => level switch
    {
        RadiationLevel.Severe => ("Radiation: severe", CardTone.Critical),
        RadiationLevel.Prodrome => ("Radiation: prodrome (radiation sickness)", CardTone.Warning),
        _ => ("Radiation: well", CardTone.Ok),
    };

    public static string Tip(ColonistStatus c) => $"{c.Name}, {c.Role}{(c.Lab ? " · lab" : "")}: {PlainWords.Of(c.DoingLine)}{DayTip(c)}";

    private static string DayTip(ColonistStatus c) => c.Day == null ? "" : "\nDay: " + c.Day;

    public const float ChipMinPx = 100, ChipGapPx = 6;
    public static int ChipColumns(float widthPx) => Math.Clamp((int)((widthPx + ChipGapPx) / (ChipMinPx + ChipGapPx)), 1, 3);

    public static string RoomOf(ColonistStatus c)
    {
        if (c.Inside is not { Length: > 0 } id) return "Outside";
        string words = id.Replace('_', ' ');
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    public static bool NeedsAttention(CrewFace face) => face.Tone >= CardTone.Warning || face.RadiationTone >= CardTone.Warning;

    public static string Footer(IEnumerable<ColonistStatus> crew, int? selected) =>
        crew.Where(c => c.Index == selected).Select(c => $"{c.Name}, {c.Role} · {c.DoingLine}{(c.Day == null ? "" : " · " + c.Day)}").FirstOrDefault() ?? "Click a square to select";

}

/// What one vehicle chip of the Vehicles section shows: its name, the driver and the status in plain words, its tone and chrome.
public sealed record VehicleFace(string Name, string Driver, string Status, CardTone Tone, CardChrome Chrome, string Tooltip);

/// The Vehicles section's rules, free of the engine (Category RoverCommand): what a chip says, and that a critical one is flagged as a crew square is.
public static class VehicleRules
{
    public static VehicleFace Face(VehicleChip v, string? driverName, CardTone tone)
    {
        string driver = v.Driverless ? "driverless" : driverName ?? "no driver";
        string status = v.Doing.Length > 0 ? char.ToUpperInvariant(v.Doing[0]) + v.Doing[1..] : "Parked";
        string click = v.Driverless ? "Click to select it, double click to look at it: it takes its own jobs." : "Click to select it and open its commands.";
        return new VehicleFace(v.Name, driver, status, tone, CardRules.Chrome(tone), $"{v.Name} · {driver} · {v.Doing}. {click}");
    }
}
