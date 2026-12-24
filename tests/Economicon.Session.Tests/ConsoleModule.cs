// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module with one console command of its own, whose name a test hands in: what a mod offers a console and
/// a control client, which the registry lists beside the host's own control API methods.
/// </summary>
internal sealed class ConsoleModule(string command = ConsoleModule.Crates) : IModule
{
    internal const string Crates = "testpack:crates";

    internal const string Means = "Answers how many crates have gone down one lane of the desk.";

    internal static ConsoleArgument Lane { get; } = new(
        "lane",
        ConsoleArgumentKind.WholeNumber,
        "Which lane of the desk to answer for, numbered from 0.");

    public NamespacedId Id { get; } = new("testpack:console");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddConsoleCommand(new NamespacedId(command), Means, Lane);
    }
}
