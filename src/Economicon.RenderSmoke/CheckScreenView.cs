// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;

namespace Economicon.RenderSmoke;

/// <summary>
/// The view model behind the host check's screen: the one command a button on it gives. The command queues an
/// order through the host and changes nothing here - what the simulation makes of it reaches the screen in a
/// later publication - and it goes through the host's own map of commands, so a click and the key bound to the
/// same action give the same order with the same payload.
/// </summary>
[ViewModel]
internal sealed partial class CheckScreenView(ActionCommands commands, NamespacedId order)
{
    /// <summary>Orders one crate loaded. The host counts a refusal; nothing comes back out of the click.</summary>
    [Bound]
    public void Load() => commands.Submit(order);
}
