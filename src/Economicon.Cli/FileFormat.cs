// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// One file format this binary reads or writes, with the version its files carry and where it is written
/// down. <c>econ help</c> lists these, so a tool knows which version of a format it is about to read before
/// it opens a file of it.
/// </summary>
/// <param name="Name">The format, by the name its files are known by.</param>
/// <param name="FormatVersion">The version this binary reads and writes.</param>
/// <param name="Documented">The file in this repository that describes it.</param>
internal sealed record FileFormat(string Name, int FormatVersion, string Documented)
{
    /// <summary>Every format this binary reads or writes, in ordinal order of their names.</summary>
    public static IReadOnlyList<FileFormat> All { get; } =
    [
        new("commands.ecmd", CommandLogWriter.Format, "docs/formats/command-log-file.md"),
        new("control.json", ConnectionFile.Format, "docs/formats/connection-file.md"),
        new("failure.ebun", FailureBundleWriter.Format, "docs/formats/failure-bundle-file.md"),
        new("replay.erpl", ReplayWriter.Format, "docs/formats/replay-file.md"),
        new("report.json", RunReport.Format, "docs/formats/report-file.md"),
        new("scenario file", ScenarioFile.Format, "docs/formats/scenario-file.md"),
        new("sweep report.json", SweepReport.Format, "docs/formats/sweep-report-file.md"),
    ];
}
