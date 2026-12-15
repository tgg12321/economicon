// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module of content alone, at whichever version a test gives it: it registers no store and no system, as
/// a pack that only adds data does. That is what makes it the module a session-start check can differ over -
/// two peers that load other stores are refused before their claims are ever read (PeerGroup).
/// </summary>
internal sealed class TradeRulesModule(ModuleVersion version) : IModule
{
    internal static readonly NamespacedId TradeRulesId = new("play:traderules");

    internal TradeRulesModule()
        : this(new ModuleVersion(1, 0, 0))
    {
    }

    /// <summary>
    /// The ID this module claims, the trade rules by default: a test of the largest claim a peer can send
    /// names each of its modules with an ID as long as an ID may be.
    /// </summary>
    internal NamespacedId Named { get; init; } = TradeRulesId;

    public NamespacedId Id => Named;

    public ModuleVersion Version => version;

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        // Content only: nothing of this module is in a world's stores or schedule.
    }
}
