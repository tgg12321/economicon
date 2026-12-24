// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// What became of the run's recent log in a report: the lines that were written beside the manifest, or the
/// reason they are not there, which the manifest says so that a reader never has to guess whether a run kept
/// a log at all.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct RecentLogCopy(RecentLinesKept? Kept, string? NotWritten);
