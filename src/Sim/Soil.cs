using MarsColony.Laws;
using MarsColony.Snapshot;

namespace MarsColony.Sim;

/// <summary>
/// The soil in the greenhouses' beds (data/buildings/food.json, law "soil"; food and soil, 12-23). It starts as washed Mars dirt and grows a small share of what black
/// soil would (laws.json soil_raw_share). Every kilo of compost dug in makes it better, and the crop's own roots and leaves add to it, over years. One number per bed
/// building: the organic matter in it (kg), counted in the mass ledger. Its fertility holds the crop's run down, so light, water and CO2 go down with the harvest.
/// Taken down, a greenhouse gives its good soil back as compost, for the next one's beds.
/// And Earth's silence: how many sols the food and water would last if no ship ever came again (earth.json quiet).
/// Cost: one exponential per bed building a tick; the crop reads it. The silence is measured once a sol.
/// </summary>
public sealed partial class Colony
{
    internal const byte HeldSoil = 15;   // Snapshot.HeldWhy.Soil: the beds hold all the compost they can use

    // ---- state (saved, copied by Clone)
    double[] _soilKg = Array.Empty<double>();    // per bed building (Model.SoBuilding): organic matter in the beds
    double[] _soilSolKg = Array.Empty<double>(); // what it held at the last sol's measure, and what it gained in the sol before that
    double[] _soilGainKg = Array.Empty<double>();
    double _quietS = -1;                         // when the silence was last measured
    double _quietMade, _quietWater, _quietWaterIn; // then: food grown since sol 0, clean water held; clean water landed since
    double _grownKgS = double.NaN, _waterKgS = double.NaN; // food grown, and what the clean water moves by without Earth (kg/s), over the last sols

    [NotSaved] double[] _fertile = Array.Empty<double>(); // per bed building, this tick: the share of black soil's harvest it gives

    void InitSoil()
    {
        InitSoilFor(M);
        for (int i = 0; i < _soilKg.Length; i++) _soilKg[i] = _soilSolKg[i] = M.SoStartKg[i];
    }

    void CopySoil(Colony o)
    {
        _soilKg = (double[])o._soilKg.Clone(); _soilSolKg = (double[])o._soilSolKg.Clone(); _soilGainKg = (double[])o._soilGainKg.Clone();
        (_quietS, _quietMade, _quietWater, _quietWaterIn, _grownKgS, _waterKgS) = (o._quietS, o._quietMade, o._quietWater, o._quietWaterIn, o._grownKgS, o._waterKgS);
    }

    /// <summary>Beds keep their soil by their building; those of one that is gone go back to its site's compost heap.</summary>
    void RelayoutSoil(Model old, Model m, List<(int Site, int Res, double Kg)> back)
    {
        double[] kg = _soilKg, sol = _soilSolKg, gain = _soilGainKg;
        InitSoilFor(m);
        for (int q = 0; q < old.SoBuilding.Length; q++)
        {
            string id = old.BId[old.SoBuilding[q]];
            int p = Array.FindIndex(m.SoBuilding, b => m.BId[b] == id);
            if (p >= 0) (_soilKg[p], _soilSolKg[p], _soilGainKg[p]) = (kg[q], sol[q], gain[q]);
            else if (kg[q] > 0) back.Add((old.BSite[old.SoBuilding[q]], m.ResCompost, kg[q]));
        }
    }

    void InitSoilFor(Model m) { int n = m.SoBuilding.Length; _soilKg = new double[n]; _soilSolKg = new double[n]; _soilGainKg = new double[n]; }

    /// <summary>The share of black soil's harvest bed building p gives now.</summary>
    double Fertile(int p) => Crop.SoilShare(_soilKg[p] / M.SoAreaM2[p], M.SoilRawShare, M.SoilFullKgM2, M.SoilScaleKgM2);

    void PoseSoil()
    {
        int n = M.SoBuilding.Length;
        if (_fertile.Length != n) _fertile = new double[n];
        for (int p = 0; p < n; p++) _fertile[p] = Fertile(p);
    }

    /// <summary>How far the digging in of compost wants to run: up to what the beds can still use.</summary>
    double DigInWant(int c, double dt)
    {
        int p = M.CSoil[c];
        return Math.Clamp((M.SoilFullKgM2 * M.SoAreaM2[p] - _soilKg[p]) / (M.CInRate[M.CInStart[c]] * dt), 0, 1);
    }

    double SoilMassKg() { double sum = 0; foreach (double kg in _soilKg) sum += kg; return sum; }

    /// <summary>Once a sol: what the beds gained, what was grown, and what the water moved by with Earth's tanks left out.</summary>
    void QuietStep(double t)
    {
        double span = t - _quietS;
        if (_quietS >= 0 && span < M.SolS) return;
        double made = _made[M.ResFood], water = StockOf(M.ResWaterClean);
        if (_quietS >= 0)
        {
            double keep = Math.Exp(-span / (_e.QuietSettleSols * M.SolS));
            double grown = (made - _quietMade) / span, moved = (water - _quietWater - _quietWaterIn) / span;
            _grownKgS = double.IsNaN(_grownKgS) ? grown : grown + (_grownKgS - grown) * keep;
            _waterKgS = double.IsNaN(_waterKgS) ? moved : moved + (_waterKgS - moved) * keep;
            for (int p = 0; p < _soilKg.Length; p++) { _soilGainKg[p] = (_soilKg[p] - _soilSolKg[p]) * M.SolS / span; _soilSolKg[p] = _soilKg[p]; }
        }
        (_quietS, _quietMade, _quietWater, _quietWaterIn) = (t, made, water, 0);
    }

    /// <summary>A resource in the colony's own stores (kg), field buildings' tanks left out.</summary>
    double StockOf(int res)
    {
        double sum = 0;
        for (int n = 0; n < M.NetCount; n++) if (M.NetRes[n] == res && M.NetOwner[n] < 0) sum += NetLevelNow(n);
        return sum;
    }

    /// <summary>If no ship, seat or capsule ever came again: the sols until the food or the clean water is gone at today's pace, and which goes first
    /// (null and infinity: neither, what is made here keeps up).</summary>
    (double Sols, string? First) Quiet()
    {
        var m = M;
        if (AliveCount == 0) return (0, null);
        double eats = AliveCount * m.CrewFood * Portion - (double.IsNaN(_grownKgS) ? 0 : _grownKgS);
        double food = eats > 1e-12 ? StockOf(m.ResFood) / eats / m.SolS : double.PositiveInfinity;
        double water = _waterKgS < -1e-12 ? StockOf(m.ResWaterClean) / -_waterKgS / m.SolS : double.PositiveInfinity;
        double sols = Math.Min(food, water);
        return sols > _e.QuietMostSols ? (double.PositiveInfinity, null) : (sols, food <= water ? m.ResId[m.ResFood] : m.ResId[m.ResWaterClean]);
    }

    double BestSoil() { double best = 0; for (int p = 0; p < _soilKg.Length; p++) best = Math.Max(best, Fertile(p)); return best; }

    SoilSnap? SoilOf(int b)
    {
        int p = Array.IndexOf(M.SoBuilding, b);
        return p < 0 ? null : new SoilSnap(Fertile(p), _soilKg[p], M.SoilFullKgM2 * M.SoAreaM2[p], _soilGainKg[p]);
    }
}
