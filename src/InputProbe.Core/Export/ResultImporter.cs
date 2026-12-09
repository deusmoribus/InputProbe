using System.Text.Json;
using System.Text.Json.Serialization;
using InputProbe.Core.Analysis;

namespace InputProbe.Core.Export;

/// <summary>
/// Reads a result someone saved with the Save button (schema "inputprobe-1"), so it can go into History and be
/// compared with one's own runs. The file is untrusted: size is limited, the test must be a known one, and the
/// result is read into the same typed class the program wrote it from — nothing in it is executed or followed.
/// </summary>
public static class ResultImporter
{
    public const int MaxBytes = 5 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
        MaxDepth = 32,
    };

    /// <summary>The result class for each test id the program writes.</summary>
    public static Type? TypeOf(string test) => test switch
    {
        "mouse-delivery" or "controller-delivery" => typeof(DeliveryResult),
        "sensor-dpi" => typeof(DpiResult),
        "sensor-acceleration" => typeof(AccelResult),
        "sensor-tracking" => typeof(TrackingResult),
        "mouse-clicks" or "controller-buttons" => typeof(SwitchResult),
        "keyboard" => typeof(KeyboardResult),
        "controller-idle" => typeof(IdleResult),
        "controller-range" => typeof(RangeResult),
        "mouse-wakeup" => typeof(WakeResult),
        _ => null,
    };

    /// <exception cref="InvalidDataException">Not an InputProbe result, or one this version cannot read.</exception>
    public static (ExportHeader Header, object Result) Read(string json)
    {
        if (json.Length > MaxBytes) throw new InvalidDataException("The file is too large for an InputProbe result.");
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 }); }
        catch (JsonException) { throw new InvalidDataException("The file is not JSON."); }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("schema", out var schema) || schema.GetString() != ResultExporter.SchemaVersion
                || !root.TryGetProperty("header", out var h) || h.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("result", out var r) || r.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("This is not a result saved by InputProbe.");
            ExportHeader header;
            try { header = h.Deserialize<ExportHeader>(Options) ?? throw new InvalidDataException("The header is empty."); }
            catch (JsonException) { throw new InvalidDataException("The header of the file cannot be read."); }
            var type = TypeOf(header.Test ?? "") ?? throw new InvalidDataException($"Unknown test \"{header.Test}\".");
            object result;
            try { result = r.Deserialize(type, Options) ?? throw new InvalidDataException("The result is empty."); }
            catch (JsonException) { throw new InvalidDataException("The result in the file cannot be read."); }
            // Text fields are shown in lists: keep them short and on one line.
            header = header with
            {
                App = Clean(header.App, 40), Version = Clean(header.Version, 20), Device = Clean(header.Device, 120),
                VidPid = Clean(header.VidPid, 20), Connection = Clean(header.Connection, 20), Os = Clean(header.Os, 80),
            };
            return (header, result);
        }
    }

    private static string Clean(string? s, int max)
    {
        s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > max ? s[..max] : s;
    }
}
