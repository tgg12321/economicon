// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that registers one whole-number tunable and nothing else: what a test names a second tunable, a
/// second module's claim on an ID, or a range no default fits with.
/// </summary>
internal sealed class TunableClaimModule(
    string tunable = "a:share", long minimum = 0, long maximum = 10, long @default = 1,
    string module = "z:claims")
    : IModule
{
    /// <summary>The ID the module claims unless a test names another: it sorts before the other module's.</summary>
    internal const string Claimed = "a:share";

    public NamespacedId Id { get; } = new(module);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) =>
        builder.AddTunable(new NamespacedId(tunable), minimum, maximum, @default);
}
