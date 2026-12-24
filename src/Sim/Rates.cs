using MarsColony.Data;
using MarsColony.Laws;

namespace MarsColony.Sim;

/// <summary>
/// The sim's own rate rules as pure functions of the data: what a converter takes and gives, what the sky gives a generator, what a room's
/// walls lose, what a body uses. The model compiles from these, and the economy view (tools/economy) reads the very same functions, so a
/// balance diagram can never drift from the game's flows (ARCHITECTURE.md section 4: there is no second formula anywhere). SI: per second.
/// </summary>
public static class Rates
{
    /// <summary>What a room needs of a cabin gas (o2, n2) to stand at the cabin's target pressure (spine.json store_targets), kg a m3.</summary>
    public static double RoomAirKgM3(GameData data, string gas)
        => Gas.MassKg((data.Spine.StoreTargets[gas].FillToKpa ?? 0) * 1000, 1, data.Law("cabin_temp"), data.Resources[gas].MolarMass, data.Law("gas_constant"));

    public const double DayS = 86400;

    /// <summary>The science lab's converter laws (data/tech.json, Sim/Tech.cs): the bench (its run is the lab job's bench hours), the wet bench
    /// (an experiment's water that goes back to the dirty tank) and the fume hood (the water it burns, vented). Their flows are as written.</summary>
    public const string LabBench = "lab_bench", LabDraw = "lab_draw", LabBurn = "lab_burn";

    /// <summary>Compost dug into the beds of the building's crops, and the name its flow and the crop's humus go under: not out of the colony, into its soil (Soil.cs).</summary>
    public const string Soil = "soil", Beds = "beds";

    /// <summary>A converter that runs as far as the spots of the place that names it are taken (Leisure.cs). Its flows are as written, for all of them.</summary>
    public const string InUse = "in_use";

    /// <summary>A dish to Earth (Comms.cs): its receiver, always on, and its transmitter, by radio or by laser. Their flows are as written.</summary>
    public const string Receiver = "receiver", Radio = "radio", Laser = "laser";

    /// <summary>A converter's part in a dish: 0 none, 1 receiver, 2 transmitter.</summary>
    public static byte LinkRole(string? law) => law switch { Receiver => 1, Radio or Laser => 2, _ => 0 };

    /// <summary>A converter's lab role: 0 none, 1 bench, 2 wet bench, 3 fume hood.</summary>
    public static byte LabRole(string? law) => law switch { LabBench => 1, LabDraw => 2, LabBurn => 3, _ => 0 };

    /// <summary>A converter's inputs and outputs per second: as written for a fixed converter, from the electrolysis law for an O2 generator.</summary>
    public static (IReadOnlyList<Flow> In, IReadOnlyList<Flow> Out) ConverterFlows(GameData data, PartDef part)
    {
        if (part.Law == "electrolysis")
        {
            double o2 = part.Need("o2_kg_d") / DayS;
            double mO2 = data.Resources["o2"].MolarMass;
            double ePerKg = Electrolysis.EnergyPerKgO2(data.Law("water_formation_enthalpy"), mO2, part.Need("efficiency"));
            double water = o2 * Electrolysis.WaterPerKgO2(data.Law("water_molar_mass"), mO2);
            return (new[] { new Flow("power", null, o2 * ePerKg), new Flow("water_clean", null, water) },
                    new[] { new Flow("o2", null, o2), new Flow(null, "h2", water - o2) });
        }
        if (part.Law == "co2_electrolysis")
        {
            // solid-oxide (MOXIE): Mars CO2 in, bottled O2 out to the plant's own tank, the CO vented
            double o2 = part.Need("o2_kg_h") / 3600;
            double mO2 = data.Resources["o2"].MolarMass;
            double ePerKg = Electrolysis.Co2EnergyPerKgO2(data.Law("co_to_co2_enthalpy"), mO2, part.Need("efficiency"));
            double co2 = o2 * Electrolysis.Co2PerKgO2(data.Resources["co2"].MolarMass, mO2);
            return (new[] { new Flow("power", null, o2 * ePerKg), new Flow(null, "intake_mars_co2", co2) },
                    new[] { new Flow("o2_bottled", null, o2), new Flow(null, "co", co2 - o2) });
        }
        if (part.Law == "air_separation")
        {
            // buffer gas from Mars air: compress, freeze the CO2 out, keep the N2 and Ar (bottled as the diluent, counted as N2)
            double xN2 = data.Law("mars_air_n2_frac"), xAr = data.Law("mars_air_ar_frac");
            double mN2 = data.Resources["n2"].MolarMass, mAr = data.Law("ar_molar_mass"), mCo2 = data.Resources["co2"].MolarMass;
            double mBuffer = xN2 * mN2 + xAr * mAr, mMean = (1 - xN2 - xAr) * mCo2 + mBuffer;
            double bufferShare = mBuffer / mMean;
            double compress = AirSeparation.CompressJPerKg(data.Law("gas_constant"), mMean, data.Law("air_intake_k"), data.Law("mars_air_pressure_pa"),
                part.Need("delivery_kpa") * 1000, part.Need("compressor_efficiency"));
            double ePerKgAir = AirSeparation.EnergyPerKgAir(compress, 1 - bufferShare, data.Law("co2_sublimation_heat"), part.Need("separation_cop"));
            double w = part.Need("power_kw") * 1000, air = w / ePerKgAir, gas = air * bufferShare;
            return (new[] { new Flow("power", null, w), new Flow(null, "intake_mars_air", air) },
                    new[] { new Flow("n2_bottled", null, gas), new Flow(null, "mars_air_spent", air - gas) });
        }
        if (part.Law == "crop") return CropFlows(data, part);
        if (part.Law == Soil)
        {
            // compost dug into the greenhouse's beds: what lasts of it stays there (Soil.cs)
            double kgS = part.Need("area_m2") * part.Need("mix_kg_m2_sol") / data.Law("sol_length");
            double keeps = part.Need("keeps");   // the rest is breathed off by what lives in the soil
            if (keeps is <= 0 or > 1) throw new DataException($"{part.Name}: keeps {keeps} is a share of the compost, over 0 and up to 1");
            return (new[] { new Flow("compost", null, kgS) }, keeps < 1 ? new[] { new Flow(null, Beds, kgS * keeps), new Flow(null, "compost_gas", kgS * (1 - keeps)) } : new[] { new Flow(null, Beds, kgS) });
        }
        // the science lab's parts (Tech.cs): as written at full run; the lab job sets how hard they want to run
        if (part.Law is not (null or "fixed" or InUse or LabBench or LabDraw or LabBurn or Receiver or Radio or Laser)) throw new DataException($"{part.Name}: unknown converter law '{part.Law}'");
        return (part.In, part.Out);
    }

    /// <summary>
    /// A crop canopy at full run (the food ladder): `area_m2` under `ppfd_umol`, making biomass at `rue_g_mol`, split by `harvest_index`
    /// into food and residue; `compost_share` of the residue is composted back in the beds, `humus_share` of it stays in the beds as soil (Soil.cs), the rest goes to the waste bin. Lit by LEDs when the part gives `led_efficacy_umol_j` (their power is the input), by the
    /// sun when it gives `glazing` only (no power: the tick holds its run to the sunlight through the glazing, LightCap). Both: LEDs that
    /// fill the sun's gap. Mars CO2 in through its intake, O2 bottled in its own tank, never into the cabin air.
    /// </summary>
    public static (IReadOnlyList<Flow> In, IReadOnlyList<Flow> Out) CropFlows(GameData data, PartDef part)
    {
        double area = part.Need("area_m2"), ppfd = part.Need("ppfd_umol");
        double bio = Crop.BiomassKgS(Crop.ParMolS(area, ppfd), part.Need("rue_g_mol"));
        double hi = part.Need("harvest_index");
        if (hi <= 0 || hi > 1) throw new DataException($"{part.Name}: harvest_index {hi} must be in (0, 1]");
        double mB = data.Law("biomass_molar_mass");
        // residue composted in the beds (CH2O + O2 -> CO2 + H2O) gives back the very gas and water it was grown from, so net it out:
        // the colony's flows are the food plus the residue that is not composted
        double compost = part.Get("compost_share", 0);
        if (compost < 0 || compost > 1) throw new DataException($"{part.Name}: compost_share {compost} must be in [0, 1]");
        double humusShare = part.Get("humus_share", 0);
        if (humusShare < 0 || compost + humusShare > 1 + 1e-12) throw new DataException($"{part.Name}: humus_share {humusShare} and compost_share {compost} must not add up to over 1");
        double food = bio * hi, humus = bio * (1 - hi) * humusShare, residue = Math.Max(0, bio * (1 - hi) * (1 - compost - humusShare)), net = food + residue + humus;
        double co2 = net * Crop.PerKgBiomass(data.Resources["co2"].MolarMass, mB);
        double water = net * Crop.PerKgBiomass(data.Law("water_molar_mass"), mB);
        double o2 = co2 + water - net; // mass in = mass out (the molar masses close it to 1e-6; the O2 takes the rest exactly)
        var ins = new List<Flow>();
        if (part.Num.ContainsKey("led_efficacy_umol_j")) ins.Add(new Flow("power", null, Crop.LedW(area, ppfd, part.Need("led_efficacy_umol_j"))));
        else if (!part.Num.ContainsKey("glazing")) throw new DataException($"{part.Name}: a crop needs led_efficacy_umol_j (LEDs) or glazing (sun), or both");
        ins.Add(new Flow("water_clean", null, water));
        ins.Add(new Flow(null, "intake_mars_co2", co2));
        var outs = new List<Flow> { new("food", null, food), new("o2_bottled", null, o2) };
        if (residue > 0) outs.Insert(1, new Flow("waste", null, residue));
        if (humus > 0) outs.Add(new Flow(null, Beds, humus));
        return (ins, outs);
    }

    /// <summary>A crop converter's light term for the tick (0 none, 1 sunlit, 2 LEDs filling the sun's gap) and its share of full run per
    /// W/m2 of sunlight on the ground (glazing x PAR per W / the part's PPFD).</summary>
    public static (byte Kind, double PerSunW) CropLight(GameData data, PartDef part)
    {
        if (part.Law != "crop" || !part.Num.ContainsKey("glazing")) return (0, 0);
        double k = Crop.SunPpfd(1, data.Law("sun_par_per_w"), part.Need("glazing")) / part.Need("ppfd_umol");
        return (part.Num.ContainsKey("led_efficacy_umol_j") ? (byte)2 : (byte)1, k);
    }

    /// <summary>A crop's share of full run under a sun (W/m2): sunlit, the sun's share of its PPFD (to 1); LED fill, the gap left (to 0).</summary>
    public static double LightCap(byte kind, double perSunW, double sunW) => kind switch
    {
        1 => Math.Min(1, sunW * perSunW),
        2 => Math.Max(0, 1 - sunW * perSunW),
        _ => 1,
    };

    /// <summary>Sunlight on the ground (W/m2) at a time since landing (sols) and local hour.</summary>
    public static double SunW(GameData d, double sols, double hour)
    {
        double ls = Ls(d, sols);
        double au = Solar.DistanceAu(ls, d.Law("semi_major_axis"), d.Law("eccentricity"), d.Law("ls_perihelion"));
        double cosZ = Solar.CosZenith(d.Law("latitude"), ls, d.Law("obliquity"), hour);
        return Solar.Horizontal(cosZ, au, d.Law("solar_constant"), d.Law("clear_tau"), d.Law("diffuse_share"), d.Law("flux_normalisation"));
    }

    /// <summary>The sun's elevation (deg, negative at night) at a time since landing (sols) and local hour.</summary>
    public static double SunElevationDeg(GameData d, double sols, double hour)
        => Math.Asin(Math.Clamp(Solar.CosZenith(d.Law("latitude"), Ls(d, sols), d.Law("obliquity"), hour), -1, 1)) * 180 / Math.PI;

    /// <summary>Local hours (a 24th of a sol each, as LocalHour) from (sols, hour) until the sun is under darkDeg (0 if it already is; 24 if it never sets).</summary>
    public static double HoursToDark(GameData d, double sols, double hour, double darkDeg)
    {
        for (double h = 0; h < 24; h += 0.05)
            if (SunElevationDeg(d, sols + h / 24, (hour + h) % 24) < darkDeg) return h;
        return 24;
    }

    public static double Ls(GameData d, double sols) => Solar.Ls(sols, d.Law("start_ls"), d.Law("sols_per_year"), d.Law("eccentricity"), d.Law("ls_perihelion"));

    /// <summary>Wind at the mast (m/s) at a local hour in clear air (a storm's share: Storm.cs WindMastAt).</summary>
    public static double WindMast(GameData d, double hour) => Laws.Wind.MastSpeed(d.Law("wind_mean_speed"), d.Law("wind_night_gain"), d.Law("wind_peak_hour"), hour);

    /// <summary>Outside air (K) at a time since landing and a local hour.</summary>
    public static double OutsideK(GameData d, double sols, double hour) => Laws.Heat.OutsideK(Ls(d, sols), hour, d.Law("outside_summer_low_k"), d.Law("outside_summer_high_k"),
        d.Law("outside_winter_low_k"), d.Law("outside_winter_high_k"), d.Law("outside_ls_warmest"), d.Law("outside_hour_min"), d.Law("outside_hour_max"));

    /// <summary>
    /// A new, clean, unworn generator's electric output (W) under a sun (W/m2) and a mast wind (m/s), held to what its machine radiator can
    /// shed (heat part with thermal_ratio). Fission at full ramp, year zero. The live tick runs the same laws over compiled arrays, with
    /// dust, wear, fade and ramp on top.
    /// </summary>
    public static double GeneratorW(GameData d, BuildingDef def, PartDef gen, double sunW, double windMast)
    {
        double w = gen.Law switch
        {
            "solar" => sunW * gen.Need("area_m2") * gen.Need("cell_efficiency"),
            "fission" => Fission.ElectricW(gen.Need("rated_kw") * 1000, gen.Get("fade_per_year", 0), 0, gen.Get("life_years", double.PositiveInfinity), 1, 0),
            "wind" => Laws.Wind.RotorW(Laws.Wind.AtHeight(windMast, d.Law("wind_reference_height"), gen.Need("hub_height_m"), d.Law("wind_roughness_length")),
                d.Law("air_density"), gen.Need("rotor_radius_m"), gen.Need("power_coefficient"), gen.Need("cut_in_m_s"), gen.Need("rated_m_s"), gen.Need("cut_out_m_s")),
            _ => throw new DataException($"{def.Id}: unknown generator law '{gen.Law}'"),
        };
        var heat = def.Parts.FirstOrDefault(p => p.Type == PartType.Heat && p.Num.ContainsKey("thermal_ratio"));
        if (heat != null && !def.Parts.Any(p => p.Type == PartType.AirVolume))
        {
            // a plant cooled by panels that stand beside it (a heat part that serves its kind) counts as having all of them
            if (d.Buildings.Values.Any(o => o.NearKind == def.Id)) return w;
            double most = MachineRadiatorW(d, heat) / (heat.Need("thermal_ratio") - 1);
            w = Math.Min(w, most);
        }
        return w;
    }

    /// <summary>What a machine radiator (a generator's heat part) sheds to the sky (W).</summary>
    public static double MachineRadiatorW(GameData d, PartDef heat) =>
        Laws.Heat.RadiatorW(heat.Need("emissivity"), d.Law("stefan_boltzmann"), heat.Need("radiator_m2"), heat.Need("loop_k"), d.Law("radiator_sink_k"));

    /// <summary>A room's walls: U x A (W/K) with its regolith cover in series (the building's shield part's cover_m). Bags (bags_m, an upgrade) lie on its walls and roof
    /// and not under its floor.</summary>
    public static double WallUA(GameData d, BuildingDef def, PartDef heat)
    {
        double k = d.Law("regolith_conductivity"), u = heat.Need("wall_u"), all = heat.Need("wall_m2"), bags = BagsM(def), cover = CoverM(def), bagged = bags > 0 ? Math.Min(all, def.OutsideM2) : 0;
        return Laws.Heat.CoveredU(u, cover, k) * (all - bagged) + Laws.Heat.CoveredU(u, cover + bags, k) * bagged;
    }

    /// <summary>Bagged regolith stacked over a room's walls and roof (m): its shield part's bags_m, 0 with none (data/upgrades.json, covers).</summary>
    public static double BagsM(BuildingDef def) => def.Parts.FirstOrDefault(p => p.Type == PartType.Shield)?.Get("bags_m", 0) ?? 0;

    /// <summary>Soil over a building (m): its shield part's cover_m, 0 with none (habitats, 12-21: an underground kind's overburden).</summary>
    public static double CoverM(BuildingDef def) => def.Parts.FirstOrDefault(p => p.Type == PartType.Shield)?.Get("cover_m", 0) ?? 0;

    /// <summary>Mass over the crew inside (g/cm2): the shield part's soil at laws regolith_bulk_density plus its shell_g_cm2; NaN with no
    /// shield part (the room is not rated: the open ground's dose).</summary>
    public static double ShieldGcm2(GameData d, BuildingDef def)
    {
        var sh = def.Parts.FirstOrDefault(p => p.Type == PartType.Shield);
        return sh == null ? double.NaN : Laws.Radiation.ArealGcm2(sh.Get("cover_m", 0) + sh.Get("bags_m", 0), d.Law("regolith_bulk_density"), sh.Get("shell_g_cm2", 0));
    }

    /// <summary>What an upgrade that covers a room does for it, for the cards: the same rules a room with it on runs by.</summary>
    public static MarsColony.Snapshot.CoverSnap CoverOf(GameData d, UpgradeDef u, string kind)
    {
        BuildingDef now = d.Buildings[kind], then = d.Building(kind, new[] { u.Id }, Array.Empty<string>());
        double UA(BuildingDef b) => b.Parts.Where(p => p.Type == PartType.Heat).Sum(p => WallUA(d, b, p));
        return new(FlareShare(d, ShieldGcm2(d, now)), FlareShare(d, ShieldGcm2(d, then)), GcrMsvPerYear(d, ShieldGcm2(d, now)), GcrMsvPerYear(d, ShieldGcm2(d, then)), 1 - UA(then) / UA(now), u.Covers!.ThickM);
    }

    /// <summary>The galactic cosmic ray dose (mSv a year) under so much cover (g/cm2), laws gcr_curve_*; NaN cover = the open ground.</summary>
    public static double GcrMsvPerYear(GameData d, double arealGcm2) =>
        Laws.Radiation.GcrMsvPerYear(double.IsNaN(arealGcm2) ? 0 : arealGcm2, d.LawList("gcr_curve_g_cm2"), d.LawList("gcr_curve_msv_yr"));

    /// <summary>The share of a solar flare's dose that gets into a room under so much cover (g/cm2), laws flare_curve_*; NaN cover (a room
    /// with no shield part) counts its bare shell, room_shell_g_cm2.</summary>
    public static double FlareShare(GameData d, double arealGcm2) =>
        Laws.Radiation.FlareShare(double.IsNaN(arealGcm2) ? d.Law("room_shell_g_cm2") : arealGcm2, d.LawList("flare_curve_g_cm2"), d.LawList("flare_curve_share"));

    /// <summary>The share of the outside air's swing (sol and season) that reaches walls under coverM of soil: the annual thermal skin depth
    /// of regolith (laws regolith_conductivity, regolith_bulk_density, regolith_specific_heat over a Mars year).</summary>
    public static double CoverDamping(GameData d, double coverM) =>
        Laws.Heat.CoverDamping(coverM, Laws.Heat.SkinDepthM(d.Law("regolith_conductivity"), d.Law("regolith_bulk_density"), d.Law("regolith_specific_heat"),
            d.Law("sols_per_year") * d.Law("sol_length")));

    /// <summary>The outside air's mean over a year of sols (K): what deep ground settles at. Sampled from the same curve the air follows.</summary>
    /// <summary>What a room's walls lose heat to (K): the outside air, or under soil the ground (the year's mean plus the outside's swing damped by its cover).</summary>
    public static double WallsSeeK(double outsideK, double groundMeanK, double damping) => Heat.GroundK(outsideK, groundMeanK, damping);

    public static double GroundMeanK(GameData d)
    {
        const int seasons = 36, hours = 24;
        double sum = 0, solsPerYear = d.Law("sols_per_year");
        for (int a = 0; a < seasons; a++)
            for (int h = 0; h < hours; h++) sum += OutsideK(d, solsPerYear * (a + 0.5) / seasons, h + 0.5);
        return sum / (seasons * hours);
    }

    /// <summary>kg of a cabin gas in a cubic metre at a partial pressure (kPa), at the temperature the gas law reads cabin air at.</summary>
    public static double CabinGasKgPerM3(GameData d, string gas, double kPa) =>
        Gas.MassKg(kPa * 1000, 1, d.Law("cabin_temp"), d.Resources[gas].MolarMass, d.Law("gas_constant"));

    /// <summary>One colonist's body per second: what goes in and what comes out, balanced by mass (crew.json).</summary>
    public sealed record Body(double O2, double Water, double Food, double Co2, double DirtyWater, double Solids);

    public static Body CrewBody(GameData d)
    {
        var c = d.Crew;
        double o2 = c.Need("o2_kg_d") / DayS, water = c.Need("water_kg_d") / DayS, food = c.Need("food_kg_d") / DayS;
        double co2FromFood = (c.Need("co2_kg_d") - c.Need("o2_kg_d")) / DayS, metabolic = c.Need("metabolic_water_kg_d") / DayS;
        double solids = food - co2FromFood - metabolic;
        if (co2FromFood < 0 || solids < 0) throw new DataException("crew.json: the food split goes negative (co2 - o2 + metabolic water > food)");
        return new Body(o2, water, food, o2 + co2FromFood, water + metabolic, solids);
    }
}
