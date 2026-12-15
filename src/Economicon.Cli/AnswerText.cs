// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Cli;

/// <summary>
/// An answer to a state query as text, written from the very JSON the engine answered with: a line a
/// person reads per field, and a bounded list printed the way every listing of the CLI is, behind the
/// numbers that page to its entries. Reading the JSON rather than the state again is what keeps the text
/// and <c>--json</c> from ever disagreeing, whatever shape of answer the engine grows next.
/// </summary>
internal static class AnswerText
{
    public static void Write(string json, TextWriter output)
    {
        using var answer = JsonDocument.Parse(json);
        var root = answer.RootElement;

        // A paged answer says how many rows, samples or components there are in all and which one it
        // starts at; the list's own line says both, so neither is a line of its own.
        var total = root.TryGetProperty("total", out var all) ? all.GetInt32() : 0;
        var from = root.TryGetProperty("from", out var at) ? at.GetInt32() : 0;

        foreach (var field in root.EnumerateObject())
        {
            if (field.Name is "total" or "from")
            {
                continue;
            }

            if (field.Value.ValueKind == JsonValueKind.Array && IsAList(field.Value))
            {
                WriteList(field, total, from, output);
            }
            else if (field.Value.ValueKind == JsonValueKind.Array)
            {
                output.WriteLine($"{field.Name} {Entry(field.Value)}");
            }
            else
            {
                output.WriteLine($"{field.Name} {Scalar(field.Value)}");
            }
        }
    }

    // A list holds one entry per row, sample or component, and an entry is itself a row of values or an
    // object; a field whose value is a flat array of values (a row's own values, a store's column types) is
    // one line. An empty list is a page past the end, which is still a list.
    private static bool IsAList(JsonElement array) =>
        array.GetArrayLength() == 0
        || array[0].ValueKind is JsonValueKind.Array or JsonValueKind.Object;

    private static void WriteList(JsonProperty list, int total, int from, TextWriter output)
    {
        var entries = list.Value.GetArrayLength();
        output.WriteLine(Counted.Line(total, OneOf(list.Name), from, entries));
        for (var at = 0; at < entries; at++)
        {
            output.WriteLine(FormattableString.Invariant($"  {from + at} {Entry(list.Value[at])}"));
        }
    }

    // The field holding a list is named for what it holds many of ("rows", "samples"), and the line saying
    // how many there are names one of them.
    private static string OneOf(string list) =>
        list.EndsWith('s') ? list[..^1] : list;

    private static string Entry(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Array => string.Join(' ', element.EnumerateArray().Select(Entry)),
        JsonValueKind.Object => string.Join(
            ' ', element.EnumerateObject().Select(field => $"{field.Name} {Entry(field.Value)}")),
        _ => Scalar(element),
    };

    private static string Scalar(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null ? "none" : value.ToString();
}
