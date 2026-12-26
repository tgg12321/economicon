// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Reports;

/// <summary>
/// What each file of a moment report came to on disk, read back once the collectors closed them: a report
/// says about its own files what a reader will find in them, and a file no collector wrote is no bytes at
/// all.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct FilesInTheReport(long Picture, long Save, long Log);
