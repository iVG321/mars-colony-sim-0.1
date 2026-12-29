using System.Text.Json;
using System.Text.Json.Nodes;
using MarsColony.Data;
using MarsColony.Sim;

namespace MarsColony.Economy;

/// <summary>
/// The colony timeline (Ivo, 2026-12-28: "a complete visual of where everything unlocks and runs and I can play with the raw values there and then"): writes one offline page
/// with the game's numbers in it. The flows, the sun, the wind and the generators come from the sim's own rate functions (Sim/Rates.cs) and the rest is read out of data/ as it
/// stands, so the page has no numbers of its own. How the colony lives through them is a quick estimate in timeline.js, not the game's solver: timeline-notes.md says how far off.
/// </summary>
static class Timeline
{
    const int Slots = 48, SolStep = 10, LastSol = 200;   // half hours; the sky is sampled every ten sols

    public static string Json(string dataDir, string planPath)
    {
        var d = Loader.Load(dataDir);
        JsonNode Raw(params string[] at) => Plain(JsonNode.Parse(File.ReadAllText(Path.Combine(new[] { dataDir }.Concat(at).ToArray()))))!;
        double solH = d.Law("sol_length") / 3600;
        var hours = Enumerable.Range(0, Slots).Select(i => 24 * (i + 0.5) / Slots).ToArray();
        var sols = Enumerable.Range(0, LastSol / SolStep + 1).Select(i => i * SolStep).ToArray();
        double gust = 1.3;
        var events = Raw("events.json");
        if (events["dust_storms"] is JsonArray { Count: > 0 } st && st[0]!["peak_wind"] is { } pw) gust = pw.GetValue<double>();

        var tech = Raw("tech.json"); var earth = Raw("earth.json"); var spine = Raw("spine.json"); var crew = Raw("crew.json"); var upgrades = Raw("upgrades.json");
        var kinds = new JsonObject();
        foreach (var file in Directory.GetFiles(Path.Combine(dataDir, "buildings"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var raw = Raw("buildings", Path.GetFileName(file));
            foreach (var (id, b) in raw.AsObject())
            {
                if (b is not JsonObject || !d.Buildings.TryGetValue(id, out var def) || def.Unlock == "dummy" || id.StartsWith("dummy", StringComparison.Ordinal) || def.Parts.All(p => p.Type == PartType.Conduit)) continue;
                var h = b["header"]!;
                var cost = new JsonObject(); double crewHours = 0, people = 1, tools = 0, kit = 0;
                foreach (var (k, v) in (h["build_cost"] as JsonObject ?? new JsonObject()))
                {
                    if (v is not JsonValue n || !n.TryGetValue(out double x)) continue;
                    switch (k)
                    {
                        case "crew_hours": crewHours = x; break;
                        case "crew": people = x; break;
                        case "power_kw": tools = x; break;
                        case "kit_kg": kit = x; break;
                        default: if (k.EndsWith("_kg", StringComparison.Ordinal)) cost[k[..^3]] = x; break;
                    }
                }
                var convs = new JsonArray(); var stores = new JsonObject(); JsonObject? gen = null;
                double seats = 0, bunks = 0, volume = 0, ua = 0, heater = 0, placeKw = 0, kwh = 0, chargeKw = 0, capKwhK = 0; string? seatOf = null;
                string family = Path.GetFileNameWithoutExtension(file);
                foreach (var p in def.Parts)
                    switch (p.Type)
                    {
                        case PartType.Converter:
                        {
                            var (ins, outs) = Rates.ConverterFlows(d, p);
                            JsonObject Flows(IEnumerable<Flow> fs)
                            {
                                var o = new JsonObject();
                                foreach (var f in fs) if (f.Resource != null) o[f.Resource] = Round((o[f.Resource]?.GetValue<double>() ?? 0) + f.PerSecond * (f.Resource == "power" ? 1e-3 : 3600));
                                return o;
                            }
                            convs.Add(new JsonObject { ["name"] = p.Name ?? def.Name, ["law"] = p.Law, ["band"] = p.Band ?? spine["family_band"]?[family]?.GetValue<string>() ?? "industry", ["in"] = Flows(ins), ["out"] = Flows(outs) });
                            break;
                        }
                        case PartType.Generator:
                            // its output over a sol in clear air and at a storm's full wind; the sun's part is multiplied by the sky in the page
                            gen = new JsonObject { ["law"] = p.Law };
                            if (p.Law == "solar") gen["kw_per_sun"] = Rates.GeneratorW(d, def, p, 1000, 0) / 1e6;
                            else if (p.Law == "fission") gen["kw"] = Round(Rates.GeneratorW(d, def, p, 0, 0) / 1000);
                            else { gen["kw"] = Arr(hours.Select(x => Rates.GeneratorW(d, def, p, 0, Rates.WindMast(d, x)) / 1000)); gen["kw_storm"] = Arr(hours.Select(x => Rates.GeneratorW(d, def, p, 0, Rates.WindMast(d, x) * gust) / 1000)); }
                            break;
                        case PartType.Store when p.Resource == "power": kwh += p.Need("capacity_kwh"); chargeKw += p.Get("charge_kw", 0); break;
                        case PartType.Store when p.Resource != null: stores[p.Resource] = p.Get("capacity_kg", p.Get("capacity", 1e9)); break;
                        case PartType.WorkSeat when p.Serves == "operate": seats = p.Need("seats"); seatOf = p.Of; break;
                        case PartType.Place when p.Serves == "sleep": bunks += p.Need("seats"); placeKw += p.Get("power_kw", 0); break;
                        case PartType.AirVolume: volume += p.Need("volume_m3"); break;
                        case PartType.Heat when !p.Num.ContainsKey("thermal_ratio") && p.Serves == null: ua = Rates.WallUA(d, def, p); heater = p.Need("heater_kw"); capKwhK = p.Need("heat_capacity_mj_k") / 3.6; break;
                        case PartType.Heat when gen != null && p.Num.ContainsKey("thermal_ratio"): gen["heat_ratio"] = p.Need("thermal_ratio") - 1; break;
                    }
                var k1 = new JsonObject
                {
                    ["name"] = def.Name, ["family"] = family, ["blurb"] = h["blurb"]?.DeepClone(), ["node"] = def.Unlock, ["upgrades"] = h["upgrades"]?.DeepClone(),
                    ["cost"] = cost, ["kit_kg"] = kit, ["crew_hours"] = crewHours, ["crew"] = people, ["tools_kw"] = tools, ["conv"] = convs, ["store"] = stores,
                    ["seats"] = seats, ["bunks"] = bunks, ["volume_m3"] = volume, ["ua_w_k"] = Round(ua), ["heater_kw"] = heater, ["cap_kwh_k"] = Round(capKwhK), ["place_kw"] = placeKw, ["kwh"] = kwh, ["charge_kw"] = chargeKw,
                };
                if (gen != null) k1["gen"] = gen;
                if (seatOf != null) k1["seat_of"] = seatOf;
                double? price = d.Earth.Catalogue.TryGetValue("kit:" + id, out var item) ? item.Price : null;
                if (earth["depot"]?["stock"]?["kit:" + id]?["price"] is { } dp) price = dp.GetValue<double>();
                if (price != null) k1["price"] = price;
                kinds[id] = k1;
            }
        }

        var root = new JsonObject
        {
            ["sol_h"] = solH, ["slots"] = Slots, ["sky_step"] = SolStep,
            ["sun_w"] = new JsonArray(sols.Select(s => (JsonNode)Arr(hours.Select(h => Rates.SunW(d, s, h)))).ToArray()),
            ["outside_k"] = new JsonArray(sols.Select(s => (JsonNode)Arr(hours.Select(h => Rates.OutsideK(d, s, h)))).ToArray()),
            ["air_n2_kg_m3"] = Round(Rates.RoomAirKgM3(d, "n2")),
            ["kinds"] = kinds, ["tech"] = tech, ["goals"] = earth["goals"]?.DeepClone(), ["windows"] = earth["windows"]?.DeepClone(), ["founding"] = earth["founding"]?.DeepClone(),
            ["catalogue"] = earth["catalogue"]?.DeepClone(), ["depot"] = new JsonObject { ["drop_sols"] = earth["depot"]?["drop_sols"]?.DeepClone(), ["stock"] = earth["depot"]?["stock"]?.DeepClone() },
            ["spine"] = new JsonObject { ["floor"] = spine["battery"]?["reserve_floor"]?.DeepClone(), ["charge_first"] = spine["battery"]?["charge_first"]?.DeepClone(), ["resume_over"] = spine["battery"]?["resume_over"]?.DeepClone(), ["heat"] = spine["heat"]?.DeepClone(), ["bands"] = spine["band_names"]?.DeepClone(), ["targets"] = spine["store_targets"]?.DeepClone() },
            ["crew"] = crew, ["storm"] = (events["dust_storms"] as JsonArray)?[0]?.DeepClone(), ["fits"] = upgrades["upgrades"]?.DeepClone(),
            ["names"] = new JsonObject(d.Resources.Values.Where(r => !r.IsKit).Select(r => KeyValuePair.Create(r.Id, (JsonNode?)r.Name))),
            ["start"] = Raw("scenarios", "start_4crew.json"), ["plan"] = JsonNode.Parse(File.ReadAllText(planPath)), ["slow"] = JsonNode.Parse(File.ReadAllText(planPath.Replace("timeline-plan", "timeline-slow"))), ["tiers"] = JsonNode.Parse(File.ReadAllText(planPath.Replace("timeline-plan", "timeline-tiers"))),
        };
        return root.ToJsonString();
    }

    static double Round(double x) => Math.Round(x, 7);
    static JsonArray Arr(IEnumerable<double> xs) => new(xs.Select(x => (JsonNode)Math.Round(x, 3)).ToArray());

    /// <summary>data/'s own { value, unit, status, source, note } down to the value, without the comments: the page shows numbers, not their papers.</summary>
    static JsonNode? Plain(JsonNode? n) => n switch
    {
        JsonObject o when o.ContainsKey("value") => Plain(o["value"]),
        JsonObject o => new JsonObject(o.Where(x => !x.Key.StartsWith('_') && !x.Key.EndsWith("_note", StringComparison.Ordinal) && x.Key is not ("note" or "source" or "status" or "unit" or "look")).Select(x => KeyValuePair.Create(x.Key, Plain(x.Value)))),
        JsonArray a => new JsonArray(a.Select(Plain).ToArray()),
        _ => n?.DeepClone(),
    };
}
