using System.Globalization;
using System.IO;
using MarsColony.Host;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>One line of the save list: the slot's key, its name, what it holds (or why it cannot load).</summary>
public sealed record SlotLine(string Slot, string Name, string Detail, bool Exists, bool CanLoad, DateTime SavedUtc);

/// <summary>The save files: three manual slots and the autosave, in the game's user folder (user://saves). The files are the
/// Host's generic saves; this class only names them and lists what they hold.</summary>
public sealed class SaveSlots
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    public const string Autosave = "autosave";
    public static readonly string[] Manual = { "slot1", "slot2", "slot3" };

    public string Folder { get; }

    public SaveSlots(string folder) { Folder = folder; Directory.CreateDirectory(folder); }

    public string PathOf(string slot) => Path.Combine(Folder, slot + ".mcsave");

    public static string NameOf(string slot) => slot == Autosave ? "Autosave" : "Slot " + slot[^1];

    public SlotLine Line(string slot)
    {
        string path = PathOf(slot);
        if (!File.Exists(path)) return new SlotLine(slot, NameOf(slot), slot == Autosave ? "Empty: the game saves here once a sol" : "Empty", false, false, default);
        var info = ColonyHost.ReadInfo(path);
        if (!info.CanLoad) return new SlotLine(slot, NameOf(slot), info.Problem!, true, false, File.GetLastWriteTimeUtc(path));
        return new SlotLine(slot, NameOf(slot), Describe(info), true, true, info.SavedUtc);
    }

    public static string Describe(SaveInfo info)
    {
        double hour = info.LocalHour;
        int sol = TopStrip.CalendarSol(info.Sol, hour);
        string start = info.ScenarioName switch { "start_tight" => "Tight power start", "start_4crew" => "Normal start", var n => n };
        if (info.CrewTarget > 0) start += $" ({info.Crew} colonists)";
        return string.Format(Inv, "{0} · Sol {1} {2:00}:{3:00} · crew {4}/{5} · saved {6:d MMM HH:mm}",
            start, sol, Math.Floor(hour), Math.Floor(hour % 1 * 60), info.Alive, info.Crew, info.SavedUtc.ToLocalTime());
    }

    /// <summary>Every slot, the autosave first.</summary>
    public IReadOnlyList<SlotLine> All() => new[] { Autosave }.Concat(Manual).Select(Line).ToList();

    /// <summary>The newest save that loads: what Continue picks.</summary>
    public SlotLine? Newest() => All().Where(l => l.CanLoad).OrderByDescending(l => l.SavedUtc).FirstOrDefault();
}
