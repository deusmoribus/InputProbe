using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using InputProbe.Core.Analysis;

namespace InputProbe.Core.Export;

/// <summary>Context written next to every result. Holds no user name, computer name or device path.</summary>
public sealed record ExportHeader(string App, string Version, string Test, DateTimeOffset At, string Device, string VidPid, string Connection, string Os);

public static class ResultExporter
{
    public const string SchemaVersion = "inputprobe-1";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string ToJson(ExportHeader header, object result, bool includeSeries = false)
    {
        object body = result;
        if (!includeSeries && result is DeliveryResult d)
        {
            // The per-report series can be large; it goes to the CSV instead.
            body = new
            {
                d.Status, d.StatusKey, d.Reports, d.DurationS, d.AverageHz, d.NominalHz, d.NominalFromUser, d.NominalStandard,
                d.PeriodUs, d.MedianUs, d.IqrUs, d.P01Us, d.P99Us, d.P999Us, d.MaxUs, d.BatchedPct, d.Gaps, d.Delayed, d.SlowGaps,
                d.MissedSlots, d.DeliveredPct, d.SlowSharePct, d.LongestGapUs, d.LongestGapAtS, d.Score, d.Notes,
                d.Histogram, // 61 numbers: lets an imported run be compared as a histogram too
                d.HostChecked, d.HostStalls, d.HostLongestStallMs, d.HostGapsChecked, d.HostGapsInStalls, d.RepeatScores,
            };
        }
        return JsonSerializer.Serialize(new { schema = SchemaVersion, header, result = body }, Options);
    }

    public static string DeliveryCsv(DeliveryResult d)
    {
        var sb = new StringBuilder();
        sb.AppendLine("index,time_s,interval_us,class");
        var inv = CultureInfo.InvariantCulture;
        for (int i = 0; i < d.TimeS.Length; i++)
            sb.Append(i).Append(',').Append(d.TimeS[i].ToString("0.000000", inv)).Append(',')
              .Append(d.IntervalUs[i].ToString("0.0", inv)).Append(',').Append(d.Classes[i]).AppendLine();
        return sb.ToString();
    }
}
