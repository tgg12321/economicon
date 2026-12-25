// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools on the key their own pack binds them to: a press of it opens them over whatever the game is
/// drawing and the next press closes them again, the keys they take while they are open reach no action the
/// game bound, and a mod that patches the binding moves them onto another key without a line of code changing
/// (work/m5-devtools-console/goal.md, <i>Done when</i>).
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host, and one process holds one SDL app at a time.
/// </remarks>
[NonParallelizable]
public class DevelopmentToolsTests
{
    /// <summary>What the tools' own pack binds opening them to, which no file of the engine names.</summary>
    private const string TheBindingThePackDeclares = "economicon.devtools:open-the-tools-on-f1";

    /// <summary>The key the mod beside the tools' pack patches that binding onto.</summary>
    private const Key TheKeyTheModMovesThemTo = Key.F4;

    /// <summary>The field of the tools' own pack a typed console line stands in.</summary>
    private const string TheConsolesEntry = "economicon.devtools:console-entry";

    /// <summary>A button of the tools' own pack, whose command the host itself answers.</summary>
    private const string ThePauseButton = "economicon.devtools:pause";

    /// <summary>What a test types into the console's entry, which means nothing to any console.</summary>
    private const string ALineTyped = "wage";

    [Test]
    public void Read_TheEnginesOwnToolsPack_BindsOpeningTheToolsToOneKey()
    {
        var tools = LoadedTools.Read();

        Assert.Multiple(() =>
        {
            Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
            Assert.That(
                tools.Bindings.TryKey(DevelopmentTools.OpenAction, out var key),
                Is.True,
                "the key the tools open on is a binding def of their own pack");
            Assert.That(key, Is.Not.EqualTo(Key.Unknown));
        });
    }

    [Test]
    public void WhatTheToolsTook_TheOpenKeyPressed_OpensTheToolsAndLeavesTheRunningScreenAsItWas()
    {
        using var game = new GameUnderTheTools();

        game.Press(game.TheOpenKey);

        Assert.Multiple(() =>
        {
            Assert.That(game.ToolsAreOpen, Is.True);
            Assert.That(game.TheRunningScreenStillShowsItsOwnWidget, Is.True);
        });
    }

    [Test]
    public void WhatTheToolsTook_TheOpenKeyPressedTwice_ClosesTheToolsAgain()
    {
        using var game = new GameUnderTheTools();

        game.Press(game.TheOpenKey);
        game.Press(game.TheOpenKey);

        Assert.That(game.ToolsAreOpen, Is.False);
    }

    [Test]
    public void WhatTheToolsTook_WhileTheToolsAreOpen_KeepsThatKeyFromTheActionTheGameBoundItTo()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.Press(game.TheGamesOwnKey);

        Assert.That(game.WasPressed(GameUnderTheTools.Walking), Is.False, "the tools hold the keyboard while they are open");
    }

    [Test]
    public void WhatTheToolsTook_OnceTheToolsAreClosedAgain_LetsThatKeyReachTheGamesOwnAction()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);
        game.Press(game.TheOpenKey);

        game.Press(game.TheGamesOwnKey);

        Assert.That(game.WasPressed(GameUnderTheTools.Walking), Is.True);
    }

    [Test]
    public void WhatTheToolsTook_ThePressThatClosesTheTools_IsTakenAndNothingElseIs()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.Press(game.TheOpenKey);

        Assert.Multiple(() =>
        {
            Assert.That(
                game.TookLastFrame(game.TheOpenKey),
                Is.True,
                "the press that closed the tools was theirs, so no action the game bound to it fires");
            Assert.That(
                game.TookLastFrame(game.TheGamesOwnKey),
                Is.False,
                "and with the tools closed again the rest of the keyboard is the game's");
        });
    }

    [Test]
    public void WhatTheToolsTook_TextTypedAfterAClickOnTheConsolesEntry_PutsItIntoThatField()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.ClickOn(TheConsolesEntry);
        game.Type(ALineTyped);

        Assert.That(game.WhatIsStandingIn(TheConsolesEntry), Is.EqualTo(ALineTyped));
    }

    [Test]
    public void WhatTheToolsTook_AClickOnOneOfTheirButtons_GivesNoOrderToTheGame()
    {
        using var game = new GameUnderTheTools();
        game.Press(game.TheOpenKey);

        game.ClickOn(ThePauseButton);
        var selectedOnTheClicksOwnFrame = game.WasPressed(GameUnderTheTools.Selecting);
        game.FramesUntilTheRunHasAnswered();

        Assert.Multiple(() =>
        {
            Assert.That(
                selectedOnTheClicksOwnFrame,
                Is.False,
                "the tools hold the pointer while it is over one of their widgets");
            Assert.That(game.Time.Paused, Is.True, "and the button the click landed on gave its own command");
        });
    }

    [Test]
    public void WhatTheToolsTook_AClickWithTheToolsClosed_LeavesThePointerToTheGame()
    {
        using var game = new GameUnderTheTools();

        game.ClickAt(0, 0);

        Assert.That(game.WasPressed(GameUnderTheTools.Selecting), Is.True);
    }

    [Test]
    public void Read_AModThatPatchesTheOpenBinding_MovesTheToolsOntoTheKeyItNames()
    {
        var tools = LoadedTools.Read(TestPackFolder.RebindingMod);

        Assert.Multiple(() =>
        {
            Assert.That(tools.Load.Errors, Is.Empty, tools.Faults());
            Assert.That(tools.Bindings.TryKey(DevelopmentTools.OpenAction, out var key), Is.True);
            Assert.That(key, Is.EqualTo(TheKeyTheModMovesThemTo));
        });
    }

    [Test]
    public void WhatTheToolsTook_WithAModPatchingTheBinding_OpensTheToolsOnTheKeyTheModNames()
    {
        using var game = new GameUnderTheTools(TestPackFolder.RebindingMod);

        game.Press(TheKeyTheModMovesThemTo);

        Assert.Multiple(() =>
        {
            Assert.That(game.TheOpenKey, Is.EqualTo(TheKeyTheModMovesThemTo));
            Assert.That(game.ToolsAreOpen, Is.True);
        });
    }

    /// <summary>
    /// The one binding of the pack, named here so that a pack renaming it is caught: a mod patches a binding
    /// by its ID, so the ID is as much the tools' promise to a modder as the widget IDs are.
    /// </summary>
    [Test]
    public void Read_TheEnginesOwnToolsPack_DeclaresTheOpenBindingUnderTheIdAModWouldPatch()
    {
        var tools = LoadedTools.Read();

        Assert.That(
            tools.Load.Defs.Select(def => def.Id.ToString()),
            Has.Member(TheBindingThePackDeclares));
    }
}
