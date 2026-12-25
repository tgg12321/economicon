// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One input an agent asks a screen for, run by the frame thread at the point of its frame where the screen
/// stands still: a click, a focus move, typed text, a scroll or a sort, each of them a call the screen
/// already answers by widget ID. The screen is handed in rather than captured, because the screen a frame
/// serves is the frame's to name.
/// </summary>
/// <param name="screen">The screen as that frame laid it out.</param>
/// <returns>Why the input could not reach the widget, or <see cref="InputRefusal.None"/>.</returns>
public delegate InputRefusal DrivenInput(WidgetTree screen);
