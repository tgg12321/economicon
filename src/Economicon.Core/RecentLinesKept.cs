// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// Which of a log's lines a <see cref="RecentLines"/> held when it was read: the range it kept, counted from
/// one for the first line the log wrote, and how many lines fell off the front to make room for them. Both
/// zero where it held no line at all.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RecentLinesKept(long FirstLine, long LastLine, long LinesNotKept);
