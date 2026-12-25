// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// One file of evidence a report holds beside its manifest: the run's log, the commands it was recording,
/// or whatever a later build left there. Named by its path and its size and never printed: a reader that
/// wants a log of thousands of lines or a command log of megabytes opens the file itself.
/// </summary>
internal sealed record ReportFile(string Name, string Path, long Bytes);
