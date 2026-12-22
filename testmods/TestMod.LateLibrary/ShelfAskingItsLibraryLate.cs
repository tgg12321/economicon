// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestLibrary;

namespace TestMod.LateLibrary;

/// <summary>
/// A module that names itself without its private library and reads the library only when a host asks what it
/// depends on. Making a module reads its ID, so a module whose ID comes out of its library has the library
/// loaded while the pack is still open; this one has nothing touch the library until long after, which is
/// where a host that closed its packs finds the library gone (goal m6-mod-loader, T9).
/// </summary>
public sealed class ShelfAskingItsLibraryLate : IModule
{
    /// <inheritdoc/>
    public NamespacedId Id => new("testlatelibrary:shelf");

    /// <inheritdoc/>
    public ModuleVersion Version => new(3, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [new($"{Shipped.Pack}:shelf")];

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
    }
}
