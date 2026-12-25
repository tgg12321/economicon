// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Whether a view model's bound property at <paramref name="index"/> is true right now. A binding takes the
/// view model's own reader, so a view model holding no truth at all has none to give.
/// </summary>
public delegate bool BoundTruth(int index);
