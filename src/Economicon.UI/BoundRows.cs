// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The rows a view model's bound list property at <paramref name="index"/> holds. A binding takes the view
/// model's own reader, so a view model holding no list at all has none to give.
/// </summary>
public delegate RowSource BoundRows(int index);
