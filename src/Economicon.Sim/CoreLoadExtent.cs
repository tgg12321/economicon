// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Sim;

/// <summary>
/// The wider of <c>core-load</c>'s components: two whole numbers, so the load has a column of sixteen bytes
/// beside its columns of eight (work/m1-acceptance/progress.md, T1). Its own type and not the one
/// <c>entity-load</c> has, which lives with that load in <c>econ</c>'s own project: sharing one would mean
/// either a public engine type that exists for a benchmark or opening every internal of this project to the
/// command line.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct CoreLoadExtent(long From, long To);
