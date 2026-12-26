// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a developer types into the in-game console and what comes back: one line names an entry of the
/// registry and gives it its arguments, and the answer is the one a control client gets for the same entry
/// (work/m5-devtools-console/goal.md, <i>One registry</i>). A line nobody can run is answered with what was
/// wrong with it, and the console goes on taking lines.
/// </summary>
public class DeveloperConsoleTests
{
    private const string TheLaneTheModsCommandIsAsked = "2";

    // Why a run takes no command of its own, as a playback of a recording says it.
    private const string WhyNoCommandIsTaken =
        "A recording is being played back, and a playback plays the commands the recording logged and "
        + "nothing else.";

    private static readonly string[] TheThreeLinesRun = ["world:step 1", "world:stepp 2", "world:step 3"];

    private static readonly ConsoleArgument Count = new(
        "count",
        ConsoleArgumentKind.WholeNumber,
        "How many ticks to run; left out, one.",
        Optional: true);

    private static readonly ConsoleArgument Store = new(
        "store",
        ConsoleArgumentKind.Text,
        "The pack:name of the store to answer for.");

    private static readonly RunnableEntry Step = new(
        new ConsoleEntry("world:step", [Count], "Runs ticks."),
        (in ControlRequest request, Utf8JsonWriter answer) =>
            answer.WriteNumberValue(ControlArguments.WholeNumberOrNone(request, Count) ?? 1));

    private static readonly RunnableEntry Query = new(
        new ConsoleEntry("world:query", [Store], "Answers a store."),
        (in ControlRequest request, Utf8JsonWriter answer) =>
            answer.WriteStringValue(ControlArguments.Text(request, Store)));

    // What a console over a world that takes no command of its own answers for, which is the one thing a
    // line that changes a world is refused for here: a playback of a recording plays the commands the
    // recording logged and nothing else (work/m5-replay-scrubber/plan.json, T6).
    private static readonly RunnableEntry SetTunable = new(
        new ConsoleEntry("world:set-tunable", [], "Changes one tunable.", ChangesTheWorld: true),
        (in ControlRequest _, Utf8JsonWriter answer) => answer.WriteStringValue("set"));

    private static readonly RunnableEntry Broken = new(
        new ConsoleEntry("world:broken", [], "Fails."),
        (in ControlRequest _, Utf8JsonWriter _) =>
            throw new InvalidOperationException("the world is at tick 0 and cannot go back."));

    [Test]
    public void Run_ALineNamingAnEntryOfTheHostsOwnMethods_AnswersWhatTheEntryAnswered()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("world:step 12");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("12"));
        });
    }

    /// <summary>
    /// A typed line runs a module's own console command as it runs the host's: the console knows nothing of
    /// the mod beyond what its module registered.
    /// </summary>
    [Test]
    public void Run_ALineNamingAModulesConsoleCommand_AnswersWhatTheModuleAnswered()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run($"{ConsoleModule.Crates} {TheLaneTheModsCommandIsAsked}");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("""{"lane":2,"crates":0}"""));
        });
    }

    [Test]
    public void Run_ALineNamingAnEntryThatTakesNothing_RunsItWithNoArguments()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("world:step");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("1"), "the optional argument it was not given");
        });
    }

    [Test]
    public void Run_ANameNoEntryOfTheRunHolds_IsRefusedNamingIt_AndTheConsoleGoesOnTakingLines()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("world:stepp 1");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("world:stepp"));
            Assert.That(console.Run("world:step 3"), Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("3"));
            Assert.That(console.RefusedBecause, Is.Null, "the refusal is of the line it was about");
        });
    }

    [Test]
    public void Run_ALineLeavingOutAnArgumentTheEntryNeeds_IsRefusedNamingThatArgument()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step, Query);

        var ran = console.Run("world:query");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("store"));
            Assert.That(console.RefusedBecause, Does.Contain(Store.Means));
        });
    }

    [Test]
    public void Run_ALineWhoseWholeNumberIsNotOne_IsRefusedNamingTheArgumentAndWhatItTakes()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("world:step twelve");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("count"));
            Assert.That(console.RefusedBecause, Does.Contain("twelve"));
        });
    }

    [Test]
    public void Run_MoreValuesThanTheEntryTakes_IsRefusedNamingTheValueTooMany()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("world:step 1 2");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("world:step"));
            Assert.That(console.RefusedBecause, Does.Contain("2"));
        });
    }

    /// <summary>
    /// A command that throws is answered with what it said, exactly as a control client is answered
    /// (ControlConnection), and the console takes the next line: one broken command never ends a session.
    /// </summary>
    [Test]
    public void Run_AValueTooManyWhoseQuoteIsNeverClosed_IsRefusedSayingSo()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("""world:step 1 "two""");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("quote"));
        });
    }

    [Test]
    public void Run_AnEntryThatThrows_IsRefusedWithWhatItSaid_AndTheConsoleGoesOnTakingLines()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step, Broken);

        var ran = console.Run("world:broken");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Is.EqualTo("the world is at tick 0 and cannot go back."));
            Assert.That(console.Run("world:step 4"), Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("4"));
        });
    }

    [Test]
    public void Run_ATextValueInQuotes_CarriesTheSpacesInIt()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step, Query);

        var ran = console.Run("""world:query "testpack:the desk" """);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("""
                "testpack:the desk"
                """));
        });
    }

    [Test]
    public void Run_ATextValueWhoseQuoteIsNeverClosed_IsRefusedSayingSo()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step, Query);

        var ran = console.Run("""world:query "testpack:desk""");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("quote"));
        });
    }

    [Test]
    public void Run_ALineLongerThanAFieldHolds_IsRefusedNamingTheLimit()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run(new string('x', DeveloperConsole.MostCharactersALineHolds + 1));

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(
                console.RefusedBecause,
                Does.Contain(DeveloperConsole.MostCharactersALineHolds.ToString(
                    System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(console.LinesRun, Is.Zero, "what cannot be a line is not one the session ran");
        });
    }

    [Test]
    public void Run_NothingButSpaces_IsRefusedAndRunsNothing()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);

        var ran = console.Run("   ");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Is.Not.Null);
            Assert.That(console.LinesRun, Is.Zero);
        });
    }

    /// <summary>
    /// The lines a session has run, in the order they were run, the refused ones among them: what a developer
    /// steps back through, and what an agent reads to see what a session did.
    /// </summary>
    [Test]
    public void LinesRun_OfASessionThatRanSeveralLines_AreReadBackInTheOrderTheyWereRun()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);
        _ = console.Run("world:step 1");
        _ = console.Run("world:stepp 2");
        _ = console.Run("world:step 3");

        var run = TheLinesRunBy(console);

        Assert.That(run, Is.EqualTo(TheThreeLinesRun));
    }

    [Test]
    public void LinesRun_PastWhatTheHistoryHolds_AreTheLastOfThemWithTheOldestDropped()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, Step);
        for (var i = 0; i <= DeveloperConsole.LinesOfHistoryKept; i++)
        {
            _ = console.Run($"world:step {i}");
        }

        var run = TheLinesRunBy(console);

        Assert.Multiple(() =>
        {
            Assert.That(console.LinesRun, Is.EqualTo(DeveloperConsole.LinesOfHistoryKept));
            Assert.That(run[0], Is.EqualTo("world:step 1"), "the first line is the one dropped");
            Assert.That(run[^1], Is.EqualTo($"world:step {DeveloperConsole.LinesOfHistoryKept}"));
        });
    }


    /// <summary>
    /// A line that would change a world no command reaches - the world a playback of a recording holds - is
    /// refused before it runs, naming the line and saying why, so a developer scrubbing a recording is told
    /// rather than left to wonder what his line did (work/m5-replay-scrubber/goal.md, <i>Done when</i>).
    /// </summary>
    [Test]
    public void Run_ALineThatChangesTheWorld_OverARunThatTakesNoCommand_IsRefusedNamingTheLineAndWhy()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, WhyNoCommandIsTaken, SetTunable, Step);

        var ran = console.Run("world:set-tunable");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.False);
            Assert.That(console.RefusedBecause, Does.Contain("world:set-tunable"), "the line's own name");
            Assert.That(console.RefusedBecause, Does.Contain(WhyNoCommandIsTaken), "and why it did not run");
            Assert.That(TheAnswerOf(console), Is.Empty, "the entry never ran");
        });
    }

    /// <summary>
    /// And a line that only reads is answered over such a run exactly as it is over a running game: a
    /// developer reads a replayed world with the console as he reads a live one.
    /// </summary>
    [Test]
    public void Run_ALineThatOnlyReads_OverARunThatTakesNoCommand_AnswersAsItDoesOverARunningGame()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, WhyNoCommandIsTaken, SetTunable, Step);

        var ran = console.Run($"{ConsoleModule.Crates} {TheLaneTheModsCommandIsAsked}");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("""{"lane":2,"crates":0}"""));
        });
    }

    /// <summary>
    /// The same console over a run that does take commands runs that line: what the console refuses for is
    /// the run it is over and never the line alone.
    /// </summary>
    [Test]
    public void Run_ALineThatChangesTheWorld_OverARunThatTakesCommands_RunsIt()
    {
        using var host = new WorldHost();
        using var console = TheConsoleOver(host, SetTunable, Step);

        var ran = console.Run("world:set-tunable");

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True, console.RefusedBecause);
            Assert.That(TheAnswerOf(console), Is.EqualTo("\"set\""));
        });
    }

    private static DeveloperConsole TheConsoleOver(WorldHost host, params RunnableEntry[] methods) =>
        new(new ConsoleRegistry(methods, host.Build([new ConsoleModule()])));

    // The same console over a run that takes no command of its own, which is what a playback of a recording
    // is: the reason is the playback's own and the console only says it.
    private static DeveloperConsole TheConsoleOver(
        WorldHost host, string whyNoCommandIsTaken, params RunnableEntry[] methods) =>
        new(new ConsoleRegistry(methods, host.Build([new ConsoleModule()])), () => whyNoCommandIsTaken);

    private static string TheAnswerOf(DeveloperConsole console) => Encoding.UTF8.GetString(console.Answer);

    private static string[] TheLinesRunBy(DeveloperConsole console)
    {
        var run = new string[console.LinesRun];
        for (var i = 0; i < run.Length; i++)
        {
            run[i] = new string(console.LineRun(i));
        }

        return run;
    }
}
