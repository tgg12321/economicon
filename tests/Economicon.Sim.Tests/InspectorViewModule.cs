// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with two inspector views of its own over a store it registers: what a mod offers the tools and
/// the control API. Its ID sorts before the claim module's and its views' IDs sort after that module's, so
/// the two together tell the list's ID order from the registration order.
/// </summary>
/// <param name="shelf">The ID of its shelf view, which a test may set to another module's to claim it.</param>
/// <param name="rows">How many rows the shelf view writes.</param>
/// <param name="throws">Whether the shelf view throws instead of writing, as a broken mod's would.</param>
internal sealed class InspectorViewModule(
    string shelf = InspectorViewModule.Shelf, int rows = 2, bool throws = false) : IModule
{
    internal const string Shelf = "b:shelf";
    internal const string Crates = "b:crates";

    internal const string ShelfTitle = "The shelf, row by row";
    internal const string CratesTitle = "Crates on the desk";

    internal const string Store = "b:shelf-store";

    /// <summary>What the shelf view's first row says went wrong, when the module was made to throw.</summary>
    internal const string WhatItThrows = "the shelf came apart";

    private TableStore _store = null!;

    public NamespacedId Id { get; } = new("a:shelving");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _store = builder.AddTableStore(new NamespacedId(Store), 1, typeof(long));
        builder.AddInspectorView(new NamespacedId(Crates), CratesTitle, WriteTheCrates);
        builder.AddInspectorView(new NamespacedId(shelf), ShelfTitle, WriteTheShelf);
    }

    // What the module reads of its own store to write a row, which is the point of a view: the shelf's rows
    // are named here and nowhere in the engine.
    private void WriteTheShelf(InspectorRows into)
    {
        if (throws)
        {
            throw new InvalidOperationException(WhatItThrows);
        }

        var held = _store.Read<long>(0)[0];
        Span<char> value = stackalloc char[32];
        for (var row = 0; row < rows; row++)
        {
            _ = (held + row).TryFormat(value, out var written, provider: CultureInfo.InvariantCulture);
            into.Add(NameOfRow(row), value[..written]);
        }
    }

    private static void WriteTheCrates(InspectorRows into) => into.Add("crates", "12");

    private static ReadOnlySpan<char> NameOfRow(int row) => row switch
    {
        0 => "top",
        1 => "middle",
        _ => "lower",
    };
}
