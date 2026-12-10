// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a crate of <c>EntitySelectorTests</c>' test-only module holds: two whole numbers in declared order
/// with no gap between them, so a selector naming the second field reads another number than the first.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Crate(long Count, long StackedOnTick);
