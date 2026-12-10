// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// The wider of <c>entity-load</c>'s components: two whole numbers, so the load has a column of sixteen
/// bytes beside its columns of eight (progress.md, T9).
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Extent(long From, long To);
