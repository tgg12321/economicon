// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose console command tries to change the world instead of answering it: what a mod that took a
/// console command for a way around the command path would write, and what the world's store access check
/// does with it.
/// </summary>
internal sealed class WritingConsoleModule : IModule
{
    internal const string Purse = "d:purse";
    internal const string Spend = "d:spend";

    /// <summary>The purse's one column, and its one row.</summary>
    private const int Column = 0;

    public NamespacedId Id { get; } = new("d:writing-console");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var purse = builder.AddTableStore(new NamespacedId(Purse), rowCount: 1, typeof(long));
        builder.AddConsoleCommand(
            new NamespacedId(Spend),
            "Takes a coin out of the purse, which is not a console command's to do.",
            (in ControlRequest _, Utf8JsonWriter answer) =>
            {
                purse.Write<long>(Column)[0] = 0;
                answer.WriteStringValue("spent");
            });
    }
}
