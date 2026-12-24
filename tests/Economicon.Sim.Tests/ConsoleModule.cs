// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with a store of its own and a console command that says what is in it: what a console command is
/// for, and what proves the answer a host gets is the module's own. The command takes the row to read, so a
/// row the store has not got is the bad argument it refuses.
/// </summary>
internal sealed class ConsoleModule : IModule
{
    internal const string Kept = "b:kept";
    internal const string HowMany = "b:how-many";
    internal const string Means = "Says how much the row of the store you name is keeping.";

    /// <summary>The store's one column, and how many rows it holds.</summary>
    internal const int Column = 0;
    internal const int Rows = 2;

    /// <summary>What the module puts in each row as it registers, so a read has something to answer.</summary>
    internal const long InTheFirstRow = 7;
    internal const long InTheSecondRow = 11;

    public NamespacedId Id { get; } = new("a:console");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var kept = builder.AddTableStore(new NamespacedId(Kept), Rows, typeof(long));
        var rows = kept.Write<long>(Column);
        rows[0] = InTheFirstRow;
        rows[1] = InTheSecondRow;
        builder.AddConsoleCommand(new ConsoleCommandDeclaration(new NamespacedId(HowMany), Means, argument =>
            int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var row)
            && row is >= 0 and < Rows
                ? ConsoleAnswer.Says(FormattableString.Invariant($"row {row} keeps {kept.Read<long>(Column)[row]}"))
                : ConsoleAnswer.Refuses($"'{argument}' is no row of the store: it has {Rows}.")));
    }
}
