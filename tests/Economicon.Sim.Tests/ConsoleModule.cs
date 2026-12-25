// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with two console commands of its own, one taking arguments and one taking none: what a mod
/// offers a console and a control client. Its ID sorts before the claim module's and its commands' names
/// sort after that module's, so the two together tell the list's name order from the registration order.
/// </summary>
internal sealed class ConsoleModule(string crates = ConsoleModule.Crates) : IModule
{
    internal const string Crates = "b:crates";
    internal const string Lanes = "b:lanes";

    internal const string CratesMeans = "Answers how many crates have gone down one lane of the desk.";
    internal const string LanesMeans = "Answers how many lanes the desk has.";

    internal static ConsoleArgument Lane { get; } = new(
        "lane",
        ConsoleArgumentKind.WholeNumber,
        "Which lane of the desk to answer for, numbered from 0.");

    internal static ConsoleArgument Since { get; } = new(
        "since",
        ConsoleArgumentKind.WholeNumber,
        "The tick to count from; left out, the tick the world started at.",
        Optional: true);

    public NamespacedId Id { get; } = new("a:console");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddConsoleCommand(new NamespacedId(Lanes), LanesMeans, AnswerTheLanes);
        builder.AddConsoleCommand(new NamespacedId(crates), CratesMeans, AnswerTheCrates, Lane, Since);
    }

    private static void AnswerTheLanes(in ControlRequest request, Utf8JsonWriter answer) =>
        answer.WriteNumberValue(3);

    private static void AnswerTheCrates(in ControlRequest request, Utf8JsonWriter answer) =>
        answer.WriteNumberValue(ControlArguments.WholeNumber(request, Lane));
}
