using System.Globalization;
using System.Text.Json;
using MarsColony.Data;

namespace MarsColony.World;

/// <summary>
/// The map's data file (data/world.json) by dotted path ("terrain.ground.craters.per_area"), every leaf a
/// <c>{ "value", "unit", "status", "source", "note" }</c>. A small copy of the old game's DataSet, kept to its calls so the generators
/// came over as they were; numbers are read in the unit the caller asks for (a few conversions, below), never guessed.
/// </summary>
public sealed class DataSet
{
    readonly Dictionary<string, DataValue> _values = new(StringComparer.Ordinal);

    public string File { get; }

    public DataSet(string file, string json)
    {
        File = file;
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        Walk(doc.RootElement, "");
    }

    public static DataSet Load(string path) => new(Path.GetFileName(path), System.IO.File.ReadAllText(path));

    void Walk(JsonElement e, string prefix)
    {
        foreach (var p in e.EnumerateObject())
        {
            if (p.Name.StartsWith('_')) continue;   // _about, _note: words for people
            string path = prefix.Length == 0 ? p.Name : prefix + "." + p.Name;
            if (p.Value.ValueKind != JsonValueKind.Object) throw new DataException($"{File}: '{path}' must be a {{ value, unit, status }} or a group.");
            if (p.Value.TryGetProperty("value", out var v))
            {
                string unit = p.Value.TryGetProperty("unit", out var u) && u.ValueKind == JsonValueKind.String ? u.GetString()! : "1";
                if (!p.Value.TryGetProperty("status", out _)) throw new DataException($"{File}: '{path}' has no status (sourced, derived, placeholder, lever or assumption).");
                _values[path] = new DataValue(File, path, v.Clone(), unit);
            }
            else Walk(p.Value, path);
        }
    }

    public bool Has(string path) => _values.ContainsKey(path);

    public DataValue Get(string path) => _values.TryGetValue(path, out var v) ? v : throw new DataException($"{File}: no value at '{path}'.");

    public double Number(string path, string unit) => Get(path).Number(unit);
}

/// <summary>One leaf of the map's data.</summary>
public sealed class DataValue(string file, string path, JsonElement raw, string unit)
{
    public string Unit { get; } = unit;

    public double Number(string unit) => Convert(Read(raw), unit);

    public double[] Numbers(string unit)
    {
        if (raw.ValueKind != JsonValueKind.Array) throw Error("must be an array of numbers");
        return raw.EnumerateArray().Select(e => Convert(Read(e), unit)).ToArray();
    }

    public double[][] Table()
    {
        if (raw.ValueKind != JsonValueKind.Array) throw Error("must be a table (array of arrays of numbers)");
        return raw.EnumerateArray().Select(row => row.ValueKind == JsonValueKind.Array ? row.EnumerateArray().Select(Read).ToArray() : throw Error("must be a table")).ToArray();
    }

    public int Int32() => raw.ValueKind == JsonValueKind.Number && raw.TryGetInt32(out var v) ? v : throw Error("must be a whole number");

    public ulong UInt64() => raw.ValueKind == JsonValueKind.Number && raw.TryGetUInt64(out var v) ? v : throw Error("must be a whole number from 0 up");

    public bool Bool() => raw.ValueKind is JsonValueKind.True or JsonValueKind.False ? raw.GetBoolean() : throw Error("must be true or false");

    public string[] Texts()
    {
        if (raw.ValueKind != JsonValueKind.Array) throw Error("must be an array of strings");
        return raw.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : throw Error("must be an array of strings")).ToArray();
    }

    double Read(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetDouble() : throw Error("must be a number");

    // the conversions the map's data needs: the data's unit to the one the code asks for
    double Convert(double v, string want)
    {
        string have = Unit;
        if (have == want) return v;
        if (Dimensionless(have) && Dimensionless(want)) return v;
        return (have, want) switch
        {
            ("per km2", "1/m2") => v * 1e-6,
            ("1/km2", "1/m2") => v * 1e-6,
            ("m3/h", "m3/s") => v / 3600,
            ("h", "s") => v * 3600,
            ("min", "s") => v * 60,
            ("km", "m") => v * 1000,
            _ => throw Error($"is in '{have}' and cannot be read as '{want}'"),
        };
    }

    static bool Dimensionless(string u) => u is "1" or "-" or "kg/kg" or "";

    DataException Error(string message) => new(string.Create(CultureInfo.InvariantCulture, $"{file}: '{path}' {message}."));
}

/// <summary>Portable deterministic generator (SplitMix64), the same as the old game's: one stream per generator, seeded from the map's seed.</summary>
public sealed class SplitMix64(ulong seed)
{
    ulong _state = seed;

    public ulong NextU64()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    public double Uniform(double a, double b) => a + (b - a) * ((NextU64() >> 11) * (1.0 / 9007199254740992.0));
}
