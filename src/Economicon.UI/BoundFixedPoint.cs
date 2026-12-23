// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The fixed-point number a view model's bound property at <paramref name="index"/> holds right now. A
/// binding takes the view model's own reader, so a view model holding no fixed-point number at all has none
/// to give.
/// </summary>
public delegate Fixed64 BoundFixedPoint(int index);
