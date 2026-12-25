using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

/// <summary>What can be done with whatever is picked: the two keys on its card and the six on the pad, each in its fixed place. A key that cannot be pressed
/// now is grey and its hover says why; a place nothing belongs in is left out. The third row of the pad never changes.</summary>
public sealed partial class Hud
{
    static readonly DeckKey?[] NoKeys = Array.Empty<DeckKey?>();

    /// <summary>The bottom row of the pad: how the world is looked at.</summary>
    static DeckKey[] LookKeys(bool roofsOff, bool ice) => new[]
    {
        new DeckKey("roofs", "Roofs", "R", "Roofs off to see inside, or on. Every game starts with them on", true, roofsOff),
        new DeckKey("camera", "Camera", "Tab", "Camera: at an angle, or from above"),
        new DeckKey("ice", "Ice view", "V", "Ice under the ground your crew have surveyed", true, ice),
    };

    static DeckKey Details(Selection sel, string tip) => new("more", "Details", "M", tip, true, sel.MoreOpen);

    /// <summary>An upgrade or a next tier exists for this kind.</summary>
    bool Improves(ColonySnapshot s, BuildingSnap b) => b.Work == null && (_data.Upgrades.Values.Any(u => u.Fits.Contains(b.Kind)) || Deck.Upgrade(s, _data, b) != null);

    (DeckKey?[] Card, DeckKey?[] Pad) KeysOf(ColonySnapshot s, Selection sel)
    {
        if (sel.Building is { } b)
        {
            bool site = b.Work is { Down: false }, all = sel.Alike > 1, standing = b.Work == null;
            var next = Deck.Upgrade(s, _data, b);
            var card = new DeckKey?[]
            {
                new("upgrades", "Upgrades", "", site ? "First it has to stand" : !Improves(s, b) ? "Nothing better to make of it yet"
                    : next is { } up ? $"Its next tier ({up.To.Name}), and what else can be fitted to it" : Deck.SlotWords(_data, b) is { Length: > 0 } sw ? $"Mars-made parts for this building: slots {sw}" : "Mars-made parts for every building of its kind", Improves(s, b), UpgradesOpen && Improves(s, b)),
                Details(sel, "Every part, flow and store, with the numbers"),
            };
            string many = all ? $"All {sel.Alike}: " : "";
            DeckKey off = Deck.RoomLever(b) is { } room ? new("switch", room.Label, "X", all ? "One room at a time" : room.Tip, room.Can && !all)
                : sel.SwitchedOn is { } on ? new("switch", on ? "Switch off" : "Switch on", "X", sel.OneByOne ? "It makes power: one at a time" : many + (on ? "Switch it off: its parts stop asking" : "Switch it back on"), !sel.OneByOne)
                : new("switch", "Switch off", "X", site ? "It is still being built" : "This one has no switch", false);
            var (tip, can) = standing ? Deck.DismantleLever(s, b, _data) : ("It is coming down already", false);
            return (card, new DeckKey?[]
            {
                off,
                new("alike", "Select similar", "", all ? $"{sel.Alike} picked. Press for this one alone" : $"Select all similar: every {b.Name} on the screen. Switch off and priority then go to all of them", true, all),
                CopyKey(s, b),
                new("up", "Priority up", "PgUp", sel.CanUp ? many + "Power and materials go to it before others of its kind" : Deck.NoBandUp(b), sel.CanUp),
                new("down", "Priority down", "PgDn", sel.CanDown ? many + "Power and materials go to it after others of its kind" : b.BumpedBand == null ? "Life support stays on top" : "It is as far down as it goes", sel.CanDown),
                all ? new("remove", "Take down", "Del", "One at a time: pick it alone first", false)
                    : site ? new("remove", "Cancel site", "Del", "Take the site away: its kit, delivered or in the crew's hands, goes back to the cargo pad")
                    : new("remove", "Take down", "Del", tip, can),
            });
        }
        if (sel.Colonist is { } c)
            return (new DeckKey?[]
            {
                Deck.VehicleOf(s, c) is { } ride ? new("veh:" + ride.Id, ride.Name, "", $"They are aboard the {ride.Name}: pick it, to drive it or send it on a route") : new("tab:crew", "All crew", "", "Everyone's work: the Crew tab"),
                Details(sel, "Everything about them, with the numbers"),
            }, new DeckKey?[]
            {
                new("rest", "Go inside", "I", c.Alive ? "Go inside and rest: they put down their job and rest at home for a while, then back to their day" : "They are dead", c.Alive),
                new("stop", "Stop order", "X", c.HasOrder ? "Stop the order they are on: they put it down and go back to their own day" : "They are on no order of yours", c.Alive && c.HasOrder),
                new("follow", "Follow", "F", "The camera follows them until you pan (WASD or middle drag)", c.Alive, sel.Following),
                new("tab:jobs", "Job order", "J", "Which work they take first: build, haul, operate, repair, dig"),
                Person(-1), Person(+1),
            });
        if (sel.Group is { Count: > 0 } g)
            return (new DeckKey?[] { new("tab:crew", "All crew", "", "Everyone's work: the Crew tab"), null }, new DeckKey?[]
            {
                new("rest", "Go inside", "I", "All of them: go inside and rest a while"),
                new("stop", "Stop orders", "X", "Stop the orders they are on: back to their own day", g.Any(x => x.Alive && x.HasOrder)),
                new("follow", "Follow", "F", "One at a time: pick one of them", false),
                new("tab:jobs", "Job order", "J", "Which work they take first"),
                Person(-1), Person(+1),
            });
        if (sel.Vehicle is { } v)
        {
            var card = new DeckKey?[]
            {
                new("crew:" + v.DriverIndex, "The driver", "", v.DriverIndex >= 0 ? $"Pick {v.DriverName}, who drives it" : "Nobody is at the wheel", v.DriverIndex >= 0),
                new("next:veh", "Next rover", "", s.Vehicles.Count > 1 ? "Pick the next one and go to it" : "It is the only one", s.Vehicles.Count > 1),
            };
            if (sel.Drawing) return (card, new DeckKey?[]
            {
                new("route", "Send route", "Enter", sel.RoutePoints > 0 ? "Send the route you drew: a crew member who does drive work takes the seat and drives it, then home to a pad" : "Draw it first: click or drag over the ground", sel.RoutePoints > 0),
                new("routeundo", "Undo", "⌫", "Take the last step back (a right click does it too)", sel.RoutePoints > 0),
                new("routecancel", "Cancel", "Esc", "Stop drawing; nothing is sent"),
                new("follow", "Follow", "F", "The camera follows it until you pan", true, sel.Following),
                null, null,
            });
            bool radar = v.Radar > 0, surveys = radar && !v.KeepsToTracks;
            string blind = radar ? "It keeps to its tracks" : "It has no ground radar";
            return (card, new DeckKey?[]
            {
                new("survey", "Survey", "I", !surveys ? blind : v.Trip == VehicleTrip.Survey ? "It is out on a survey already"
                    : "Off round the nearest orbital hint nobody has looked at yet, and home again. A colonist who does drive work takes the seat", surveys && v.Trip != VehicleTrip.Survey),
                new("route", "Draw route", "T", (radar ? "Draw a survey route out from the base: its radar maps ice along the way." : "Draw a route for it to drive (no radar: it maps nothing).") + " Click or drag; a right click takes the last step back; a double click, or a click on the base, sends it"),
                new("home", "Come home", "H", v.Docked ? "It is home" : "Drive home now (its own pad, else a free one)", !v.Docked),
                new("follow", "Follow", "F", "The camera follows it until you pan", true, sel.Following),
                new("keepsurvey", "Keep going", "", !surveys ? blind : v.KeepSurvey ? "On: by day it goes round the orbital hints one after the other. Press to stop that"
                    : "Let it go round the orbital hints by itself, one after the other, by day, home between them", surveys, v.KeepSurvey),
                null,
            });
        }
        if (sel.Site is { } known)
        {
            string? no = Deck.SiteRefusal(s, _data, known);
            return (new DeckKey?[]
            {
                new("look", "Look there", "", "The camera goes to it"),
                new("next:site", "Next site", "", s.Sites.Count > 1 ? "Pick the next known site and go to it" : "It is the only one known", s.Sites.Count > 1),
            }, new DeckKey?[]
            {
                new("site:" + known.Id, "Send a rover", "", no ?? "A crew member drives there, works the site on foot and brings home what it holds", no == null),
                known.VehicleId is { } sv ? new("veh:" + sv, "The rover", "", "Pick the rover that is on this trip") : new("", "The rover", "", "No rover is on its way there", false),
                null, null, null, null,
            });
        }
        if (sel.Ship != null) return (new DeckKey?[] { new("look", "Look there", "", "The camera goes to it"), null }, NoKeys);
        return (NoKeys, new DeckKey?[] { null, null, null, null, null, PrintCount >= 0 ? new DeckKey("album", "Photo", "F2", "The photo album") : null });
    }

    static DeckKey Person(int step) => step < 0 ? new("person:-1", "Previous person", ",", "Pick the one before and go to them") : new("person:+1", "Next person", ".", "Pick the next one and go to them");

    /// <summary>One more of the same: its kind in the hand, turned as this one is.</summary>
    DeckKey CopyKey(ColonySnapshot s, BuildingSnap b)
    {
        var def = Deck.CopyOf(_data, b);
        var no = def == null ? "There is only ever the one that came with the lander" : Deck.Lock(s, def.Id) is { } held && s.Tech is { } map ? Deck.LockWords(map, held, _data) : null;
        return new("copy", "Copy", "", no ?? $"Place another {def!.Name}, turned the same way", no == null);
    }
}
