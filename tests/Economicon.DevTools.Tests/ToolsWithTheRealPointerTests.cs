// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The owner's own check of the tools, done the way he does it: open them on their key, type into a field with
/// the keyboard and click the button beside it with the mouse (work/m5-devtools-console/goal.md, <i>How the
/// owner will check it</i>). Every other test of a command types and clicks by widget ID, whose path reads the
/// entry fields itself; these two go through the pointer the host reports, which is the only path a person has.
/// </summary>
/// <remarks>
/// Not run beside another fixture: these open a game host, and one process holds one SDL app at a time.
/// </remarks>
[NonParallelizable]
public class ToolsWithTheRealPointerTests
{
    private const string ConsoleEntry = "economicon.devtools:console-entry";
    private const string ConsoleRun = "economicon.devtools:console-run";
    private const string Transcript = "economicon.devtools:console-transcript";
    private const string TunableName = "economicon.devtools:tunable-name";
    private const string TunableValue = "economicon.devtools:tunable-value";
    private const string TunableSet = "economicon.devtools:tunable-set";
    private const string TunablesAnswer = "economicon.devtools:tunables-answer";

    // A value inside the stand-in's range and not the one it starts at, so the value the panel lists moving to
    // it says that this value and no other reached the run.
    private const long TheValueTyped = 8;

    [Test]
    public void Run_ALineTypedAndTheButtonClickedWithTheRealPointer_ShowsTheLineAndItsAnswer()
    {
        using var game = TheToolsOpen();

        game.ClickOn(ConsoleEntry);
        game.Type(ConsoleOfKnownLines.TheLineItRuns);
        game.ClickOn(ConsoleRun);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.WhatIsShownIn(Transcript),
                Is.EqualTo(
                    "> " + ConsoleOfKnownLines.TheLineItRuns + "\n" + ConsoleOfKnownLines.TheAnswerItGives),
                "the console ran the line standing in the entry when the pointer clicked RUN");
            Assert.That(game.Console.LinesRun, Is.EqualTo(1), "and ran it once");
        });
    }

    // The layout file saved while the tools are open is another tree on view, and the keyboard and the pointer
    // have to follow it there: input still going to the tree before it would leave the tools dead to a person
    // from the first edit on.
    [Test]
    public void Run_ALineTypedAndClickedWithTheRealPointerAfterTheLayoutWasReadAgain_ShowsTheLineAndItsAnswer()
    {
        using var game = TheToolsOpen();
        game.TheLayoutIsReadAgain();

        game.ClickOn(ConsoleEntry);
        game.Type(ConsoleOfKnownLines.TheLineItRuns);
        game.ClickOn(ConsoleRun);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.WhatIsShownIn(Transcript),
                Is.EqualTo(
                    "> " + ConsoleOfKnownLines.TheLineItRuns + "\n" + ConsoleOfKnownLines.TheAnswerItGives));
            Assert.That(game.Console.LinesRun, Is.EqualTo(1));
        });
    }

    [Test]
    public void Set_ATunableAndValueTypedAndTheButtonClickedWithTheRealPointer_ChangesItToWhatWasTyped()
    {
        using var game = TheToolsOpen();

        game.ClickOn(TunableName);
        game.Type(ListedTunables.Tunable);
        game.ClickOn(TunableValue);
        game.Type(TheValueTyped.ToString(System.Globalization.CultureInfo.InvariantCulture));
        game.ClickOn(TunableSet);

        // The change is a command, so the run takes it at the tick after the one the panel submitted it at.
        game.Tunables.ApplyWhatThisTickTakes(0);
        game.Tunables.ApplyWhatThisTickTakes(1);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.WhatIsShownIn(TunablesAnswer),
                Is.EqualTo(ListedTunables.TakenAtTheNextTick),
                "the panel took the change the pointer submitted");
            Assert.That(
                game.Tunables.Value,
                Is.EqualTo(TheValueTyped),
                "and the value that went in is the one typed into the panel's field");
        });
    }

    [Test]
    public void Set_AValueOutsideTheRangeTypedAndClickedWithTheRealPointer_IsRefusedNamingThatValue()
    {
        const long OutsideTheRange = ListedTunables.Highest + 1;
        using var game = TheToolsOpen();

        game.ClickOn(TunableName);
        game.Type(ListedTunables.Tunable);
        game.ClickOn(TunableValue);
        game.Type(OutsideTheRange.ToString(System.Globalization.CultureInfo.InvariantCulture));
        game.ClickOn(TunableSet);
        game.Tunables.ApplyWhatThisTickTakes(0);
        game.Tunables.ApplyWhatThisTickTakes(1);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.WhatIsShownIn(TunablesAnswer),
                Is.EqualTo(ListedTunables.RefusedFor(OutsideTheRange)),
                "the reason names the value that was typed, so the field is what the panel read");
            Assert.That(game.Tunables.Value, Is.Not.EqualTo(OutsideTheRange), "and nothing went in");
        });
    }

    private static GameUnderTheTools TheToolsOpen()
    {
        var game = new GameUnderTheTools();
        try
        {
            game.Press(game.TheOpenKey);

            // A frame with nothing pressed, so the press that opened them is not still standing in the input.
            game.AQuietFrame();
            Assert.That(game.ToolsAreOpen, Is.True, "the open key opened the tools");
            return game;
        }
        catch
        {
            game.Dispose();
            throw;
        }
    }
}
