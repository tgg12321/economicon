// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>The part of <c>report.json</c> that says what failure bundle the run left.</summary>
internal sealed partial class RunReport
{
    /// <summary>
    /// The failure bundle the run left: its file, what writing it cost and how many worlds the run played
    /// again to make it, how many of the run's checkpoints that world matched on the way, and the checkpoint
    /// it did not match where it did not match one. A run that held says so with no file and nothing played
    /// again, so whoever reads a report finds the count either way (goal.md, Failure bundles).
    /// </summary>
    public void Bundle(BundledRun bundle)
    {
        ArgumentNullException.ThrowIfNull(bundle);

        _writer.WriteStartObject("bundle");
        if (bundle.File is null)
        {
            _writer.WriteNull("file");
        }
        else
        {
            _writer.WriteString("file", bundle.File);
        }

        _writer.WriteNumber("milliseconds", bundle.Milliseconds);
        _writer.WriteNumber("reSimulations", bundle.ReSimulations);
        _writer.WriteNumber("checkpointsCompared", bundle.CheckpointsCompared);
        if (bundle.Difference is { } difference)
        {
            _writer.WriteStartObject("difference");
            _writer.WriteNumber("tick", difference.Tick);
            ReportJson.Hash(_writer, "recorded", difference.Recorded);
            ReportJson.Hash(_writer, "played", difference.Played);
            _writer.WriteEndObject();
        }
        else
        {
            _writer.WriteNull("difference");
        }

        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }
}
