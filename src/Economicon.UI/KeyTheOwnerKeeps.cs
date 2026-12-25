// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;

namespace Economicon.UI;

/// <summary>
/// Whether the screen's owner acted on this key itself, before the screen was told anything of it. An owner
/// that shows a screen on a key of its own - the development tools on theirs, a game on its pause key - says
/// so here and returns true: <see cref="ScreenInput"/> then takes that key from the game and leaves the
/// screen out of it, and the key is read in the order it arrived, so a key that came before the press
/// belongs to whoever held the keyboard then.
/// </summary>
/// <param name="action">What the player's own bindings say the key means, which is the pack's to decide.</param>
/// <param name="key">The key itself, as the system named it.</param>
/// <param name="pressed">True for a press, false for the system's repeat of a key held down.</param>
public delegate bool KeyTheOwnerKeeps(NamespacedId action, Key key, bool pressed);
