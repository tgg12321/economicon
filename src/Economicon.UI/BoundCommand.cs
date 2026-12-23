// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// Gives a view model's bound command at <paramref name="index"/>. A binding takes the view model's own
/// giver, so a view model with no command at all has none to give and no button can be bound to one.
/// </summary>
public delegate void BoundCommand(int index);
