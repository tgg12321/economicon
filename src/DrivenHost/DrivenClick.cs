// SPDX-License-Identifier: AGPL-3.0-only

// A composition root's own control wiring, compiled into every program that serves a game host showing a
// screen, as the rest of this folder is (src/DrivenHost/DrivenTicks.cs says why).

using Economicon.UI;

namespace Economicon.DrivenHost;

/// <summary>
/// Clicks one widget of a host's screen by ID and gives whatever that click reaches, which is the step the
/// game's own frame takes with the widget reporting the pointer answered: a button bound to a command gives
/// it. The screen is handed in rather than captured, because the screen a frame serves is the frame's to name.
/// </summary>
/// <param name="screen">The screen as that frame laid it out.</param>
/// <param name="id">The widget to click, as <see cref="WidgetTree.IdOf"/> writes it.</param>
/// <param name="atMilliseconds">When this frame is, on the clock the screen's frames are timed by.</param>
/// <returns>Why the click could not reach the widget, or <see cref="InputRefusal.None"/>.</returns>
internal delegate InputRefusal DrivenClick(WidgetTree screen, string id, long atMilliseconds);
