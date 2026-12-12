// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Reads a log's JSON lines back from the stream it was given, each call returning only the lines written
/// since the last one, so one log can serve a whole fixture and every test still reads its own lines.
/// </summary>
internal sealed class LogLines(JsonLinesLog log, MemoryStream output)
{
    private int _read;

    /// <summary>The <c>message</c> of each line written since the last call.</summary>
    public string[] NewMessages() => [.. New().Select(line => Field(line, "message"))];

    /// <summary>The <c>level</c> of each line written since the last call: "trace", "info" and so on.</summary>
    public string[] NewLevels() => [.. New().Select(line => Field(line, "level"))];

    /// <summary>Drops the lines written so far, so the next call reads only what comes after.</summary>
    public void Forget() => _ = New();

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
