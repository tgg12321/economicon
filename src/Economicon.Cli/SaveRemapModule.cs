// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module that gives the <c>save-remap</c> world the content references the remap stage has to rewrite: a
/// table store of 100,000 rows and one 8-byte column of <see cref="ContentRef"/>, which is what marks the
/// store as holding references and sends the remap through it (<c>TableStore.HoldsContentReferences</c>). It
/// adds no system: the references are there to be saved, moved by a changed pack list and put back on this
/// run's numbering, and the host fills and reads them between ticks
/// (<see cref="SaveRemapContent.FillTheReferences"/>).
/// </summary>
internal sealed class SaveRemapModule : IModule
{
    // The engine's own reserved pack, which every part of the suite's loads is named in (AutosaveLoadModule).
    private const string Pack = PackManifest.ReservedId;

    private TableStore? _references;

    /// <summary>The ID of the table store the references sit in.</summary>
    public static NamespacedId ReferencesId => new($"{Pack}:save-remap-references");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:save-remap");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The store of the world built last from this module, for a host that fills or reads it between two
    /// ticks; nothing until a world has been built.
    /// </summary>
    public TableStore References =>
        _references ?? throw new InvalidOperationException(
            $"No world has been built from this module yet, so there is no '{ReferencesId}' to read. "
                + "Build a world from the module first.");

    /// <summary>Registers the store, left at <see cref="ContentRef.None"/> for the host to fill.</summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _references = builder.AddTableStore(
            ReferencesId, SaveRemapContent.References, typeof(ContentRef));
    }
}
