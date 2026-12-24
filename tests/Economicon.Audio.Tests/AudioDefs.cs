// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Audio.Tests;

/// <summary>
/// Sound and bus defs as a pack writes them, so a test shows the JSON a modder would write rather than the
/// objects the binder makes of it. Every field a def type requires is written out, because a def file holds
/// no optional number (work/engine-audio/questions.md, A1).
/// </summary>
internal static class AudioDefs
{
    /// <summary>The defs as one def file holds them.</summary>
    public static string File(params string[] defs) => $"[\n{string.Join(",\n", defs)}\n]";

    /// <summary>A bus def, feeding the bus named or none at all, which makes it the root.</summary>
    public static string Bus(string id, string? feeds = null, string volume = "1") =>
        feeds is null
            ? $$"""{"type":"engine:bus","id":"{{id}}","volume":{{volume}}}"""
            : $$"""{"type":"engine:bus","id":"{{id}}","feeds":"{{feeds}}","volume":{{volume}}}""";

    /// <summary>A music def, naming the bus given or leaving the bus out so the music bus plays it.</summary>
    public static string Music(
        string id,
        string file,
        string volume = "1",
        string loops = "false",
        string? bus = null)
    {
        var onABus = bus is null ? string.Empty : $$""","bus":"{{bus}}" """.TrimEnd();
        return $$"""
            {"type":"engine:music","id":"{{id}}","file":"{{file}}","volume":{{volume}},"loops":{{loops}}{{onABus}}}
            """.Trim();
    }

    /// <summary>A sound def, naming the bus given or leaving the bus out so the default one plays it.</summary>
    public static string Sound(
        string id,
        string file,
        string volume = "1",
        string pitch = "1",
        string loops = "false",
        string? bus = null)
    {
        var onABus = bus is null ? string.Empty : $$""","bus":"{{bus}}" """.TrimEnd();
        return $$"""
            {"type":"engine:sound","id":"{{id}}","file":"{{file}}","volume":{{volume}},"pitch":{{pitch}},"loops":{{loops}}{{onABus}}}
            """.Trim();
    }
}
