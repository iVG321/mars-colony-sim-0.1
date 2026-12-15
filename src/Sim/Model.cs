using MarsColony.Data;
using MarsColony.Laws;

namespace MarsColony.Sim;

/// <summary>
/// The colony's shape, compiled once from data: buildings, their parts as flat arrays, the nets and the demand
/// template. Never changes during a run, so a forecast copy shares it. Mutable state lives in <see cref="Colony"/>.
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
    public int BuildingCount => BId.Length;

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
    public readonly int[] CInStart, CInCount, CInRes, CInNet; public readonly double[] CInRate;
    public readonly int[] COutStart, COutCount, COutNet, COutVent; public readonly double[] COutRate;
    public readonly string[] VentLabels;
    public int ConvCount => CBuilding.Length;

    // generators
    public readonly int[] GBuilding, GNet, GLaw; // 0 solar, 1 fission
    public readonly double[] GArea, GEff, GDustPerSol, GRatedW, GFadePerYear, GRampS, GLifeYears;

    // places
    public readonly int[] PBuilding, PNet, PSite;
    public readonly double[] PSeats, PPowerW;
    public readonly int[] PBand;

    // airlocks (special, fenced: posts a want, never cuts)
    public readonly int[] ABuilding, APowerNet, ASite;
    public readonly double[] APumpW, ACycleS, AVestibuleM3, APumpDownPa;

    // demand template: converter inputs first (contiguous per converter), then places, crew, airlocks
    public readonly int DemandCount;
    public readonly int[] DNet, DConv, DOwner, DBandBase, DKind, DIndex; // kind: 0 conv, 1 place, 2 crew, 3 airlock
    public readonly string[] DPart;
    public readonly int[] CrewDemandO2, CrewDemandWater, CrewDemandFood; // per site, -1 if none
    public readonly int[] PlaceDemand, AirlockDemand;

    // crew body (per second, per person)
    public readonly double CrewO2, CrewWater, CrewFood, CrewCo2FromFood, CrewMetabolicWater, CrewSolids;

    public Model(GameData data, ScenarioDef scen, int crewTarget)
    {
        Data = data; Spine = data.Spine; Bands = Spine.Bands.Length;
        Dt = data.Law("tick"); SolS = data.Law("sol_length"); DayS = data.Law("earth_day"); YearS = data.Law("earth_year");

        ResId = data.Resources.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        ResKind = ResId.Select(r => data.Resources[r].Kind).ToArray();
        ResMolar = ResId.Select(r => data.Resources[r].MolarMass).ToArray();
        int R(string id) { int i = Array.IndexOf(ResId, id); return i >= 0 ? i : throw new DataException($"resource '{id}' missing from resources.json"); }
        ResPower = R("power"); ResO2 = R("o2"); ResCo2 = R("co2"); ResN2 = R("n2");
        ResWaterClean = R("water_clean"); ResWaterDirty = R("water_dirty"); ResFood = R("food"); ResWaste = R("waste");

        // ---- expand the scenario for scale: copy the sites until crewTarget colonists have homes
        var sites = new List<(string id, double x, double y, List<PlacedBuilding> b)>();
        var links = new List<LinkDef>(scen.Links);
        int copies = Math.Max(1, (int)Math.Ceiling(crewTarget / (double)(scen.CrewPerSite * scen.Sites.Count)));
        for (int k = 0; k < copies; k++)
        {
            foreach (var s in scen.Sites)
            {
                string sid = k == 0 ? s.Id : $"{s.Id}@{k}";
                var bl = s.Buildings.Select(b => new PlacedBuilding { Kind = b.Kind, Id = k == 0 ? b.Id : $"{b.Id}@{k}", Start = b.Start, X = b.X, Y = b.Y, Rot = b.Rot }).ToList();
                if (copies > 1 && scen.Scale != null)
                    for (int e = 0; e < scen.Scale.ExtraPerSite.Length; e++)
                    {
                        var at = e < scen.Scale.ExtraAt.Count ? scen.Scale.ExtraAt[e] : (0.0, 0.0);
                        string extra = scen.Scale.ExtraPerSite[e];
                        bl.Add(new PlacedBuilding { Kind = extra, Id = $"{extra}@{k}", Start = new Dictionary<string, double>(), X = at.Item1, Y = at.Item2 });
                    }
                double spacing = scen.Scale?.SpacingM ?? 50;
                sites.Add((sid, s.X + spacing * (k % 25), s.Y + spacing * (k / 25), bl));
                if (k > 0 && scen.Scale != null) links.Add(new LinkDef(scen.Scale.Link, scen.Sites[0].Id, sid));
            }
        }
        int S = sites.Count;
        SiteId = sites.Select(s => s.id).ToArray();
        SiteX = sites.Select(s => s.x).ToArray();
        SiteY = sites.Select(s => s.y).ToArray();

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
        var sB = new List<int>(); var sR = new List<int>(); var sN = new List<int>(); var sCap = new List<double>();
        var sCh = new List<double>(); var sDis = new List<double>(); var sVol = new List<double>(); var sLeak = new List<double>(); var sAir = new List<bool>();
        var netEff = new double[N]; var netEffSet = new bool[N];
        var cB = new List<int>(); var cName = new List<string>(); var cMin = new List<double>();
        var cInS = new List<int>(); var cInC = new List<int>(); var inRes = new List<int>(); var inNet = new List<int>(); var inRate = new List<double>();
        var cOutS = new List<int>(); var cOutC = new List<int>(); var outNet = new List<int>(); var outVent = new List<int>(); var outRate = new List<double>();
        var vents = new List<string>();
        var gB = new List<int>(); var gN = new List<int>(); var gL = new List<int>();
        var gA = new List<double>(); var gE = new List<double>(); var gD = new List<double>(); var gW = new List<double>(); var gF = new List<double>(); var gRa = new List<double>(); var gLi = new List<double>();
        var pB = new List<int>(); var pN = new List<int>(); var pS = new List<int>(); var pSeats = new List<double>(); var pW = new List<double>(); var pBand = new List<int>();
        var aB = new List<int>(); var aN = new List<int>(); var aS = new List<int>(); var aW = new List<double>(); var aC = new List<double>(); var aV = new List<double>(); var aP = new List<double>();
        var startLevels = new List<(int store, double kg)>();
        StartStore = new List<(int, double)>();

        double gasR = data.Law("gas_constant"), tempK = data.Law("cabin_temp");
        int Vent(string label) { int i = vents.IndexOf(label); if (i < 0) { i = vents.Count; vents.Add(label); } return i; }

        for (int s = 0; s < S; s++)
        {
            foreach (var pb in sites[s].b)
            {
                var def = data.Buildings.TryGetValue(pb.Kind, out var dd) ? dd : throw new DataException($"unknown building kind '{pb.Kind}'");
                int b = bId.Count;
                int famBand = Spine.BandIndex(Spine.FamilyBand[def.Family]);
                bId.Add(pb.Id); bKind.Add(def.Id); bName.Add(def.Name); bSite.Add(s); bBand.Add(famBand);
                bool turned = ((int)Math.Round(pb.Rot / 90.0) & 1) == 1;
                bX.Add(sites[s].x + pb.X); bY.Add(sites[s].y + pb.Y); bRot.Add(pb.Rot);
                bHx.Add((turned ? def.FootprintD : def.FootprintW) / 2); bHy.Add((turned ? def.FootprintW : def.FootprintD) / 2);
                bIndoor.Add(def.Parts.Any(p => p.Type == PartType.AirVolume));
                bSwitch.Add(def.Special != null || def.Parts.Any(p => p.Type is PartType.Converter or PartType.Generator or PartType.Place));
                bAirlock.Add(def.Special?.Kind == "airlock" ? aB.Count : -1);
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
                        case PartType.Store:
                        {
                            int r = R(part.Resource ?? throw new DataException($"{def.Id}: store needs a resource"));
                            int n = SiteNet[s, r];
                            int si = sN.Count;
                            if (ResKind[r] == ResourceKind.Energy)
                            {
                                double cap = part.Need("capacity_kwh") * 3.6e6;
                                double rt = part.Need("round_trip");
                                sCap.Add(cap); sCh.Add(part.Need("charge_kw") * 1000); sDis.Add(part.Need("discharge_kw") * 1000);
                                double eff = Math.Sqrt(rt);
                                if (netEffSet[n] && Math.Abs(netEff[n] - eff) > 1e-12) throw new DataException($"{def.Id}: batteries on one net must share a round trip (M1)");
                                netEff[n] = eff; netEffSet[n] = true;
                                if (pb.Start.TryGetValue("power_frac", out var f)) startLevels.Add((si, f * cap));
                            }
                            else
                            {
                                double cap = part.Need("capacity_kg");
                                sCap.Add(cap); sCh.Add(double.PositiveInfinity); sDis.Add(double.PositiveInfinity);
                                if (pb.Start.TryGetValue(ResId[r] + "_kg", out var kg))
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
                                int r = R(f.Resource ?? throw new DataException($"{def.Id}: an input cannot be a vent"));
                                inRes.Add(r); inNet.Add(SiteNet[s, r]); inRate.Add(f.PerSecond);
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
                            gB.Add(b); gN.Add(SiteNet[s, ResPower]);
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
        SBuilding = sB.ToArray(); SRes = sR.ToArray(); SNet = sN.ToArray(); SCap = sCap.ToArray(); SChargeW = sCh.ToArray();
        SDischargeW = sDis.ToArray(); SVolume = sVol.ToArray(); SLeakPerS = sLeak.ToArray(); SAir = sAir.ToArray();
        CBuilding = cB.ToArray(); CName = cName.ToArray(); CMinLoad = cMin.ToArray();
        CInStart = cInS.ToArray(); CInCount = cInC.ToArray(); CInRes = inRes.ToArray(); CInNet = inNet.ToArray(); CInRate = inRate.ToArray();
        COutStart = cOutS.ToArray(); COutCount = cOutC.ToArray(); COutNet = outNet.ToArray(); COutVent = outVent.ToArray(); COutRate = outRate.ToArray();
        VentLabels = vents.Concat(new[] { "leak", "airlock", "spill" }).Distinct().ToArray();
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
        DemandCount = dNet.Count;
        DNet = dNet.ToArray(); DConv = dConv.ToArray(); DOwner = dOwner.ToArray(); DBandBase = dBand.ToArray(); DKind = dKind.ToArray(); DIndex = dIdx.ToArray(); DPart = dPart.ToArray();

        // homes per site, for colonists
        SiteHome = new int[S];
        for (int s = 0; s < S; s++) SiteHome[s] = homeOf(s);
        SitePlaceDemand = Enumerable.Repeat(-1, S).ToArray();
        for (int p = PBuilding.Length - 1; p >= 0; p--) SitePlaceDemand[PSite[p]] = PlaceDemand[p];
        SiteBeds = new double[S];
        for (int p = 0; p < PBuilding.Length; p++) SiteBeds[PSite[p]] += PSeats[p];
        Copies = copies;
        CrewCount = crewTarget > 0 ? crewTarget : scen.CrewPerSite * scen.Sites.Count;

        // where colonists can go: each site's airlock and its outdoor buildings (no air volume, not an airlock)
        SiteAirlock = Enumerable.Repeat(-1, S).ToArray();
        for (int a = ABuilding.Length - 1; a >= 0; a--) SiteAirlock[ASite[a]] = a;
        var outCount = new int[S + 1];
        for (int b = 0; b < BId.Length; b++) if (!BIndoor[b] && BAirlock[b] < 0) outCount[BSite[b] + 1]++;
        for (int s = 0; s < S; s++) outCount[s + 1] += outCount[s];
        SiteOutStart = (int[])outCount.Clone();
        SiteOutList = new int[outCount[S]];
        var oc = (int[])outCount.Clone();
        for (int b = 0; b < BId.Length; b++) if (!BIndoor[b] && BAirlock[b] < 0) SiteOutList[oc[BSite[b]]++] = b;
    }

    public readonly int[] SiteAirlock;               // per site: its first airlock, -1 if none
    public readonly int[] SiteOutStart, SiteOutList; // per site: the outdoor buildings a chore can go to

    public readonly List<int> ConvBand = new();
    public readonly List<(int store, double kg)> StartStore;
    public readonly int[] SiteHome;
    public readonly double[] SiteBeds;
    public readonly int[] SitePlaceDemand;
    public readonly int Copies;
    public readonly int CrewCount;
}
