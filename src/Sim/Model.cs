using MarsColony.Data;
using MarsColony.Laws;

namespace MarsColony.Sim;

/// <summary>
/// The colony's shape, compiled from data and the layout: buildings, their parts as flat arrays, the nets and the demand
/// template. Immutable: when the layout changes (a building placed, finished, torn down), the colony compiles a new one and
/// carries its state across by key (Colony.Relayout). A forecast copy shares it until its own layout changes. Mutable state lives in
/// <see cref="Colony"/>.
/// </summary>
internal sealed class Model
{
    public readonly GameData Data;
    public readonly Spine Spine;
    public readonly int Bands;
    public readonly double Dt, SolS, DayS, YearS;

    // resources
    public readonly string[] ResId;
    public readonly ResourceKind[] ResKind;
    public readonly double[] ResMolar;
    public readonly int ResPower, ResO2, ResCo2, ResN2, ResWaterClean, ResWaterDirty, ResFood, ResWaste;

    // sites
    public readonly string[] SiteId;
    public readonly double[] SiteX, SiteY;
    public readonly int[,] SiteNet; // [site, resource] -> net, -1 if none

    // buildings
    public readonly string[] BId, BKind, BName;
    public readonly int[] BSite, BBand;
    public readonly double[] BLifeS; // 0 = no wear part
    public readonly double[] BX, BY, BRot, BHalfX, BHalfY; // centre in world metres; half extents after the turn
    public readonly bool[] BIndoor;     // has an air volume: a pressurised room
    public readonly bool[] BSwitchable; // has something a switch turns off (a converter, a generator, a place or a special)
    public readonly int[] BAirlock;     // airlock index, -1 if not an airlock
    public readonly byte[] BState;      // LayoutEntry.Standing, UnderWay (a site) or ComingDown
    public readonly int[] BWork;        // its work (a site or a teardown), -1 if it stands
    public readonly int[] BTend;        // its tend seat (a standing building with a work seat), -1 if none
    public int BuildingCount => BId.Length;

    // works: sites and teardowns (ARCHITECTURE.md section 2: a site is a temporary store with a target plus a work seat)
    public readonly int[] WBuilding, WSite, WKitRes, WKitNet, WSeats, WToolDemand, WPickupDemand;
    public readonly double[] WKitCap, WCrateKg, WNeedS, WToolsW;
    public readonly bool[] WDown;
    public int WorkCount => WBuilding.Length;
    public readonly int[] SiteWorkStart, SiteWorkList; // per site: its works in layout order

    // tend seats: standing buildings with a work seat (the grow module's racks)
    public readonly int[] TBuilding, TSeats;
    public readonly int[] SiteTendStart, SiteTendList;

    // keys that survive a relayout: a store or generator is its building's id and its place among that building's parts
    public readonly string[] SKey, GKey;
    public readonly bool[] ResIsKit;
    public readonly SitePlan Sites;

    // nets
    public readonly int[] NetRes;
    public readonly int[] NetSite;
    public readonly double[] NetVolume;      // m3 of air (gas nets)
    public readonly double[] NetCap;         // finite store capacity
    public readonly bool[] NetFinite;
    public readonly double[] NetEffIn, NetEffOut;
    public readonly double[] NetFillKg, NetDrainKg; // NaN = no target
    public readonly int[] NetStoreStart, NetStoreList;
    public int NetCount => NetRes.Length;

    // stores (finite stores and the gas columns of air volumes)
    public readonly int[] SBuilding, SRes, SNet;
    public readonly double[] SCap, SChargeW, SDischargeW, SVolume, SLeakPerS;
    public readonly bool[] SAir;
    public int StoreCount => SNet.Length;

    // converters
    public readonly int[] CBuilding;
    public readonly string[] CName;
    public readonly double[] CMinLoad;
    public readonly int[] CInStart, CInCount, CInRes, CInNet, CInVent; public readonly double[] CInRate; // an intake: CInRes -1, CInVent its label
    public readonly int[] COutStart, COutCount, COutNet, COutVent; public readonly double[] COutRate;
    public readonly string[] VentLabels;
    public int ConvCount => CBuilding.Length;

    // generators
    public readonly int[] GBuilding, GNet, GLaw; // 0 solar, 1 fission, 2 wind
    public readonly double[] GArea, GEff, GDustPerSol, GRatedW, GFadePerYear, GRampS, GLifeYears;
    public readonly double[] GRadius, GHub, GCp, GCutIn, GRated, GCutOut;

    // places
    public readonly int[] PBuilding, PNet, PSite;
    public readonly double[] PSeats, PPowerW;
    public readonly int[] PBand;

    // airlocks (special, fenced: posts a want, never cuts)
    public readonly int[] ABuilding, APowerNet, ASite;
    public readonly double[] APumpW, ACycleS, AVestibuleM3, APumpDownPa;

    // demand template: converter inputs first (contiguous per converter), then places, crew, airlocks
    public readonly int DemandCount;
    public readonly int[] DNet, DConv, DOwner, DBandBase, DKind, DIndex; // kind: 0 conv, 1 place, 2 crew, 3 airlock, 4 work tools, 5 kit pickup
    public readonly string[] DPart;
    public readonly int[] CrewDemandO2, CrewDemandWater, CrewDemandFood; // per site, -1 if none
    public readonly int[] PlaceDemand, AirlockDemand;

    // crew body (per second, per person)
    public readonly double CrewO2, CrewWater, CrewFood, CrewCo2FromFood, CrewMetabolicWater, CrewSolids;

    /// <param name="keepVents">The vent labels of the model this one replaces, kept first and in order: the ledger's columns outlive the converters.</param>
    public Model(GameData data, SitePlan plan, IReadOnlyList<LayoutEntry> layout, IReadOnlyList<string>? keepVents = null)
    {
        Data = data; Spine = data.Spine; Bands = Spine.Bands.Length; Sites = plan;
        Dt = data.Law("tick"); SolS = data.Law("sol_length"); DayS = data.Law("earth_day"); YearS = data.Law("earth_year");

        ResId = data.Resources.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        ResKind = ResId.Select(r => data.Resources[r].Kind).ToArray();
        ResMolar = ResId.Select(r => data.Resources[r].MolarMass).ToArray();
        ResIsKit = ResId.Select(r => data.Resources[r].IsKit).ToArray();
        int R(string id) { int i = Array.IndexOf(ResId, id); return i >= 0 ? i : throw new DataException($"resource '{id}' missing from resources.json"); }
        ResPower = R("power"); ResO2 = R("o2"); ResCo2 = R("co2"); ResN2 = R("n2");
        ResWaterClean = R("water_clean"); ResWaterDirty = R("water_dirty"); ResFood = R("food"); ResWaste = R("waste");

        var links = plan.Links;
        int S = plan.Id.Length;

        SiteId = plan.Id; SiteX = plan.X; SiteY = plan.Y;

        // ---- join sites per resource through conduits (union-find)
        int nr = ResId.Length;
        var parent = new int[nr, S];
        for (int r = 0; r < nr; r++) for (int s = 0; s < S; s++) parent[r, s] = s;
        int Find(int r, int s) { while (parent[r, s] != s) { parent[r, s] = parent[r, parent[r, s]]; s = parent[r, s]; } return s; }
        foreach (var l in links)
        {
            var def = data.Buildings.TryGetValue(l.Kind, out var d) ? d : throw new DataException($"link kind '{l.Kind}' is not a building");
            int a = Array.IndexOf(SiteId, l.From), b = Array.IndexOf(SiteId, l.To);
            if (a < 0 || b < 0) throw new DataException($"link {l.From}-{l.To}: unknown site");
            foreach (var part in def.Parts.Where(p => p.Type == PartType.Conduit))
            {
                int r = R(part.Resource ?? throw new DataException($"{l.Kind}: conduit needs a resource"));
                int ra = Find(r, a), rb = Find(r, b);
                if (ra != rb) parent[r, Math.Max(ra, rb)] = Math.Min(ra, rb);
            }
        }
        SiteNet = new int[S, nr];
        var netRes = new List<int>(); var netSite = new List<int>();
        var rootNet = new Dictionary<(int, int), int>();
        for (int s = 0; s < S; s++)
            for (int r = 0; r < nr; r++)
            {
                int root = Find(r, s);
                if (!rootNet.TryGetValue((r, root), out int n)) { n = netRes.Count; rootNet[(r, root)] = n; netRes.Add(r); netSite.Add(root); }
                SiteNet[s, r] = n;
            }
        NetRes = netRes.ToArray(); NetSite = netSite.ToArray();
        int N = NetRes.Length;

        // ---- buildings and parts
        var bId = new List<string>(); var bKind = new List<string>(); var bName = new List<string>();
        var bSite = new List<int>(); var bBand = new List<int>(); var bLife = new List<double>();
        var bX = new List<double>(); var bY = new List<double>(); var bRot = new List<double>(); var bHx = new List<double>(); var bHy = new List<double>();
        var bIndoor = new List<bool>(); var bSwitch = new List<bool>(); var bAirlock = new List<int>();
        var bState = new List<byte>(); var bWork = new List<int>(); var bTend = new List<int>();
        var wB = new List<int>(); var wS = new List<int>(); var wKr = new List<int>(); var wKn = new List<int>(); var wSeats = new List<int>();
        var wCap = new List<double>(); var wCrate = new List<double>(); var wNeed = new List<double>(); var wTools = new List<double>(); var wDown = new List<bool>();
        var tB = new List<int>(); var tSeats = new List<int>();
        var sKey = new List<string>(); var gKey = new List<string>(); var cInVent = new List<int>();
        var gRad = new List<double>(); var gHub = new List<double>(); var gCp = new List<double>(); var gCi = new List<double>(); var gRt = new List<double>(); var gCo = new List<double>();
        var sB = new List<int>(); var sR = new List<int>(); var sN = new List<int>(); var sCap = new List<double>();
        var sCh = new List<double>(); var sDis = new List<double>(); var sVol = new List<double>(); var sLeak = new List<double>(); var sAir = new List<bool>();
        var netEff = new double[N]; var netEffSet = new bool[N];
        var cB = new List<int>(); var cName = new List<string>(); var cMin = new List<double>();
        var cInS = new List<int>(); var cInC = new List<int>(); var inRes = new List<int>(); var inNet = new List<int>(); var inRate = new List<double>();
        var cOutS = new List<int>(); var cOutC = new List<int>(); var outNet = new List<int>(); var outVent = new List<int>(); var outRate = new List<double>();
        var vents = new List<string>(keepVents ?? Array.Empty<string>()); // the kept columns first, so every index points into VentLabels
        var gB = new List<int>(); var gN = new List<int>(); var gL = new List<int>();
        var gA = new List<double>(); var gE = new List<double>(); var gD = new List<double>(); var gW = new List<double>(); var gF = new List<double>(); var gRa = new List<double>(); var gLi = new List<double>();
        var pB = new List<int>(); var pN = new List<int>(); var pS = new List<int>(); var pSeats = new List<double>(); var pW = new List<double>(); var pBand = new List<int>();
        var aB = new List<int>(); var aN = new List<int>(); var aS = new List<int>(); var aW = new List<double>(); var aC = new List<double>(); var aV = new List<double>(); var aP = new List<double>();
        var startLevels = new List<(int store, double kg)>();
        StartStore = new List<(int, double)>();

        double gasR = data.Law("gas_constant"), tempK = data.Law("cabin_temp");
        int Vent(string label) { int i = vents.IndexOf(label); if (i < 0) { i = vents.Count; vents.Add(label); } return i; }

        int construction = Spine.BandIndex(Spine.BandOf.TryGetValue("construction", out var bc) ? bc : "industry");
        foreach (var pb in layout)
        {
            {
                int s = pb.Site;
                var def = data.Buildings.TryGetValue(pb.Kind, out var dd) ? dd : throw new DataException($"unknown building kind '{pb.Kind}'");
                int b = bId.Count;
                int famBand = Spine.BandIndex(Spine.FamilyBand[def.Family]);
                bool standing = pb.State == LayoutEntry.Standing;
                bId.Add(pb.Id); bKind.Add(def.Id); bName.Add(def.Name); bSite.Add(s); bBand.Add(standing ? famBand : construction);
                bState.Add(pb.State);
                bX.Add(pb.X); bY.Add(pb.Y); bRot.Add(pb.Rot);
                var (hx, hy) = Placement.Half(def, pb.Rot);
                bHx.Add(hx); bHy.Add(hy);
                bIndoor.Add(standing && def.Pressurised);
                bSwitch.Add(standing && (def.Special != null || def.Parts.Any(p => p.Type is PartType.Converter or PartType.Generator or PartType.Place)));
                bAirlock.Add(standing && def.Special?.Kind == "airlock" ? aB.Count : -1);
                bTend.Add(-1);
                if (!standing)
                {
                    // a site or a teardown: no parts of its own yet (or any more), only the work: a kit store with a target and a seat
                    bWork.Add(wB.Count);
                    bLife.Add(0);
                    wB.Add(b); wS.Add(s);
                    bool down = pb.State == LayoutEntry.ComingDown;
                    int kr = def.KitResource != null ? R(def.KitResource) : -1;
                    wKr.Add(down ? -1 : kr); wKn.Add(down || kr < 0 ? -1 : SiteNet[s, kr]);
                    wCap.Add(down ? 0 : def.Cost.KitKg); wCrate.Add(Math.Min(def.Cost.KitKg / Math.Max(1, def.Cost.Crates), data.Crew.Need("carry_kg")));
                    wNeed.Add(Math.Max(Dt, def.Cost.CrewHours * 3600 * (down ? Spine.TeardownShare : 1)));
                    wSeats.Add(def.Cost.Crew); wTools.Add(def.Cost.PowerKw * 1000); wDown.Add(down);
                    continue;
                }
                bWork.Add(-1);
                int storeOrdinal = 0, genOrdinal = 0;
                double life = 0;
                int PartBand(PartDef p) => p.Band != null ? Spine.BandIndex(p.Band) : famBand;
                bool anyPart = false;
                foreach (var part in def.Parts)
                {
                    anyPart = true;
                    switch (part.Type)
                    {
                        case PartType.Wear:
                            life = part.Need("life_sols") * SolS;
                            break;
                        case PartType.Store when part.Resource == "kits":
                        {
                            // a cargo pad: one store per kit, each up to capacity_kg; start "kits:<kind>" counts whole kits
                            double cap = part.Need("capacity_kg");
                            for (int r = 0; r < ResId.Length; r++)
                            {
                                if (!ResIsKit[r]) continue;
                                int si = sN.Count;
                                sKey.Add($"{pb.Id}#{storeOrdinal++}");
                                sB.Add(b); sR.Add(r); sN.Add(SiteNet[s, r]); sCap.Add(cap); sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity);
                                sVol.Add(0); sLeak.Add(0); sAir.Add(false);
                                string kind = ResId[r][4..];
                                if (pb.Start != null && pb.Start.TryGetValue("kits:" + kind, out var count))
                                {
                                    double kg = count * data.Buildings[kind].Cost.KitKg;
                                    if (kg > cap) throw new DataException($"{pb.Id}: {count} {kind} kits ({kg} kg) are over its {cap} kg");
                                    startLevels.Add((si, kg));
                                }
                            }
                            break;
                        }
                        case PartType.Store:
                        {
                            int r = R(part.Resource ?? throw new DataException($"{def.Id}: store needs a resource"));
                            int n = SiteNet[s, r];
                            sKey.Add($"{pb.Id}#{storeOrdinal++}");
                            int si = sN.Count;
                            if (ResKind[r] == ResourceKind.Energy)
                            {
                                double cap = part.Need("capacity_kwh") * 3.6e6;
                                double rt = part.Need("round_trip");
                                sCap.Add(cap); sCh.Add(part.Need("charge_kw") * 1000); sDis.Add(part.Need("discharge_kw") * 1000);
                                double eff = Math.Sqrt(rt);
                                if (netEffSet[n] && Math.Abs(netEff[n] - eff) > 1e-12) throw new DataException($"{def.Id}: batteries on one net must share a round trip (M1)");
                                netEff[n] = eff; netEffSet[n] = true;
                                if (pb.Start != null && pb.Start.TryGetValue("power_frac", out var f)) startLevels.Add((si, f * cap));
                            }
                            else
                            {
                                double cap = part.Need("capacity_kg");
                                sCap.Add(cap); sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity);
                                if (pb.Start != null && pb.Start.TryGetValue(ResId[r] + "_kg", out var kg))
                                {
                                    if (kg > cap) throw new DataException($"{pb.Id}: start {ResId[r]} {kg} kg is over its {cap} kg");
                                    startLevels.Add((si, kg));
                                }
                            }
                            sB.Add(b); sR.Add(r); sN.Add(n); sVol.Add(0); sLeak.Add(0); sAir.Add(false);
                            break;
                        }
                        case PartType.AirVolume:
                        {
                            double vol = part.Need("volume_m3");
                            double leak = part.Get("leak_per_sol", 0) / SolS;
                            foreach (int r in new[] { ResO2, ResN2, ResCo2 })
                            {
                                int si = sN.Count;
                                sKey.Add($"{pb.Id}#{storeOrdinal++}");
                                sB.Add(b); sR.Add(r); sN.Add(SiteNet[s, r]); sCap.Add(double.PositiveInfinity);
                                sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity); sVol.Add(vol); sLeak.Add(leak); sAir.Add(true);
                            }
                            break;
                        }
                        case PartType.Converter:
                        {
                            int c = cB.Count;
                            cB.Add(b); cName.Add(part.Name ?? def.Name);
                            cMin.Add(part.Get("min_load", Spine.MinLoadDefault));
                            IReadOnlyList<Flow> ins = part.In, outs = part.Out;
                            if (part.Law == "electrolysis")
                            {
                                double o2 = part.Need("o2_kg_d") / DayS;
                                double mO2 = data.Resources["o2"].MolarMass;
                                double ePerKg = Electrolysis.EnergyPerKgO2(data.Law("water_formation_enthalpy"), mO2, part.Need("efficiency"));
                                double water = o2 * Electrolysis.WaterPerKgO2(data.Law("water_molar_mass"), mO2);
                                ins = new[] { new Flow("power", null, o2 * ePerKg), new Flow("water_clean", null, water) };
                                outs = new[] { new Flow("o2", null, o2), new Flow(null, "h2", water - o2) };
                            }
                            else if (part.Law is not (null or "fixed")) throw new DataException($"{def.Id}: unknown converter law '{part.Law}'");
                            double massIn = 0, massOut = 0;
                            cInS.Add(inRes.Count);
                            foreach (var f in ins)
                            {
                                if (f.Resource == null) { inRes.Add(-1); inNet.Add(-1); cInVent.Add(Vent(f.Vent!)); inRate.Add(f.PerSecond); massIn += f.PerSecond; continue; } // an intake from outside
                                int r = R(f.Resource);
                                inRes.Add(r); inNet.Add(SiteNet[s, r]); inRate.Add(f.PerSecond); cInVent.Add(-1);
                                if (ResKind[r] != ResourceKind.Energy) massIn += f.PerSecond;
                            }
                            cInC.Add(inRes.Count - cInS[c]);
                            cOutS.Add(outNet.Count);
                            foreach (var f in outs)
                            {
                                if (f.Resource == null) { outNet.Add(-1); outVent.Add(Vent(f.Vent!)); outRate.Add(f.PerSecond); massOut += f.PerSecond; continue; }
                                int r = R(f.Resource);
                                if (ResKind[r] == ResourceKind.Energy) throw new DataException($"{def.Id}: power out of a converter is not in M1");
                                outNet.Add(SiteNet[s, r]); outVent.Add(-1); outRate.Add(f.PerSecond); massOut += f.PerSecond;
                            }
                            cOutC.Add(outNet.Count - cOutS[c]);
                            if (Math.Abs(massIn - massOut) > 1e-12 * Math.Max(1e-9, massIn))
                                throw new DataException($"{def.Id} {part.Name}: mass in {massIn * DayS} kg/day != mass out {massOut * DayS} kg/day");
                            ConvBand.Add(PartBand(part));
                            break;
                        }
                        case PartType.Generator:
                        {
                            gB.Add(b); gN.Add(SiteNet[s, ResPower]); gKey.Add($"{pb.Id}#{genOrdinal++}");
                            gRad.Add(0); gHub.Add(0); gCp.Add(0); gCi.Add(0); gRt.Add(0); gCo.Add(0);
                            if (part.Law == "solar")
                            {
                                gL.Add(0); gA.Add(part.Need("area_m2")); gE.Add(part.Need("cell_efficiency")); gD.Add(part.Get("dust_loss_per_sol", 0));
                                gW.Add(0); gF.Add(0); gRa.Add(0); gLi.Add(double.PositiveInfinity);
                            }
                            else if (part.Law == "fission")
                            {
                                gL.Add(1); gA.Add(0); gE.Add(0); gD.Add(0);
                                gW.Add(part.Need("rated_kw") * 1000); gF.Add(part.Get("fade_per_year", 0)); gRa.Add(part.Get("ramp_h", 0) * 3600); gLi.Add(part.Get("life_years", double.PositiveInfinity));
                            }
                            else if (part.Law == "wind")
                            {
                                gL.Add(2); gA.Add(0); gE.Add(0); gD.Add(0); gW.Add(0); gF.Add(0); gRa.Add(0); gLi.Add(double.PositiveInfinity);
                                int g = gRad.Count - 1;
                                gRad[g] = part.Need("rotor_radius_m"); gHub[g] = part.Need("hub_height_m"); gCp[g] = part.Need("power_coefficient");
                                gCi[g] = part.Need("cut_in_m_s"); gRt[g] = part.Need("rated_m_s"); gCo[g] = part.Need("cut_out_m_s");
                            }
                            else throw new DataException($"{def.Id}: unknown generator law '{part.Law}'");
                            break;
                        }
                        case PartType.Place:
                            pB.Add(b); pN.Add(SiteNet[s, ResPower]); pS.Add(s);
                            pSeats.Add(part.Need("seats")); pW.Add(part.Get("power_kw", 0) * 1000); pBand.Add(PartBand(part));
                            if (part.Serves != "sleep") throw new DataException($"{def.Id}: place serves '{part.Serves}': only sleep is in M1");
                            break;
                        case PartType.Conduit:
                            break; // conduits join nets above; a placed conduit building joins nothing new in M1
                        case PartType.WorkSeat:
                            if (part.Serves != "tend") throw new DataException($"{def.Id}: work seat serves '{part.Serves}': only tend is in M1 (a site's seat comes from its header)");
                            bTend[b] = tB.Count;
                            tB.Add(b); tSeats.Add((int)part.Need("seats"));
                            break;
                        default:
                            throw new DataException($"{def.Id}: part {part.Type} is not in M1 yet");
                    }
                }
                if (!anyPart) throw new DataException($"{def.Id} has no parts");
                bLife.Add(life);
                if (def.Special is { } sp)
                {
                    if (sp.Kind != "airlock") throw new DataException($"{def.Id}: unknown special '{sp.Kind}'");
                    aB.Add(b); aN.Add(SiteNet[s, ResPower]); aS.Add(s);
                    aW.Add(sp.Need("pump_kw") * 1000); aC.Add(sp.Need("cycle_min") * 60); aV.Add(sp.Need("vestibule_m3")); aP.Add(sp.Need("pump_down_kpa") * 1000);
                }
            }
        }

        BId = bId.ToArray(); BKind = bKind.ToArray(); BName = bName.ToArray(); BSite = bSite.ToArray(); BBand = bBand.ToArray(); BLifeS = bLife.ToArray();
        BX = bX.ToArray(); BY = bY.ToArray(); BRot = bRot.ToArray(); BHalfX = bHx.ToArray(); BHalfY = bHy.ToArray();
        BIndoor = bIndoor.ToArray(); BSwitchable = bSwitch.ToArray(); BAirlock = bAirlock.ToArray();
        BState = bState.ToArray(); BWork = bWork.ToArray(); BTend = bTend.ToArray();
        SKey = sKey.ToArray(); GKey = gKey.ToArray(); CInVent = cInVent.ToArray();
        GRadius = gRad.ToArray(); GHub = gHub.ToArray(); GCp = gCp.ToArray(); GCutIn = gCi.ToArray(); GRated = gRt.ToArray(); GCutOut = gCo.ToArray();
        WBuilding = wB.ToArray(); WSite = wS.ToArray(); WKitRes = wKr.ToArray(); WKitNet = wKn.ToArray(); WSeats = wSeats.ToArray();
        WKitCap = wCap.ToArray(); WCrateKg = wCrate.ToArray(); WNeedS = wNeed.ToArray(); WToolsW = wTools.ToArray(); WDown = wDown.ToArray();
        TBuilding = tB.ToArray(); TSeats = tSeats.ToArray();
        SBuilding = sB.ToArray(); SRes = sR.ToArray(); SNet = sN.ToArray(); SCap = sCap.ToArray(); SChargeW = sCh.ToArray();
        SDischargeW = sDis.ToArray(); SVolume = sVol.ToArray(); SLeakPerS = sLeak.ToArray(); SAir = sAir.ToArray();
        CBuilding = cB.ToArray(); CName = cName.ToArray(); CMinLoad = cMin.ToArray();
        CInStart = cInS.ToArray(); CInCount = cInC.ToArray(); CInRes = inRes.ToArray(); CInNet = inNet.ToArray(); CInRate = inRate.ToArray();
        COutStart = cOutS.ToArray(); COutCount = cOutC.ToArray(); COutNet = outNet.ToArray(); COutVent = outVent.ToArray(); COutRate = outRate.ToArray();
        foreach (var fixedLabel in new[] { "leak", "airlock", "spill" }) Vent(fixedLabel);
        VentLabels = vents.ToArray();
        GBuilding = gB.ToArray(); GNet = gN.ToArray(); GLaw = gL.ToArray(); GArea = gA.ToArray(); GEff = gE.ToArray(); GDustPerSol = gD.ToArray();
        GRatedW = gW.ToArray(); GFadePerYear = gF.ToArray(); GRampS = gRa.ToArray(); GLifeYears = gLi.ToArray();
        PBuilding = pB.ToArray(); PNet = pN.ToArray(); PSite = pS.ToArray(); PSeats = pSeats.ToArray(); PPowerW = pW.ToArray(); PBand = pBand.ToArray();
        ABuilding = aB.ToArray(); APowerNet = aN.ToArray(); ASite = aS.ToArray(); APumpW = aW.ToArray(); ACycleS = aC.ToArray(); AVestibuleM3 = aV.ToArray(); APumpDownPa = aP.ToArray();
        StartStore.AddRange(startLevels);

        // ---- nets: stores, volumes, capacity, efficiency, targets
        NetVolume = new double[N]; NetCap = new double[N]; NetFinite = new bool[N];
        NetEffIn = new double[N]; NetEffOut = new double[N]; NetFillKg = new double[N]; NetDrainKg = new double[N];
        var counts = new int[N + 1];
        for (int i = 0; i < SNet.Length; i++) counts[SNet[i] + 1]++;
        for (int n = 0; n < N; n++) counts[n + 1] += counts[n];
        NetStoreStart = (int[])counts.Clone();
        NetStoreList = new int[SNet.Length];
        var cur = (int[])counts.Clone();
        for (int i = 0; i < SNet.Length; i++) NetStoreList[cur[SNet[i]]++] = i;
        for (int i = 0; i < SNet.Length; i++)
        {
            int n = SNet[i];
            if (SAir[i]) NetVolume[n] += SVolume[i]; // each gas net of a pool sums the pool's volumes once
            else { NetCap[n] += SCap[i]; NetFinite[n] = true; }
        }
        for (int n = 0; n < N; n++)
        {
            NetEffIn[n] = NetEffOut[n] = netEffSet[n] ? netEff[n] : 1.0;
            NetFillKg[n] = NetDrainKg[n] = double.NaN;
            int r = NetRes[n];
            if (!Spine.StoreTargets.TryGetValue(ResId[r], out var t)) continue;
            if (ResKind[r] == ResourceKind.Gas)
            {
                if (t.FillToKpa is { } f) NetFillKg[n] = Gas.MassKg(f * 1000, NetVolume[n], tempK, ResMolar[r], gasR);
                if (t.DrainToKpa is { } d) NetDrainKg[n] = Gas.MassKg(d * 1000, NetVolume[n], tempK, ResMolar[r], gasR);
            }
            else
            {
                if (t.FillToFrac is { } f) NetFillKg[n] = f * NetCap[n];
                if (t.DrainToKg is { } d) NetDrainKg[n] = d;
            }
        }

        // ---- crew body, per person per second
        var crew = data.Crew;
        CrewO2 = crew.Need("o2_kg_d") / DayS;
        CrewWater = crew.Need("water_kg_d") / DayS;
        CrewFood = crew.Need("food_kg_d") / DayS;
        CrewCo2FromFood = (crew.Need("co2_kg_d") - crew.Need("o2_kg_d")) / DayS;
        CrewMetabolicWater = crew.Need("metabolic_water_kg_d") / DayS;
        CrewSolids = CrewFood - CrewCo2FromFood - CrewMetabolicWater;
        if (CrewCo2FromFood < 0 || CrewSolids < 0) throw new DataException("crew.json: the food split goes negative (co2 - o2 + metabolic water > food)");

        // ---- demand template
        var dNet = new List<int>(); var dConv = new List<int>(); var dOwner = new List<int>(); var dBand = new List<int>(); var dKind = new List<int>(); var dIdx = new List<int>(); var dPart = new List<string>();
        for (int c = 0; c < CBuilding.Length; c++)
            for (int k = 0; k < CInCount[c]; k++)
            {
                int i = CInStart[c] + k;
                if (CInNet[i] < 0) continue; // an intake from outside: nobody else asks for Mars air
                dNet.Add(CInNet[i]); dConv.Add(c); dOwner.Add(CBuilding[c]); dBand.Add(ConvBand[c]); dKind.Add(0); dIdx.Add(i); dPart.Add(CName[c]);
            }
        PlaceDemand = new int[PBuilding.Length];
        for (int p = 0; p < PBuilding.Length; p++)
        {
            PlaceDemand[p] = dNet.Count;
            dNet.Add(PNet[p]); dConv.Add(-1); dOwner.Add(PBuilding[p]); dBand.Add(PBand[p]); dKind.Add(1); dIdx.Add(p); dPart.Add("Beds");
        }
        CrewDemandO2 = new int[S]; CrewDemandWater = new int[S]; CrewDemandFood = new int[S];
        int ls = Spine.BandIndex(Spine.BandOf.TryGetValue("breathing", out var bb) ? bb : "life_support");
        int lw = Spine.BandIndex(Spine.BandOf.TryGetValue("drinking", out var bw) ? bw : "life_support");
        int lf = Spine.BandIndex(Spine.BandOf.TryGetValue("eating", out var bf) ? bf : "life_support");
        var firstPlace = Enumerable.Repeat(-1, S).ToArray();
        for (int p = PBuilding.Length - 1; p >= 0; p--) firstPlace[PSite[p]] = PBuilding[p];
        int homeOf(int s) => firstPlace[s];
        for (int s = 0; s < S; s++)
        {
            int owner = homeOf(s);
            CrewDemandO2[s] = CrewDemandWater[s] = CrewDemandFood[s] = -1;
            if (owner < 0) continue;
            CrewDemandO2[s] = dNet.Count; dNet.Add(SiteNet[s, ResO2]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(ls); dKind.Add(2); dIdx.Add(s); dPart.Add("Breathing");
            CrewDemandWater[s] = dNet.Count; dNet.Add(SiteNet[s, ResWaterClean]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(lw); dKind.Add(2); dIdx.Add(s); dPart.Add("Drinking");
            CrewDemandFood[s] = dNet.Count; dNet.Add(SiteNet[s, ResFood]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(lf); dKind.Add(2); dIdx.Add(s); dPart.Add("Eating");
        }
        AirlockDemand = new int[ABuilding.Length];
        int la = Spine.BandIndex(Spine.BandOf.TryGetValue("airlock", out var ba) ? ba : "life_support");
        for (int a = 0; a < ABuilding.Length; a++)
        {
            AirlockDemand[a] = dNet.Count;
            dNet.Add(APowerNet[a]); dConv.Add(-1); dOwner.Add(ABuilding[a]); dBand.Add(la); dKind.Add(3); dIdx.Add(a); dPart.Add("Lock pump");
        }
        WToolDemand = new int[WBuilding.Length]; WPickupDemand = new int[WBuilding.Length];
        for (int w = 0; w < WBuilding.Length; w++)
        {
            int owner = WBuilding[w];
            WToolDemand[w] = dNet.Count;
            dNet.Add(SiteNet[WSite[w], ResPower]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(construction); dKind.Add(4); dIdx.Add(w); dPart.Add("Tools");
            WPickupDemand[w] = -1;
            if (WKitNet[w] < 0) continue;
            WPickupDemand[w] = dNet.Count;
            dNet.Add(WKitNet[w]); dConv.Add(-1); dOwner.Add(owner); dBand.Add(construction); dKind.Add(5); dIdx.Add(w); dPart.Add("Kit");
        }
        DemandCount = dNet.Count;
        DNet = dNet.ToArray(); DConv = dConv.ToArray(); DOwner = dOwner.ToArray(); DBandBase = dBand.ToArray(); DKind = dKind.ToArray(); DIndex = dIdx.ToArray(); DPart = dPart.ToArray();

        // homes per site, for colonists
        SiteHome = new int[S];
        for (int s = 0; s < S; s++) SiteHome[s] = homeOf(s);
        SitePlaceDemand = Enumerable.Repeat(-1, S).ToArray();
        for (int p = PBuilding.Length - 1; p >= 0; p--) SitePlaceDemand[PSite[p]] = PlaceDemand[p];
        SiteBeds = new double[S];
        for (int p = 0; p < PBuilding.Length; p++) SiteBeds[PSite[p]] += PSeats[p];
        Copies = plan.Copies;
        CrewCount = plan.CrewCount;

        // where colonists can go: each site's airlock and its outdoor buildings (no air volume, not an airlock)
        SiteAirlock = Enumerable.Repeat(-1, S).ToArray();
        for (int a = ABuilding.Length - 1; a >= 0; a--) SiteAirlock[ASite[a]] = a;
        var outCount = new int[S + 1];
        bool Chore(int b) => !BIndoor[b] && BAirlock[b] < 0 && BState[b] == LayoutEntry.Standing;
        for (int b = 0; b < BId.Length; b++) if (Chore(b)) outCount[BSite[b] + 1]++;
        for (int s = 0; s < S; s++) outCount[s + 1] += outCount[s];
        SiteOutStart = (int[])outCount.Clone();
        SiteOutList = new int[outCount[S]];
        var oc = (int[])outCount.Clone();
        for (int b = 0; b < BId.Length; b++) if (Chore(b)) SiteOutList[oc[BSite[b]]++] = b;
        (SiteWorkStart, SiteWorkList) = PerSite(S, WBuilding.Length, w => WSite[w]);
        SitePad = Enumerable.Repeat(-1, S).ToArray();
        for (int i = 0; i < SRes.Length; i++)
            if (ResIsKit[SRes[i]] && SitePad[BSite[SBuilding[i]]] < 0) SitePad[BSite[SBuilding[i]]] = SBuilding[i];
        (SiteTendStart, SiteTendList) = PerSite(S, TBuilding.Length, t => BSite[TBuilding[t]]);
    }

    /// <summary>Items grouped by site, in their own order: (start per site, list).</summary>
    static (int[] Start, int[] List) PerSite(int sites, int count, Func<int, int> siteOf)
    {
        var start = new int[sites + 1];
        for (int i = 0; i < count; i++) start[siteOf(i) + 1]++;
        for (int s = 0; s < sites; s++) start[s + 1] += start[s];
        var list = new int[count];
        var cur = (int[])start.Clone();
        for (int i = 0; i < count; i++) list[cur[siteOf(i)]++] = i;
        return (start, list);
    }

    public readonly int[] SiteAirlock;               // per site: its first airlock, -1 if none
    public readonly int[] SitePad;                   // per site: the building that holds its kits (a cargo pad), -1 if none
    public readonly int[] SiteOutStart, SiteOutList; // per site: the outdoor buildings a chore can go to

    public readonly List<int> ConvBand = new();
    public readonly List<(int store, double kg)> StartStore;
    public readonly int[] SiteHome;
    public readonly double[] SiteBeds;
    public readonly int[] SitePlaceDemand;
    public readonly int Copies;
    public readonly int CrewCount;
}
