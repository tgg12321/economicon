// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using TestLibrary;

namespace TestMod.LateLibrary;

/// <summary>
/// A module that names itself without its private library and reads the library only when it registers into a
/// world. Making a module reads its ID, so a module whose ID comes out of its library has the library loaded
/// while its pack is still open; this one has nothing touch the library until a world is built out of it,
/// which is where a host that closed its packs on the way (src/Economicon.Cli/ScenarioCode.cs does) finds the
/// library gone (goal m6-mod-loader, T9).
/// </summary>
public sealed class ShelfAskingItsLibraryLate : IModule
{
    /// <summary>The shelf this module registers: as many places as the library build its pack carries says.</summary>
    public static NamespacedId Shelf { get; } = new("testlatelibrary:shelf-places");

    /// <summary>The module's own system, which fills a place a tick.</summary>
    public static NamespacedId Filling { get; } = new("testlatelibrary:filling");

    /// <summary>The shelf's one column: how many places have been filled.</summary>
    public const int FilledColumn = 0;

    /// <inheritdoc/>
    public NamespacedId Id => new("testlatelibrary:shelf");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the shelf and the system that fills it. The library is read here, for how many places the
    /// shelf has, so a world built after the packs were closed is one whose state says the pack's own library
    /// was read while the pack was still there.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var shelf = builder.AddTableStore(Shelf, Shipped.Version, typeof(long));
        builder.AddSystem(
            new SystemDeclaration(Filling, SystemPhase.Update, new Filler(shelf))
            {
                Writes = [Shelf],
            });
    }

    // Fills one place of the shelf a tick, so how far the run got is in the state the host hashes.
    private sealed class Filler(TableStore shelf) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var filled = shelf.Write<long>(FilledColumn);
            filled[0] = checked(filled[0] + 1);
        }
    }
}
