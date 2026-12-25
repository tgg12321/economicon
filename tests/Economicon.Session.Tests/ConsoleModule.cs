// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module with one console command of its own, whose name a test hands in: what a mod offers a console and
/// a control client, which the registry lists beside the host's own control API methods and runs the same
/// way. Running it reads the desk the module registered, as a mod's command reads its own state.
/// </summary>
internal sealed class ConsoleModule(string command = ConsoleModule.Crates) : IModule
{
    internal const string Crates = "testpack:crates";

    private const int Lanes = 3;

    private const int CratesColumn = 0;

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
        var desk = builder.AddTableStore(new NamespacedId("testpack:desk"), Lanes, typeof(long));
        builder.AddConsoleCommand(
            new NamespacedId(command),
            Means,
            (in ControlRequest request, Utf8JsonWriter answer) => AnswerTheCrates(desk, request, answer),
            Lane);
    }

    // What the module's own console command answers: the crates of the lane it was given, read off the desk
    // between ticks, and the lane itself, so a test can see which lane the request carried.
    private static void AnswerTheCrates(TableStore desk, in ControlRequest request, Utf8JsonWriter answer)
    {
        var lane = ControlArguments.WholeNumber(request, Lane);
        if (lane < 0 || lane >= Lanes)
        {
            throw new InvalidOperationException($"lane {lane} is no lane of the desk, which has {Lanes}.");
        }

        answer.WriteStartObject();
        answer.WriteNumber("lane"u8, lane);
        answer.WriteNumber("crates"u8, desk.Read<long>(CratesColumn)[(int)lane]);
        answer.WriteEndObject();
    }
}
