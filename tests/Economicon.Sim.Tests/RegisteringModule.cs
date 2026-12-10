// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose registration is whatever the test hands it, so a test of what a module may register reads
/// the calls it is about in its own body.
/// </summary>
internal sealed class RegisteringModule(string id, Action<ModuleBuilder> register) : IModule
{
    public NamespacedId Id { get; } = new(id);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; init; } = [];

    public void Register(ModuleBuilder builder) => register(builder);
}
