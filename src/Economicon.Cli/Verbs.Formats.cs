// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Reports;
using Economicon.Session;

namespace Economicon.Cli;

/// <summary>
/// The file formats <c>econ</c> reads and writes, beside the verbs that read and write them: <c>econ
/// help</c> prints both lists, so a tool learns the format version before it opens a file of one.
/// </summary>
internal static partial class Verbs
{
    /// <summary>The file formats this binary reads and writes, in ordinal order of their names.</summary>
    public static IReadOnlyList<FileFormat> Formats { get; } =
    [
        new("commands.ecmd", CommandLogWriter.Format, "docs/formats/command-log-file.md"),
        new("control.json", ConnectionFile.Format, "docs/formats/connection-file.md"),
        new("crash.json", ReportOnDisk.FormatVersionOf(ReportKind.Crash), "docs/formats/crash-report-file.md"),
        new("failure.ebun", FailureBundleWriter.Format, "docs/formats/failure-bundle-file.md"),
        new("moment.json", ReportOnDisk.FormatVersionOf(ReportKind.Moment),
            "docs/formats/moment-report-file.md"),
        new("replay.erpl", ReplayWriter.Format, "docs/formats/replay-file.md"),
        new("report.json", RunReport.Format, "docs/formats/report-file.md"),
        new("save.esav", SaveWriter.Format, "docs/formats/save-file.md"),
        new("scenario file", ScenarioFile.Format, "docs/formats/scenario-file.md"),
        new("settings.json", SettingsFile.Format, "docs/formats/settings-file.md"),
        new("sweep report.json", SweepReport.Format, "docs/formats/sweep-report-file.md"),
    ];
}
