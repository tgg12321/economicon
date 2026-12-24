// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A second module registering the console command <see cref="ConsoleModule"/> already has: what two mods
/// that picked the same name look like to a world being built.
/// </summary>
internal sealed class TwinConsoleModule : IModule
{
    public NamespacedId Id { get; } = new("c:console-twin");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder) =>
        builder.AddConsoleCommand(new ConsoleCommandDeclaration(
            new NamespacedId(ConsoleModule.HowMany),
            "Says something else entirely.",
            _ => ConsoleAnswer.Says("mine")));
}
