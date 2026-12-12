// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What a report says about one snapshot a scenario took while it ran: the tick it was taken in, what that
/// tick took with the copy in it, what the background thread took to compress and write it, the bytes the
/// snapshot was and the bytes it became, and the managed bytes the background thread allocated for it. The
/// two times come from the raw ones the scenario kept, turned by the rule every time in a report is turned by
/// (<see cref="ScenarioMeasurement.Nanoseconds"/>).
/// </summary>
internal sealed record SaveReport(
    long Tick,
    long TickNanoseconds,
    long BackgroundNanoseconds,
    long UncompressedBytes,
    long CompressedBytes,
    long BackgroundAllocatedBytes)
{
    /// <summary>
    /// Every save the scenario took, in the order it took them, from the raw times it kept.
    /// <paramref name="timestampFrequency"/> is the clock's, the same one the scenario's own times came in.
    /// </summary>
    public static List<SaveReport> Of(IReadOnlyList<ScenarioSave> saves, long timestampFrequency)
    {
        var reports = new List<SaveReport>(saves.Count);
        foreach (var save in saves)
        {
            reports.Add(new SaveReport(
                save.Tick,
                ScenarioMeasurement.Nanoseconds(save.TickTimestamps, timestampFrequency),
                ScenarioMeasurement.Nanoseconds(save.BackgroundTimestamps, timestampFrequency),
                save.UncompressedBytes,
                save.CompressedBytes,
                save.BackgroundAllocatedBytes));
        }

        return reports;
    }

    /// <summary>
    /// The one line the text report gives a scenario's saves: how many there were and the worst of each
    /// number over them, which is the reading a budget is read against. The JSON carries every save.
    /// </summary>
    public static string TheLineOf(IReadOnlyList<SaveReport> saves)
    {
        var slowestTick = 0L;
        var slowestBackground = 0L;
        var mostAllocated = 0L;
        var uncompressed = 0L;
        var compressed = 0L;
        foreach (var save in saves)
        {
            slowestTick = Math.Max(slowestTick, save.TickNanoseconds);
            slowestBackground = Math.Max(slowestBackground, save.BackgroundNanoseconds);
            mostAllocated = Math.Max(mostAllocated, save.BackgroundAllocatedBytes);
            uncompressed = Math.Max(uncompressed, save.UncompressedBytes);
            compressed = Math.Max(compressed, save.CompressedBytes);
        }

        return $"saves {saves.Count}, slowest save tick {slowestTick} ns, slowest background {slowestBackground} ns, "
            + $"largest {uncompressed} bytes into {compressed}, at most {mostAllocated} bytes allocated a save";
    }
}
