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
    static DeckKey[] LookKeys(RoofsAre roofs, bool ice) => new[]
    {
        new DeckKey("roofs", ConsoleLook.Roofs[(int)roofs].Label, "R", ConsoleLook.Roofs[(int)roofs].Tip, true, roofs != RoofsAre.Auto),
        new DeckKey("camera", "Camera", "Tab", "Camera: at an angle, or from above"),
        new DeckKey("ice", "Ice view", "V", "Ice under the ground your crew have surveyed", true, ice),
    };

    static DeckKey Details(Selection sel, string tip) => new("more", "Details", "M", tip, true, sel.MoreOpen);

    (DeckKey?[] Card, DeckKey?[] Pad) KeysOf(ColonySnapshot s, Selection sel)
    {
        if (sel.Building is { } b)
        {
            bool site = b.Work is { Down: false }, all = sel.Alike > 1, standing = b.Work == null;
            var picked = sel.Many is { Count: > 1 } more ? more : new[] { b };
            var details = Details(sel, "Every part, flow and store, with the numbers");
            var look = standing && !all ? Deck.CheckLever(s, _data, b) : default;
            var card = look.Tip == null ? new DeckKey?[] { details } : new DeckKey?[] { details, new("check:@" + b.Id, "Check", "", look.Tip, look.Can, look.Due) };
            if (site && !all && b.Work is { MoveFrom: not null, CanResite: var open }) card = new DeckKey?[] { details, new("resite:" + b.Id, "Another spot", "", open ? "Its crates are not here yet: pick another spot, and the move goes on. What was levelled here is left behind" : "Its crates are here already", open) };
            string many = all ? $"All {sel.Alike}: " : "";
            DeckKey off = Deck.RoomLever(b) is { } room && picked.All(x => Deck.RoomLever(x) != null) ? new("switch", room.Label, "X", all ? $"{many}{(room.Label == "Open up" ? "fill them with air again" : "everyone moves out, as far as there are bunks elsewhere")}" : room.Tip, room.Can || all)
                : sel.SwitchedOn is { } on ? new("switch", on ? "Power on" : "Power off", "X", many + (on ? "It is on. Press to switch it off: the parts stop asking for anything" : "It is off. Press to switch it back on")) { On = on }
                : new("switch", "Switch off", "X", "This one has no switch", false);
            if (b.Work != null)
            {
                // it has nothing to switch yet: its place in the queue instead
                var (lit, may, says) = Deck.FirstKey(picked);
                off = new("first", site ? "Build first" : "Do first", "F", many + says, may, lit);
            }
            var (tip, can) = all && standing ? (many + "take them down. You see what comes back before you say yes", Deck.CanDismantle(s, picked).Count > 0) : standing ? Deck.DismantleLever(s, b, _data) : ("It is coming down already", false);
            return (card, new DeckKey?[]
            {
                off,
                new("alike", "Select all similar", "2x click", all ? $"{sel.Alike} picked. Press for this one alone" : $"Every {b.Name}{(site ? " site" : "")} on the screen, as a double click on it does. Every key then goes to all of them; Shift and a click adds one", true, all),
                CopyKey(s, b),
                new("up", "Priority up", "PgUp", sel.CanUp ? many + (b.Work != null ? "Up the building queue, past the sites you did not move, and power, materials and people go to it before them" : "One priority up: power, materials and people go to it sooner, and it runs further down the battery") : Deck.NoBandUp(s, b), sel.CanUp),
                new("down", "Priority down", "PgDn", sel.CanDown ? many + (b.Work != null ? "Down the building queue, behind the sites you did not move, and power, materials and people go to it after them" : "One priority down: power, materials and people go to others first, and it rests sooner when the battery runs low") : b.BumpedBand == null ? "Life support stays on top" : "It is as far down as it goes", sel.CanDown),
                site ? new("remove", all ? "Cancel sites" : "Cancel site", "Del", many + (all ? "take the sites away" : "Take the site away") + ": its kit, delivered or in the crew's hands, goes back to the cargo pad. Ctrl+Z lays it out again")
                    : b.Work != null ? new("remove", all ? "Keep them" : "Keep it", "Del", many + Deck.KeepTip(_data, b))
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
                new("stop", "Stop", "X", c.HasOrder ? "Stop the order they are on: they put it down and go back to their own day" : c.CanStop ? "Stop what they are doing: they put it down and leave that job till they have slept" : "They are not at work", c.CanStop),
                new("follow", "Follow", "F", "The camera follows them until you pan (WASD or middle drag)", c.Alive, sel.Following),
                GoHere(c.Alive && !c.Child),
                new("tab:jobs", "Jobs", "J", "Which work they take first: build, haul, operate, repair, dig. The next one is on the dot key, the one before on the comma"),
                new("dayoff:" + c.Index, "Day off", "", double.IsNaN(c.OffTillS) ? "Off till the next morning: they rest, eat and wash. Given in the evening, it is all of tomorrow" : "They have the day off. Press to call them back to work", c.Alive && !c.Child, !double.IsNaN(c.OffTillS)),
            });
        if (sel.Group is { Count: > 0 } g)
            return (new DeckKey?[] { new("tab:crew", "All crew", "", "Everyone's work: the Crew tab"), null }, new DeckKey?[]
            {
                new("rest", "Go inside", "I", "All of them: go inside and rest a while"),
                new("stop", "Stop", "X", "Stop what they are doing, your orders and their own picks: back to their own day", g.Any(x => x.CanStop)),
                new("follow", "Follow", "F", "One at a time: pick one of them", false),
                GoHere(g.Any(x => x.Alive && !x.Child)),
                new("tab:jobs", "Jobs", "J", "Which work they take first"),
                new("dayoff:-1", "Day off", "", "All of them: off till the next morning", g.Any(x => x.Alive && double.IsNaN(x.OffTillS))),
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
                new("survey", radar ? "Look for ice" : "Survey", "I", !surveys ? blind : v.Trip == VehicleTrip.Survey ? "It is out looking for ice already. Right click: it goes on by itself, spot after spot"
                    : (v.WaitsForNext ? "It is dark: planned now, it leaves at first light. " : "") + "Off round the nearest orbital hint nobody has looked at yet, and home again. A colonist who does drive work takes the seat. Right click: it goes on by itself, spot after spot; right click again stops that", surveys && v.Trip != VehicleTrip.Survey, surveys && v.KeepSurvey, surveys ? "auto:survey:" + v.Id : null),
                new("route", "Draw route", "T", (radar ? "Draw a survey route out from the base: its radar maps ice along the way." : "Draw a route for it to drive (no radar: it maps nothing).") + " Click or drag; a right click takes the last step back; a double click, or a click on the base, sends it"),
                v.Docked && v.Trip != VehicleTrip.None && !v.Moving ? new("home", "Stay home", "H", "Call off the trip it waits to go on") : new("home", "Come home", "H", v.Docked ? "It is home" : "Drive home now (its own pad, else a free one)", !v.Docked),
                new("follow", "Follow", "F", "The camera follows it until you pan", true, sel.Following),
                null,
                null,
            });
        }
        if (sel.Ice is { } ice)
        {
            var next = Deck.NextOnIce(s, _data, ice);
            return (new DeckKey?[]
            {
                next is { Verb.Length: > 0 } ? new(next.Press ?? "", next.Verb, "", next.Why, next.Press != null, next.AutoOn, next.Auto) : null,
                new("look", "Look there", "", "The camera goes to it"),
            }, ice.Find is { } hf && s.HuntFor(hf) is { } hunt && hunt.Deposit == hf.Index
                ? new DeckKey?[] { new("calloff:" + hf.Index, "Call it off", "", "Nobody goes there any more till you say so. Who is out there finishes the hole they are at"), null, null, null, null, null } : NoKeys);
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
                new("site:" + known.Id, "Send a rover", "", no ?? (Deck.SiteVehicle(s, _data, known) == null ? "Too late today: it leaves at first light. " : "") + "A crew member drives there, works the site on foot and brings home what it holds", no == null),
                known.VehicleId is { } sv ? new("veh:" + sv, "The rover", "", "Pick the rover that is on this trip") : new("", "The rover", "", "No rover is on its way there", false),
                null, null, null, null,
            });
        }
        if (sel.Ship != null || sel.Capsule != null) return (new DeckKey?[] { new("look", "Look there", "", "The camera goes to it"), null }, NoKeys);
        var t = Tools;
        var round = Deck.CheckAllLever(s, _data);
        int dusty = s.CleaningsOpen, troubles = Deck.Troubles(Needs).Count;
        bool loose = troubles == 0 && Needs.Any(n => n.Tone >= Tone.Warning);   // trouble with no place to go to: his list has it
        return (NoKeys, new DeckKey?[]
        {
            new("undo", "Undo", "Ctrl Z", t.Undo != null ? $"Take back the last one: {t.Undo}. Press again for the one before it" : "Nothing placed or called off yet", t.Undo != null),
            new("cancelsites", "Cancel sites", "drag", t.Sites == 0 ? "No site is waiting or being built" : $"Then drag a box over the sites to call off ({Plural(t.Sites, "site")} now), or click one. Shift: more than one box", t.Sites > 0 || t.Cancelling, t.Cancelling),
            Deck.Cleaners(s).Count is var wiping and > 0 ? new("clean", "Stop cleaning", "", $"Call it off: {Plural(wiping, "colonist")} at it now. Nobody takes it up by themselves till they have slept") :
            new("clean", "Clean panels", "", dusty == 0 ? "No panel is dusty enough to be worth the walk" : $"Send whoever is free to wipe the dust off {Plural(dusty, "panel")} now", dusty > 0),
            new("trouble", "Next trouble", "", troubles > 0 ? $"Go to the next thing that needs you ({troubles} now)" : loose ? "What is wrong has no place to go to: HALE-9's list says what it is" : "No trouble anywhere", troubles > 0 || loose),
            new("idle", "Idle crew", "", t.Idle > 0 ? $"Pick everyone with nothing to do ({t.Idle} now): a right click then gives them all a job" : "Nobody is free now", t.Idle > 0),
            new("check:all", "Check-up", "", round.Tip, round.Can, round.Due),   // the photo album is in the Log tab and on F2
        });
    }

    /// <summary>The right click, from the pad.</summary>
    DeckKey GoHere(bool can) => new("gohere", "Go here", "right click", can ? "Then click where to: the ground, a site, a plant, the pad. A right click there does the same at once" : "They cannot be sent anywhere", can, Tools.GoHere);

    static string Plural(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

    /// <summary>One more of the same: its kind in the hand, turned as this one is.</summary>
    DeckKey CopyKey(ColonySnapshot s, BuildingSnap b)
    {
        var def = Deck.CopyOf(_data, b);
        var no = def == null ? "There is only ever the one that came with the lander" : Deck.Lock(s, def.Id) is { } held && s.Tech is { } map ? Deck.LockWords(map, held, _data) : null;
        return new("copy", "Copy", "Ctrl C", no ?? $"Place another {def!.Name}, turned the same way", no == null);
    }
}
