using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.Render.Json;

public static class StudyJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = JavaScriptEncoder.Default,
        NewLine = "\n",
    };

    public static string Report(StudyReport report) => Serialize(report);

    public static string Trace(IReadOnlyList<TraceEntry> trace) => Serialize(trace);

    public static string Serialize<T>(T value)
    {
        var json = JsonSerializer.Serialize(value, Options);
        if (!json.EndsWith('\n'))
            json += "\n";
        return json;
    }

    public static byte[] Bytes(string text) => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
}
