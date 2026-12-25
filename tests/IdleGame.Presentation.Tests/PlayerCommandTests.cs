// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Platform;
using Economicon.Sim;
using Economicon.UI;
using NUnit.Framework;

namespace IdleGame.Presentation.Tests;

/// <summary>
/// The six commands a player gives, each from a click on the button bound to it: the click reaches the map
/// of actions to commands a host wires to its session, and the command carries the payload the screen chose.
/// A key bound to the same action gives the same command through the same map, so nothing of this path is
/// the mouse's own.
/// </summary>
[TestFixture]
internal sealed class PlayerCommandTests
{
    private const int Goods = 3;
    private const int Kinds = 3;
    private const int PixelSize = 8;
    private const int Width = 160;
    // Room for a button per command the screen binds, so the last of them is laid out where a click reaches
    // it rather than past the screen's own height.
    private const int Height = 320;
    private const int ButtonHeight = 24;

    // Room for the largest payload any of the game's commands carries, which is a session's own limit.
    private const int PayloadBytes = 128;

    /// <summary>The commands a player of this game gives, by the names the view model binds them under.</summary>
    private static readonly string[] PlayerCommands =
    [
        nameof(GameReadings.Sell),
        nameof(GameReadings.SwitchAutoSell),
        nameof(GameReadings.BuyWorkshop),
        nameof(GameReadings.BuyUpgrade),
        nameof(GameReadings.Restart),
        nameof(GameReadings.SaveGame),
        nameof(GameReadings.ChooseTheNextWindowSize),
        nameof(GameReadings.ChooseTheNextWindowMode),
        nameof(GameReadings.ShowTheNextAction),
        nameof(GameReadings.UseTheNextKey),
        nameof(GameReadings.PutTheKeyBack),
        nameof(GameReadings.StopCatchingUp),
    ];

    private static readonly long[] UpgradeCosts = [500, 200, 1_000];

    [Test]
    public void Click_OnTheButtonBoundToSelling_GivesTheSaleTheScreenChose()
    {
        var screen = new Screen();
        screen.Readings.ChosenGood = 2;
        screen.Readings.UnitsToSell = 5;

        screen.Click(nameof(GameReadings.Sell));

        var payload = screen.PayloadOf(IdleModule.Sell);
        var sale = Sale.Read(ref payload);
        Assert.Multiple(() =>
        {
            Assert.That(sale.Good, Is.EqualTo(2));
            Assert.That(sale.Count, Is.EqualTo(5));
        });
    }

    /// <summary>
    /// The switch is the command: one click on the button turns the standing order of the good the screen
    /// shows on, because a new game has it off, so a player needs nothing outside the window to start one
    /// (work/m7-idle-game/questions.md, A7).
    /// </summary>
    [Test]
    public void Click_OnTheButtonBoundToTheAutoSellSwitch_TurnsTheStandingOrderOfTheChosenGoodOn()
    {
        var screen = new Screen();
        screen.Readings.ChosenGood = 1;

        screen.Click(nameof(GameReadings.SwitchAutoSell));

        var payload = screen.PayloadOf(IdleModule.SwitchAutoSell);
        var order = StandingOrder.Read(ref payload);
        Assert.Multiple(() =>
        {
            Assert.That(order.Good, Is.EqualTo(1));
            Assert.That(order.On, Is.True);
            Assert.That(screen.Readings.AutoSellOn, Is.True);
        });
    }

    /// <summary>
    /// And a second click turns it off again, which is what makes the one button a switch rather than a way
    /// of asking for the same thing twice.
    /// </summary>
    [Test]
    public void Click_OnTheAutoSellSwitchTwice_TurnsTheStandingOrderOffAgain()
    {
        var screen = new Screen();

        screen.Click(nameof(GameReadings.SwitchAutoSell));
        screen.Click(nameof(GameReadings.SwitchAutoSell));

        var payload = screen.LastPayloadOf(IdleModule.SwitchAutoSell);
        var order = StandingOrder.Read(ref payload);
        Assert.Multiple(() =>
        {
            Assert.That(order.On, Is.False);
            Assert.That(screen.Readings.AutoSellOn, Is.False);
        });
    }

    [Test]
    public void Click_OnTheButtonBoundToBuyingAWorkshop_GivesThePurchaseOfTheKindTheScreenChose()
    {
        var screen = new Screen();
        screen.Readings.ChosenKind = 2;

        screen.Click(nameof(GameReadings.BuyWorkshop));

        var payload = screen.PayloadOf(IdleModule.BuyWorkshop);
        Assert.That(Purchase.Read(ref payload).Row, Is.EqualTo(2));
    }

    [Test]
    public void Click_OnTheButtonBoundToBuyingAnUpgrade_GivesThePurchaseOfTheUpgradeTheScreenChose()
    {
        var screen = new Screen();
        screen.Readings.ChosenUpgrade = 1;

        screen.Click(nameof(GameReadings.BuyUpgrade));

        var payload = screen.PayloadOf(IdleModule.BuyUpgrade);
        Assert.That(Purchase.Read(ref payload).Row, Is.EqualTo(1));
    }

    [Test]
    public void Click_OnTheButtonBoundToRestarting_GivesTheRestartTheScreenChose()
    {
        var screen = new Screen();
        screen.Readings.ChosenRestart = 0;

        screen.Click(nameof(GameReadings.Restart));

        var payload = screen.PayloadOf(IdleModule.Restart);
        Assert.That(Purchase.Read(ref payload).Row, Is.Zero);
    }

    /// <summary>
    /// A press on the save button asks the program to save, and asks the simulation for nothing: a save is
    /// the program's own, and a world that knew of it would hash differently for having been saved
    /// (work/m7-idle-game/questions.md, A9).
    /// </summary>
    [Test]
    public void Click_OnTheButtonBoundToSaving_AsksTheProgramForASaveAndTheWorldForNothing()
    {
        var screen = new Screen();
        var saves = 0;
        screen.Readings.SavesWith(() => saves++);

        screen.Click(nameof(GameReadings.SaveGame));

        Assert.Multiple(() =>
        {
            Assert.That(saves, Is.EqualTo(1));
            Assert.That(screen.Commands, Is.Empty, "a save queues no order of the world's");
        });
    }

    /// <summary>
    /// The stop button of the screen the game opens on asks the program to stop carrying the time away on,
    /// and asks the world for nothing: the ticks a game missed are run by the program that loaded the save
    /// and no tick of the simulation knows of them (work/m7-idle-game/plan.json, T13).
    /// </summary>
    [Test]
    public void Click_OnTheButtonBoundToStoppingTheCatchUp_AsksTheProgramToStopItAndTheWorldForNothing()
    {
        var screen = new Screen();
        var stops = 0;
        screen.Readings.StopsTheCatchUpWith(() => stops++);

        screen.Click(nameof(GameReadings.StopCatchingUp));

        Assert.Multiple(() =>
        {
            Assert.That(stops, Is.EqualTo(1));
            Assert.That(screen.Commands, Is.Empty, "stopping a catch-up queues no order of the world's");
        });
    }

    /// <summary>
    /// A press on the stop button before a program said what stops a catch-up is told so rather than losing
    /// the press, as a press on the save button is.
    /// </summary>
    [Test]
    public void StopCatchingUp_BeforeAProgramSaysWhatStopsACatchUp_IsRefused()
    {
        var readings = new GameReadings(
            PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);

        Assert.That(readings.StopCatchingUp, Throws.InvalidOperationException);
    }

    /// <summary>
    /// A press on the save button before a program said where a save goes is told so rather than losing the
    /// press, as a command given before the commands are mapped is.
    /// </summary>
    [Test]
    public void SaveGame_BeforeAProgramSaysWhereASaveGoes_IsRefused()
    {
        var readings = new GameReadings(
            PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);

        Assert.That(readings.SaveGame, Throws.InvalidOperationException);
    }

    /// <summary>
    /// A click on a button bound to nothing of the game gives no command: only these are bound, so a screen
    /// cannot reach a command the game never declared. Six of them are the game's own, five change what the
    /// player chose about the program itself, and one stops the game carrying on the time it was away.
    /// </summary>
    [Test]
    public void Command_OfTheGame_IsOneOfTheTwelveAPlayerGives()
    {
        Assert.That(GameReadings.BoundCommandNames, Is.EqualTo(string.Join(", ", PlayerCommands)));
    }

    /// <summary>
    /// The game's commands reach no simulation until a program maps them, and a screen that gives one before
    /// that is told so rather than losing the click.
    /// </summary>
    [Test]
    public void Command_GivenBeforeTheCommandsAreMapped_IsRefused()
    {
        var readings = new GameReadings(
            PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);

        Assert.That(readings.Sell, Throws.InvalidOperationException);
    }

    /// <summary>
    /// A screen of the game as a player clicks it: one button for each of the five commands, bound to the
    /// view model by name, over a map of actions to commands that records what was submitted instead of
    /// queueing it in a session. The face measures text without rasterizing a glyph, because what these
    /// buttons say does not matter.
    /// </summary>
    private sealed class Screen
    {
        private readonly FixedAdvanceFace _face = new();
        private readonly WidgetTree _tree = new();
        private readonly BoundValues<GameReadings> _bound;
        private readonly List<(NamespacedId Type, byte[] Payload)> _submitted = [];

        internal Screen()
        {
            this.Readings = new GameReadings(
                PublicationHandover<long>.MinimumBufferCount, Goods, Kinds, UpgradeCosts);
            this.Readings.MapCommands(new ActionCommands(
                (type, payload) => _submitted.Add((type, payload.ToArray())), PayloadBytes));
            _bound = new BoundValues<GameReadings>(this.Readings);

            var buttons = new List<(string Name, int Widget)>();
            foreach (var name in PlayerCommands)
            {
                buttons.Add((
                    name,
                    _tree.Add(
                        WidgetTree.Root,
                        _tree.KindFor(WidgetTree.Button),
                        new WidgetLayout { Height = ButtonHeight },
                        new ButtonWidget(name, _face, PixelSize),
                        id: name)));
            }

            // After the layout, because binding a command reads the widget it is bound to.
            _tree.LayOut(Width, Height);
            foreach (var (name, widget) in buttons)
            {
                _bound.Gives(_tree, widget, name, this.Readings.Give);
            }
        }

        internal GameReadings Readings { get; }

        /// <summary>The orders of the world the clicks queued, in the order they were given.</summary>
        internal IReadOnlyList<(NamespacedId Type, byte[] Payload)> Commands => _submitted;

        /// <summary>Clicks the button bound to the command of that name, as a player clicks it.</summary>
        internal void Click(string command)
        {
            Assert.That(_tree.Click(command, atMilliseconds: 1), Is.EqualTo(InputRefusal.None));
            Assert.That(_bound.Clicked(_tree, _tree.WidgetOf(command)), Is.True, "the click gave no command");
        }

        /// <summary>The payload of the one command of that type the clicks submitted.</summary>
        internal ByteReader PayloadOf(NamespacedId type)
        {
            var of = _submitted.Where(order => order.Type == type).ToArray();
            Assert.That(of, Has.Length.EqualTo(1), $"the clicks gave {of.Length} commands of '{type}'");
            return new ByteReader(of[0].Payload);
        }

        /// <summary>The payload of the last command of that type, for clicks that gave more than one.</summary>
        internal ByteReader LastPayloadOf(NamespacedId type)
        {
            var of = _submitted.Where(order => order.Type == type).ToArray();
            Assert.That(of, Is.Not.Empty, $"the clicks gave no command of '{type}'");
            return new ByteReader(of[^1].Payload);
        }
    }
}
