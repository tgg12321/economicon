// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// Opens the screen a served world shows, so a control client can read its widget tree and drive it by
/// widget ID (<c>ui:tree</c> and the inputs beside it). Until the mod loader exists (M6), this is where a
/// game's or a mod's screen is handed in, beside the modules its world was built from and the views it may be
/// asked for a picture of (<see cref="OpenViews"/>): a delegate rather than a type the engine looks for, so
/// nothing is discovered by reflection and a screen is built through the same public API a mod would use.
/// </summary>
/// <param name="commands">
/// The serve's own map of actions to commands, which a button on the screen binds to and submits through, so
/// a click gives the same order with the same payload a key bound to that action would.
/// </param>
/// <param name="world">The world the screen reads, as it stands when the serve opens.</param>
/// <remarks>
/// A screen lays itself out at a size of its own, never at the host's: the host behind a serve has no window
/// to be the size of, and a serve builds no host at all unless a picture is asked for. The screen and the
/// reads it hands over stay the caller's to give up: the caller built them and is the only one that knows
/// when nothing is left to read them.
/// </remarks>
public delegate DrivenScreen OpenScreen(ActionCommands commands, World world);
