// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Audio.Tests;

/// <summary>
/// Reads a log's JSON lines back from the stream it was given, each call returning only the lines written
/// since the last one, so one log can serve a whole fixture and every test still reads its own lines.
/// </summary>
internal sealed class LogLines(JsonLinesLog log, MemoryStream output)
{
    private int _read;

    /// <summary>The <c>message</c> of each line written since the last call.</summary>
    public string[] NewMessages() => [.. New().Select(line => Field(line, "message"))];

    private string[] New()
    {
        log.Flush();
        var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var fresh = lines[_read..];
        _read = lines.Length;
        return fresh;
    }

    private static string Field(string line, string name)
    {
        using var parsed = JsonDocument.Parse(line);
        return parsed.RootElement.GetProperty(name).GetString() ?? "";
    }
}
