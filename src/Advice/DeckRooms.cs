using MarsColony.Snapshot;

namespace MarsColony.Advice;

/// <summary>Closing a room up and opening it again, the night shift, and how generously the colony lives (Sim/Mothball.cs, Staff.cs; the words only).
/// Ids of the keys: "room:BUILDING", "night:BUILDING", "std:water:-1", "std:food:+1".</summary>
public static partial class Deck
{
    /// <summary>Closed up, or on its way in or out: the room's own line. Null while it is in use.</summary>
    public static string? RoomLine(BuildingSnap b) => b.Room is not { } r ? null : r.Stage switch
    {
        RoomStage.Leaving when r.Then != ComingApart.No => $"{b.Name} coming apart: everyone is leaving first. Open up calls it off",
        RoomStage.Pumping when r.Then != ComingApart.No => string.Format(Inv, "{0} coming apart: its air goes back to the tanks first, {1:0.0} kg to go. Open up calls it off", b.Name, r.LeftKg),
        RoomStage.Leaving => $"{b.Name} closing up: everyone is leaving, then its hatches shut",
        RoomStage.Pumping => string.Format(Inv, "{0} closing up: its air goes back to the tanks, {1:0.0} kg to go", b.Name, r.LeftKg),
        RoomStage.Closed when r.TanksFull => $"{b.Name} closed up: cold, and it draws nothing. Some of its air stays in, the gas tanks are full",
        RoomStage.Closed => $"{b.Name} closed up: cold, and it draws nothing. Its air is in the tanks",
        RoomStage.Opening when r is { New: true, Fill: { } air } => string.Format(Inv, air.RoomKpa < air.SiteKpa * 0.97 ? "{0} is built and fills with air, {1:0}%. {2}" : "{0} is full of air and warms up, then its hatches open", b.Name, FillShare(air) * 100, RefillCost(air)),
        RoomStage.Opening => string.Format(Inv, "{0} opening: filling with air and warming up, {1:0}% of the pressure next door. Its hatches open when both are right", b.Name, Math.Min(1, r.AirShare) * 100),
        _ => null,
    };

    static string RoomWord(RoomStage s) => s switch { RoomStage.Leaving or RoomStage.Pumping => "Closing up", RoomStage.Closed => "Closed up", _ => "Opening" };

    /// <summary>The card's button for a room that can be closed up: what it says, whether it can be pressed, and why not.</summary>
    public static (string Label, string Tip, bool Can)? RoomLever(BuildingSnap b) => b.Room is not { } r || b.Work != null || b.Hole != null || b.Off && r.Stage == RoomStage.InUse ? null
        : r.Stage is not (RoomStage.InUse or RoomStage.Opening) ? ("Open up", "Fill it with air and warm it again, then people go back in. That takes hours", true)
        : r is { Stage: RoomStage.Opening, New: true } ? ("Close up", "Leave it shut for now: the air that went in goes back to the tanks, and it draws nothing. Open it up when you can spare the gas", true)
        : r.BunksLacking > 0 ? ("Close up", $"Not now: {Plural(r.BunksLacking, "colonist")} who sleep{(r.BunksLacking == 1 ? "s" : "")} here would find no free bunk elsewhere", false)
        : ("Close up", "Everyone moves out, its air goes back to the tanks, and it goes cold and draws nothing. " + (b.Beds > 0 ? "Its air machines stop too. " : "") + "Opening it again takes hours", true);

    public static string RoomToast(BuildingSnap b) => RoomLever(b) is not { } l ? $"{b.Name} cannot be closed up" : !l.Can ? l.Tip
        : b.Room is { Stage: RoomStage.Opening, New: true } ? $"{b.Name}: it stays shut, its air goes back to the tanks"
        : b.Room!.Stage is RoomStage.InUse or RoomStage.Opening ? $"{b.Name}: closing up. Everyone moves out, its air goes back to the tanks" : $"{b.Name}: opening. It fills with air and warms up first";

    /// <summary>The card's night shift row, for a plant that stands still without people.</summary>
    static DeckRow? NightRow(BuildingSnap b)
    {
        if (b.OperateSeats <= 0 || b.Care != null) return null;
        bool on = b.NightStaff > 0;
        return new DeckRow(on ? string.Format(Inv, "Night shift: {0} of {1}", b.NightStaffed, b.NightStaff) : "Night shift", "", on && b.NightStaffed < b.NightStaff ? Tone.Notice : Tone.Calm,
            "As many again work here at night, up at 18:00 and to bed at 10:00, so it never stands still. The colony picks who; they are free hands no more")
            { Keys = new[] { new RowKey("night:" + b.Id, on ? "On" : "Off", on ? "Send the night shift back to the day" : "Put a night shift on", true, on) } };
    }

    public static string NightToast(ColonySnapshot s, BuildingSnap b, bool on)
    {
        int want = b.Staff > 0 ? b.Staff : b.OperateSeats, free = FreeHands(s);
        return !on ? $"{b.Name}: no night shift" : free < want ? $"{b.Name}: a night shift of {want} wanted, only {free} free" : $"{b.Name}: a night shift of {want}, {free - want} free hands left";
    }

    static readonly string[] Washing = { "seldom", "daily", "often" }, Meals = { "small", "full", "big" };

    /// <summary>How generously the colony lives: two rows with keys, on the Colony tab.</summary>
    static DeckColumn Standards(ColonySnapshot s)
    {
        DeckRow Row(string name, string what, int level, string[] words, string tip) => new(name, "", Tone.Calm, tip) { Keys = new[]
        {
            new RowKey($"std:{what}:-1", "−", "Live leaner", level > 0), new RowKey("", words[level], "", true, level != 1), new RowKey($"std:{what}:+1", "+", "Live better", level < 2),
        } };
        bool wash = s.Buildings.Any(b => b.UseKind == PlaceUse.Wash && b.Work == null);
        return new DeckColumn("HOW THEY LIVE", new[]
        {
            Row("Wash", "water", s.WaterStandard, Washing, "How often they take a shower. Less saves water for the recycler to clean; more keeps everyone cleaner and happier." + (wash ? "" : " It needs a wash station: there is none yet")),
            Row("Meals", "food", s.FoodStandard, Meals, "Small meals make the food last a third longer and everyone grumble. Big ones cheer them up and use 15% more. Nobody starves on small meals"),
        });
    }

    public static string StandardToast(string what, int level) => what == "water"
        ? level switch { 0 => "Washing: seldom. It saves water, and they get a little grubby", 2 => "Washing: often. Cleaner and happier, more for the recycler to clean", _ => "Washing: about once a sol" }
        : level switch { 0 => "Meals: small. The food lasts a third longer, and they grumble", 2 => "Meals: big. Everyone is happier, the food goes 15% faster", _ => "Meals: full rations" };
}
