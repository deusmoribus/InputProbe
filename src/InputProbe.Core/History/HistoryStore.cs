using System.Text.Json;
using System.Text.Json.Serialization;
using InputProbe.Core.Export;

namespace InputProbe.Core.History;

/// <summary>A saved run: when (UTC), which test, which device, its headline numbers and the full result.</summary>
public sealed class RunRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..12];
    public DateTimeOffset AtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string Test { get; init; } = "";
    public string Device { get; init; } = "";
    public string VidPid { get; init; } = "";
    public string Connection { get; init; } = "";
    public string Version { get; init; } = "";
    public List<Metric> Metrics { get; init; } = new();
    public JsonElement? Result { get; init; }
    /// <summary>Read from a file someone saved (History → Import), not measured on this PC.</summary>
    public bool Imported { get; init; }

    public Metric? Get(string name) => Metrics.FirstOrDefault(m => m.Name == name);

    /// <summary>The interval histogram saved with a Delivery run (from 0.5 on), or null for older or other runs.</summary>
    public int[]? Histogram()
    {
        if (Result is not { ValueKind: JsonValueKind.Object } r || !r.TryGetProperty("Histogram", out var h) || h.ValueKind != JsonValueKind.Array) return null;
        var list = new List<int>();
        foreach (var x in h.EnumerateArray()) { if (x.ValueKind != JsonValueKind.Number || !x.TryGetInt32(out int v)) return null; list.Add(v); }
        return list.Count > 0 && list.Sum() > 0 ? list.ToArray() : null;
    }
}

public sealed record CompareRow(string Name, string Unit, string Format, double A, double B, double Delta, int Verdict);

/// <summary>
/// Local run history: one JSON file per run in a folder of the user's profile. Nothing leaves the PC.
/// Times are stored in UTC and shown in local time by the UI.
/// </summary>
public sealed class HistoryStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Folder { get; }

    public HistoryStore(string folder) => Folder = folder;

    public static string DefaultFolder =>
        Path.Combine(DataFolder.Root, "history");

    /// <param name="imported">A result read from a file: it keeps the time it was measured and is marked as imported.</param>
    public RunRecord Add(ExportHeader header, object result, bool imported = false)
    {
        var json = JsonSerializer.SerializeToElement(result, result.GetType(), Options);
        var rec = new RunRecord
        {
            AtUtc = imported ? header.At.ToUniversalTime() : DateTimeOffset.UtcNow, Imported = imported,
            Test = header.Test, Device = header.Device, VidPid = header.VidPid, Connection = header.Connection,
            Version = header.Version, Metrics = Summary.For(result), Result = StripSeries(json),
        };
        Directory.CreateDirectory(Folder);
        File.WriteAllText(PathFor(rec), JsonSerializer.Serialize(rec, Options));
        lock (_gate) _cache?.Add(rec);
        return rec;
    }

    // The folder is read once; Add, Delete and Clear keep the copy in memory up to date, so opening the History
    // tab does not parse every file again. Reload() reads the folder anew.
    private readonly object _gate = new();
    private List<RunRecord>? _cache;

    public List<RunRecord> List()
    {
        lock (_gate)
        {
            _cache ??= ReadAll();
            return _cache.OrderByDescending(r => r.AtUtc).ToList();
        }
    }

    /// <summary>Forgets the copy in memory; the next List() reads the folder again.</summary>
    public void Reload() { lock (_gate) _cache = null; }

    private List<RunRecord> ReadAll()
    {
        var list = new List<RunRecord>();
        if (!Directory.Exists(Folder)) return list;
        foreach (var f in Directory.EnumerateFiles(Folder, "*.json"))
        {
            try { if (JsonSerializer.Deserialize<RunRecord>(File.ReadAllText(f), Options) is { } r) list.Add(r); }
            catch { /* a damaged file is skipped */ }
        }
        return list;
    }

    public void Delete(string id)
    {
        lock (_gate) _cache?.RemoveAll(r => r.Id == id);
        if (!Directory.Exists(Folder)) return;
        foreach (var f in Directory.EnumerateFiles(Folder, $"*-{id}.json")) File.Delete(f);
    }

    public int Clear()
    {
        lock (_gate) _cache = new();
        if (!Directory.Exists(Folder)) return 0;
        int n = 0;
        foreach (var f in Directory.EnumerateFiles(Folder, "*.json")) { File.Delete(f); n++; }
        return n;
    }

    /// <summary>Metric by metric: A (earlier), B (later), the difference and whether B is better (+1), worse (−1) or the same.</summary>
    public static List<CompareRow> Compare(RunRecord a, RunRecord b)
    {
        var rows = new List<CompareRow>();
        foreach (var ma in a.Metrics)
        {
            var mb = b.Get(ma.Name);
            if (mb == null) continue;
            rows.Add(new CompareRow(ma.Name, ma.Unit, ma.Format, ma.Value, mb.Value, mb.Value - ma.Value, Summary.Compare(ma.Better, ma.Value, mb.Value)));
        }
        return rows;
    }

    private string PathFor(RunRecord r) =>
        Path.Combine(Folder, $"{r.AtUtc.UtcDateTime:yyyyMMdd-HHmmss}-{Sanitize(r.Test)}-{r.Id}.json");

    private static string Sanitize(string s) => new(s.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').ToArray());

    /// <summary>The per-report series of a delivery run is large and not needed to compare runs.</summary>
    private static JsonElement StripSeries(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return e;
        var drop = new HashSet<string> { "TimeS", "IntervalUs", "Classes" };
        if (!e.EnumerateObject().Any(p => drop.Contains(p.Name))) return e;
        var dict = e.EnumerateObject().Where(p => !drop.Contains(p.Name)).ToDictionary(p => p.Name, p => p.Value);
        return JsonSerializer.SerializeToElement(dict, Options);
    }
}
