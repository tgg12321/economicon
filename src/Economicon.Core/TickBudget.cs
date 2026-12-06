// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// The longest a tick may take: the median of the measured ticks, their 99th percentile and the slowest of
/// them. Whoever adds a benchmark scenario states its budget.
/// </summary>
// Nothing reads its bytes, so the runtime may lay the fields out as it likes.
[StructLayout(LayoutKind.Auto)]
public readonly record struct TickBudget(TimeSpan Median, TimeSpan Percentile99, TimeSpan Maximum);
