// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The mod's own console command, asked of a running game from outside the process that runs it: a serve of
/// the game and <c>econ call</c> with the command's own name are the whole path
/// (work/m7-idle-mods/goal.md, "C# mod": a console command). The mod answers for itself, a bad argument
/// comes back as the mod's reason, and the world is not moved by either.
/// </summary>
public partial class IdleGameCodeModBuildTests
{
    /// <summary>The mod's console command and the words it refuses a bad haul with, as its own code says them.</summary>
    private const string TheModsConsoleCommand = "idle.code:yard";
    private const string NoHaul = "is no haul";

    /// <summary>What asking for it does, which the mod's own code gives whoever lists a world's commands.</summary>
    private const string WhatItMeans =
        "Says what the salvage yard holds and whether the haul of scrap you name could be taken now.";

    /// <summary>A whole number that is no haul, which the mod itself refuses.</summary>
    private const string NoUnits = "0";

    /// <summary>An argument that is no whole number at all, refused by what the mod declared it takes.</summary>
    private const string NotANumber = "a barrowful";

    /// <summary>The haul the answer is asked about, which one tick's scrap is enough for.</summary>
    private const string TwoUnits = "2";

    /// <summary>
    /// How long a serve here runs for, and on how many threads: one tick, which the step below runs, so the
    /// claims of the scenario hold when the serve is stopped.
    /// </summary>
    private const int OneTick = 1;
    private const string OneThread = "1";

    /// <summary>How long the serve is given to write its connection file, and how often that is looked for.</summary>
    private static readonly TimeSpan BetweenLooksForTheServe = TimeSpan.FromMilliseconds(100);
    private const string ConnectionFileName = "control.json";

    // The bug this catches: a console command a module registers that no caller outside the game can reach,
    // or one the host answers for the module - the mod's own words are what a player or an agent reads.
    [Test]
    public async Task Console_OfTheModsOwnCommand_IsAnsweredByTheModFromOutsideTheRunningGame()
    {
        using var folder = ScratchFolder.Create();
        var scenario = folder.Write("served.json", TheScenario(OneTick, command: null, taken: 0));
        var runs = folder.PathOf("runs");
        using var serve = RunningCommand.Start(
            Worktree.Root, "dotnet", [Econ, "serve", scenario, "--runs", runs, "--threads", OneThread]);
        var run = await TheServedRunFolderIn(runs);

        var stepped = await EconAsync("call", "world:step", "--run", run);
        var asked = await EconAsync("call", TheModsConsoleCommand, "--units", TwoUnits, "--run", run);
        var served = await StopAndWaitFor(serve, run);

        Assert.Multiple(() =>
        {
            Assert.That(stepped.ExitCode, Is.Zero, stepped.Output);
            Assert.That(asked.ExitCode, Is.Zero, asked.Output);
            Assert.That(served.ExitCode, Is.Zero, served.Output);
            Assert.That(
                TheResultIn(asked).GetRawText(),
                Is.EqualTo($$"""{"onTheHeap":{{ScrapEachTick}},"takenOut":0,"haul":2,"canBeTaken":true}"""));
        });
    }

    // The bug this catches: a console command that takes whatever it is handed - an argument it cannot read
    // read as zero, or one it answers for anyway - so a caller learns nothing about what it got wrong.
    [Test]
    public async Task Console_WithAnArgumentTheModRefuses_IsRefusedNamingTheCommand_AndTheWorldDoesNotMove()
    {
        using var folder = ScratchFolder.Create();
        var scenario = folder.Write("refused.json", TheScenario(OneTick, command: null, taken: 0));
        var runs = folder.PathOf("runs");
        using var serve = RunningCommand.Start(
            Worktree.Root, "dotnet", [Econ, "serve", scenario, "--runs", runs, "--threads", OneThread]);
        var run = await TheServedRunFolderIn(runs);

        _ = await EconAsync("call", "world:step", "--run", run);
        var before = await EconAsync("call", "world:state-hash", "--run", run);
        var asked = await EconAsync("call", TheModsConsoleCommand, "--units", NoUnits, "--run", run);
        var askedInWords = await EconAsync("call", TheModsConsoleCommand, "--units", NotANumber, "--run", run);
        var after = await EconAsync("call", "world:state-hash", "--run", run);
        var served = await StopAndWaitFor(serve, run);

        Assert.Multiple(() =>
        {
            Assert.That(asked.ExitCode, Is.Not.Zero, "a refused command is not an answer");
            Assert.That(asked.StandardError, Does.Contain(TheModsConsoleCommand));
            Assert.That(asked.StandardError, Does.Contain(NoHaul));
            Assert.That(asked.StandardError, Does.Contain($"asked about {NoUnits},"));
            Assert.That(askedInWords.ExitCode, Is.Not.Zero, "a refused command is not an answer");
            Assert.That(askedInWords.StandardError, Does.Contain(TheModsConsoleCommand));
            Assert.That(askedInWords.StandardError, Does.Contain(NotANumber));
            Assert.That(served.ExitCode, Is.Zero, served.Output);
            Assert.That(TheHashIn(after), Is.EqualTo(TheHashIn(before)));
        });
    }

    // How anyone finds the mod's command at all, with no console to type in and no code to read (the
    // visibility rule): the world being served lists it with what asking for it does.
    [Test]
    public async Task Console_OfTheRunningGame_ListsTheModsOwnCommandAndWhatItMeans()
    {
        using var folder = ScratchFolder.Create();
        var scenario = folder.Write("listed.json", TheScenario(OneTick, command: null, taken: 0));
        var runs = folder.PathOf("runs");
        using var serve = RunningCommand.Start(
            Worktree.Root, "dotnet", [Econ, "serve", scenario, "--runs", runs, "--threads", OneThread]);
        var run = await TheServedRunFolderIn(runs);

        _ = await EconAsync("call", "world:step", "--run", run);
        var listed = await EconAsync("call", "world:console", "--run", run);
        var served = await StopAndWaitFor(serve, run);

        var commands = TheResultIn(listed).GetProperty("commands").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(listed.ExitCode, Is.Zero, listed.Output);
            Assert.That(served.ExitCode, Is.Zero, served.Output);
            Assert.That(
                commands.Select(command => command.GetProperty("name").GetString()),
                Is.EqualTo(new[] { TheModsConsoleCommand }));
            Assert.That(commands.Single().GetProperty("means").GetString(), Is.EqualTo(WhatItMeans));
        });
    }

    private static async Task<CommandResult> StopAndWaitFor(RunningCommand serve, string run)
    {
        var stopped = await EconAsync("call", "host:stop", "--run", run);
        Assert.That(stopped.ExitCode, Is.Zero, stopped.Output);
        return await serve.WaitAsync(BuildTimeout);
    }

    private static Task<CommandResult> EconAsync(params string[] arguments) =>
        Command.RunAsync(Worktree.Root, BuildTimeout, "dotnet", [Econ, .. arguments, "--json"]);

    private static string? TheHashIn(CommandResult answered) =>
        TheResultIn(answered).GetProperty("stateHash").GetString();

    private static JsonElement TheResultIn(CommandResult answered)
    {
        using var answer = JsonDocument.Parse(answered.StandardOutput);
        return answer.RootElement.GetProperty("result").Clone();
    }

    // A serve writes the connection file once its world stands, so the file is the world being served.
    private static async Task<string> TheServedRunFolderIn(string runs)
    {
        var waited = Stopwatch.StartNew();
        while (waited.Elapsed < BuildTimeout)
        {
            if (Directory.Exists(runs)
                && Directory.GetDirectories(runs)
                    .FirstOrDefault(run => File.Exists(Path.Combine(run, ConnectionFileName))) is { } served)
            {
                return served;
            }

            await Task.Delay(BetweenLooksForTheServe);
        }

        throw new TimeoutException($"No world was being served out of '{runs}' within {BuildTimeout}.");
    }
}
