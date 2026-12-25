// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.Cli.Tests;

/// <summary>
/// The view model behind the served screen: the one command a button on it gives. The command queues an
/// order through the serve's own map of actions to commands and changes nothing here - what the simulation
/// makes of it is read back with a state query - so a click and a key bound to the same action give the same
/// order with the same payload.
/// </summary>
[ViewModel]
internal sealed partial class WorkshopScreenView(ActionCommands commands, NamespacedId dispatch)
{
    /// <summary>Sends crates down the mod's lane. Nothing comes back out of the click.</summary>
    [Bound]
    public void Dispatch() => commands.Submit(dispatch);
}
