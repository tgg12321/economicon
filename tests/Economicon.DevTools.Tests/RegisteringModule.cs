// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A module whose registration is whatever the test hands it, which is how the world the tools look at is
/// built in the test that is about it. A copy of the same helper in the simulation's own tests: a test
/// project cannot reference another (tests/Economicon.Persistence.Tests holds a third).
/// </summary>
internal sealed class RegisteringModule(string id, Action<ModuleBuilder> register) : IModule
{
    public NamespacedId Id { get; } = new(id);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) => register(builder);
}
