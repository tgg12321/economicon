// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The whole number a view model's bound property at <paramref name="index"/> holds right now. A binding
/// takes the view model's own reader, so a view model holding no whole number at all has none to give.
/// </summary>
public delegate long BoundWhole(int index);
