// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The console command of a world being served, asked from outside the process that runs it: <c>econ call</c>
/// names a mod's own command as it names a method of the engine's, though this binary has never heard of it,
/// and <c>world:console</c> lists the ones there are (design section 9, one command registry for the console
/// and the CLI). The module answers for itself, a bad argument comes back as the module's reason, and a world
/// that has been asked is a world that has not moved.
/// </summary>
public class ServedConsoleTests
{
    private const int Ok = 0;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    // The stand-in mod's console command, and the lane its own system fills, which has crates in it after a
    // tick and so answers with a number no empty lane would.
    private const string TheModsConsoleCommand = "testmod:crates";
    private const string NoSuchLane = "9";

    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The bug this catches: a host that answers a console command itself - out of the state query it already
    // has - so what a caller reads is the engine's words about a store rather than the module's own answer.
    [Test]
    public void Call_OfTheModsOwnConsoleCommand_AnswersWhatTheModuleWrites()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        _ = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out _);
        var asked = TheBinary(
            TheAskingOf(TheModsConsoleCommand, DispatchModule.LaneTheModFills.ToString(CultureInfo.InvariantCulture)),
            out var answered,
            out var refused);
        var exitCode = StopAndWaitFor(serving);

        var result = TheResultIn(answered);
        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(result.GetProperty("lane").GetInt32(), Is.EqualTo(DispatchModule.LaneTheModFills));
            Assert.That(result.GetProperty("crates").GetInt64(), Is.EqualTo(DispatchModule.CratesATickByDefault));
        });
    }

    // The bug this catches: a refusal answered as though it were the answer, so a caller that asked for
    // something the module will not do reads a reason as a result and carries on.
    [Test]
    public void Call_OfAModulesCommandWithAnArgumentTheModuleRefuses_IsRefusedNamingTheCommand_AndTheWorldDoesNotMove()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        _ = TheBinary(["call", "world:state-hash", "--runs", _runs.Path], out var before, out _);
        var asked = TheBinary(TheAskingOf(TheModsConsoleCommand, NoSuchLane), out _, out var refused);
        _ = TheBinary(["call", "world:state-hash", "--runs", _runs.Path], out var after, out _);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(EngineError), "a refused command is not an answer");
            Assert.That(refused, Does.Contain(TheModsConsoleCommand));
            Assert.That(refused, Does.Contain($"lane {NoSuchLane} is no lane of the dispatch desk"));
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheHashIn(after), Is.EqualTo(TheHashIn(before)));
        });
    }

    // A request is external data: a command no module of this world registered is refused with the ones it
    // does register, so a caller that misspelled one is told what it could have asked for.
    [Test]
    public void Call_OfACommandNoModuleRegistered_IsRefusedWithTheOnesTheWorldHas()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var asked = TheBinary(TheAskingOf("testmod:no-such-command", "0"), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(EngineError), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(refused, Does.Contain("testmod:no-such-command"));
            Assert.That(refused, Does.Contain(TheModsConsoleCommand));
        });
    }

    // The bug this catches: a value the module declared as a whole number sent on as whatever was typed, or an
    // argument it never declared passed over, so the command line's mistake reaches the mod's code.
    [TestCase("--lane", "first", "whole number")]
    [TestCase("--row", "0", "does not take '--row'")]
    public void Call_OfAModulesCommandWithWhatItDoesNotTake_IsRefusedAgainstTheModulesOwnDeclaration(
        string option, string value, string reason)
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var asked = TheBinary(
            ["call", TheModsConsoleCommand, option, value, "--runs", _runs.Path], out var answered, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(UsageError), refused);
            Assert.That(refused, Does.Contain(TheModsConsoleCommand).And.Contains(reason));
            Assert.That(answered, Is.Empty);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // The bug this catches: a client that looks for a command on the first page alone, so a mod's command is
    // out of reach in a world whose modules registered more than a page of them.
    [Test]
    public void Call_OfACommandPastTheFirstPageOfTheWorldsCommands_IsAnswered()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = Serving.Start(
            ["serve", scenarios.Write(AWorldOfTwoCommandsAPageOfOne), "--runs", _runs.Path, "--threads", OneThread],
            _runs,
            new FakeClock(Now),
            new ModuleCatalog(() => new DispatchModule(), () => new FirstByNameModule()));

        var asked = TheBinary(TheAskingOf(TheModsConsoleCommand, "0"), out _, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
        });
    }

    // How an agent or a player finds a mod's command at all, with no code to read and no console to type in
    // (the visibility rule): every one the world's modules registered, each with what it does and takes.
    [Test]
    public void Console_OfAServedWorld_ListsEveryOneTheWorldsModulesRegistered()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));

        var asked = TheBinary(["call", "world:console", "--runs", _runs.Path], out var listed, out var refused);
        var exitCode = StopAndWaitFor(serving);

        var commands = TheResultIn(listed).GetProperty("commands").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(
                commands.Select(command => command.GetProperty("name").GetString()),
                Is.EqualTo(new[] { TheModsConsoleCommand }));
            Assert.That(commands.Single().GetProperty("means").GetString(), Is.EqualTo(DispatchModule.CratesMeans));
            Assert.That(
                commands.Single().GetProperty("takes").EnumerateArray()
                    .Select(argument => argument.GetProperty("name").GetString()),
                Is.EqualTo(new[] { DispatchModule.Lane.Name }));
        });
    }

    // The bug this catches: a serve that cannot serve a modded game at all. econ run reads the code a
    // scenario's packs carry before it looks its modules up (ScenarioCode); serve did not, so a world whose
    // module comes off a pack - which is every world with a code mod in it - was refused before it started,
    // and no console command of a mod could be asked of a running game.
    [Test]
    public void Call_OfAConsoleCommandThePacksOwnCodeBrought_IsAnsweredByAServeOfThatScenario()
    {
        using var packs = PackFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = scenarios.Write(TheModsWorldFrom(packs.PackCarrying("testmod", TheModsAssembly)));
        using var serving = Serving.Start(
            ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
            _runs,
            new FakeClock(Now),
            NoModuleOfTheMod);

        _ = TheBinary(["call", "world:step", "--runs", _runs.Path], out _, out _);
        var asked = TheBinary(
            TheAskingOf(TheModsConsoleCommand, DispatchModule.LaneTheModFills.ToString(CultureInfo.InvariantCulture)),
            out var answered,
            out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(asked, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(
                TheResultIn(answered).GetProperty("crates").GetInt64(),
                Is.EqualTo(DispatchModule.CratesATickByDefault));
        });
    }

    // The mod's assembly as any pack's bytes, read off the disk beside the tests: the serve above has no
    // module of the mod in its catalog, so the pack's code is the only way the module reaches the world.
    private static byte[] TheModsAssembly =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestMod.dll"));

    private static ModuleCatalog NoModuleOfTheMod => new();

    private static string TheModsWorldFrom(string pack) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "testmod:served-console-from-a-pack",
          "packs": ["{{pack.Replace('\\', '/')}}"],
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // The stand-in mod's world, a tick long, which is all the console command needs: it reads the desk the
    // mod's own system fills.
    private const string TheModsWorld =
        """
        {
          "formatVersion": 2,
          "name": "testmod:served-console",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 1,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    private const string AWorldOfTwoCommandsAPageOfOne =
        """
        {
          "formatVersion": 2,
          "name": "testmod:served-console-pages",
          "modules": [
            { "id": "testmod:dispatch-desk", "version": "1.0.0" },
            { "id": "test:first-by-name", "version": "1.0.0" }
          ],
          "seed": 7,
          "ticks": 1,
          "settings": { "checkpointInterval": 1, "pageSize": 1 }
        }
        """;

    private string[] TheAskingOf(string command, string lane) =>
        ["call", command, "--lane", lane, "--runs", _runs.Path];

    /// <summary>A module whose one console command sorts ahead of the stand-in mod's.</summary>
    private sealed class FirstByNameModule : IModule
    {
        public NamespacedId Id => new("test:first-by-name");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.AddConsoleCommand(
                new NamespacedId("test:first"),
                "Answers nothing.",
                (in ControlRequest _, Utf8JsonWriter answer) => answer.WriteNullValue());
    }

    private static string? TheHashIn(string response) =>
        TheResultIn(response).GetProperty("stateHash").GetString();

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheMod);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheMod);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheMod => new(() => new DispatchModule());
}
