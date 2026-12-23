// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.UI;

namespace Economicon.Host.Tests;

/// <summary>
/// The screen's view of a store of crates: what the newest publication says it holds, and the one command a
/// button gives. The command queues an order and changes nothing here - what the simulation makes of it
/// reaches the screen in a later publication - and it is given through the host's own map of commands, so a
/// click and the key bound to the same action give the same order with the same payload.
/// </summary>
[ViewModel]
internal sealed partial class StockView(GameHost host, NamespacedId order)
{
    /// <summary>How many crates the store held at the tick of the newest publication.</summary>
    [Bound]
    public partial long Crates { get; set; }

    /// <summary>Orders crates loaded. The host counts a refusal; nothing comes back out of the click.</summary>
    [Bound]
    public void Load() => host.Commands.Submit(order);
}
