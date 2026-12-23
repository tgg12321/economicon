// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestLibrary;

namespace TestMod.NeedsWithdrawn;

/// <summary>
/// A module that reads a member only the first build of the library has, so a pack shipping the second build
/// gives it a library without the member it was compiled against (goal m6-mod-loader, T7).
/// </summary>
public sealed class CounterOnAWithdrawnMember : IModule
{
    private readonly string _counter;

    public CounterOnAWithdrawnMember() => _counter = Shipped.Withdrawn;

    /// <inheritdoc/>
    public NamespacedId Id => new($"testwithdrawn:{_counter}");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
    }
}
