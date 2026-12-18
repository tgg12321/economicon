// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The module the recordings name, at another version than they ran. Nothing registers: a playback that
/// reaches this module at the wrong version is refused before a world is built.
/// </summary>
internal sealed class ATradeModuleAtAnotherVersion : IModule
{
    /// <summary>The version this module claims, which no recording in these tests was made on.</summary>
    internal static readonly ModuleVersion TheOtherVersion = new(2, 0, 0);

    public NamespacedId Id => RecordedRuns.TradeId;

    public ModuleVersion Version => TheOtherVersion;

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) =>
        throw new NotSupportedException("A refused replay builds no world.");
}
