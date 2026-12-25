// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A second module with a console command of its own, whose name sorts before both of
/// <see cref="ConsoleModule"/>'s although it registers second. Handed the name of one of those, it is two
/// modules claiming one console command, which no world can be built from.
/// </summary>
internal sealed class ConsoleClaimModule(string claimed = ConsoleClaimModule.Claimed) : IModule
{
    internal const string Claimed = "a:claimed";

    public NamespacedId Id { get; } = new("c:console-claim");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddConsoleCommand(
            new NamespacedId(claimed),
            "Answers what this module has claimed.",
            (in ControlRequest _, Utf8JsonWriter answer) => answer.WriteStringValue(claimed));
    }
}
