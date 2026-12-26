// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with a store of its own and a console command that says what is in it: what a console command is
/// for, and what proves the answer a host gets is the module's own. The command takes the row to read, so a
/// row the store has not got is the bad argument it refuses.
/// </summary>
internal sealed class KeptRowsModule : IModule
{
    internal const string HowMany = "e:how-many";

    /// <summary>What the module puts in each row as it registers, so a read has something to answer.</summary>
    internal const long InTheFirstRow = 7;
    internal const long InTheSecondRow = 11;

    private const int Column = 0;
    private const int Rows = 2;

    private static ConsoleArgument Row { get; } =
        new("row", ConsoleArgumentKind.WholeNumber, "Which row of the store to read, numbered from 0.");

    public NamespacedId Id { get; } = new("e:kept-rows");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var kept = builder.AddTableStore(new NamespacedId("e:kept"), Rows, typeof(long));
        var rows = kept.Write<long>(Column);
        rows[0] = InTheFirstRow;
        rows[1] = InTheSecondRow;
        builder.AddConsoleCommand(
            new NamespacedId(HowMany),
            "Says how much the row of the store you name is keeping.",
            (in ControlRequest request, Utf8JsonWriter answer) =>
            {
                var row = ControlArguments.WholeNumber(request, Row);
                if (row is < 0 or >= Rows)
                {
                    throw new InvalidOperationException(
                        FormattableString.Invariant($"{row} is no row of the store, which has {Rows}."));
                }

                answer.WriteNumberValue(kept.Read<long>(Column)[(int)row]);
            },
            Row);
    }
}
