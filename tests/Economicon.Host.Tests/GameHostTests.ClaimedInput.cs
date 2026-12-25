// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What the interface takes of a frame never reaches the game: a click or a wheel notch over a widget that
/// answers the pointer gives no order, one beside it does, and a press that began on either side stays there
/// until the button comes up. The proof is the orders the session was handed, counted at the session's own
/// door, so no world and no transport is in the way of them.
/// </summary>
public partial class GameHostTests
{
    private const int ScreenPixels = 32;

    // The widget takes the left half of the screen, so a point on the right half is one where the interface
    // answers nothing and the game behind it owns the pointer.
    private const int OverTheWidget = 8;
    private const int BesideTheWidget = 24;

    private const byte ClickOrder = 1;
    private const byte WheelOrder = 2;
    private const byte WalkOrder = 3;

    // Where the field sits, which is the lower half of the widget column: a press there gives it the
    // keyboard, as a player's would.
    private const int OverTheField = 24;

    [Test]
    public void NextFrame_AClickOverAWidgetThatTakesThePointer_GivesNoOrder()
    {
        using var game = new ClaimedInputGame();

        game.Click(at: OverTheWidget);

        Assert.That(game.OrdersGiven(), Is.Empty);
    }

    [Test]
    public void NextFrame_AClickBesideEveryWidget_GivesItsOrder()
    {
        using var game = new ClaimedInputGame();

        game.Click(at: BesideTheWidget);

        Assert.That(game.OrdersGiven(), Is.EqualTo(new[] { ClickOrder }));
    }

    [Test]
    public void NextFrame_TheWheelOverAWidgetThatTakesThePointer_GivesNoOrder()
    {
        using var game = new ClaimedInputGame();

        game.Scroll(at: OverTheWidget);

        Assert.That(game.OrdersGiven(), Is.Empty);
    }

    [Test]
    public void NextFrame_TheWheelBesideEveryWidget_GivesItsOrder()
    {
        using var game = new ClaimedInputGame();

        game.Scroll(at: BesideTheWidget);

        Assert.That(game.OrdersGiven(), Is.EqualTo(new[] { WheelOrder }));
    }

    /// <summary>
    /// A press that began on the game is the game's until the button comes up: the pointer dragged over the
    /// widget meanwhile leaves the bound action held, where a pointer the interface holds reads as nothing
    /// at all, and no second order comes of the drag.
    /// </summary>
    [Test]
    public void NextFrame_APressBegunOnTheGameAndDraggedOverAWidget_StaysWithTheGameUntilItIsReleased()
    {
        using var game = new ClaimedInputGame();

        game.PressAt(BesideTheWidget);
        Assert.That(game.Held(ClaimedInputGame.Select), Is.True, "the frame the press began in");

        game.DragTo(OverTheWidget);
        Assert.That(game.Held(ClaimedInputGame.Select), Is.True, "dragged over the widget, still the game's press");

        game.ReleaseAt(OverTheWidget);

        Assert.Multiple(() =>
        {
            Assert.That(game.Held(ClaimedInputGame.Select), Is.False, "the button came up");
            Assert.That(game.OrdersGiven(), Is.EqualTo(new[] { ClickOrder }), "one order, from the press alone");
        });
    }

    /// <summary>
    /// A press that began on a widget is the interface's until the button comes up: dragged onto the game
    /// and released there it gives no order, and the bound action is never held.
    /// </summary>
    [Test]
    public void NextFrame_APressBegunOnAWidgetAndDraggedOntoTheGame_GivesNoOrder()
    {
        using var game = new ClaimedInputGame();

        game.PressAt(OverTheWidget);
        game.DragTo(BesideTheWidget);
        Assert.That(game.Held(ClaimedInputGame.Select), Is.False, "the interface's press, not the game's");

        game.ReleaseAt(BesideTheWidget);

        Assert.That(game.OrdersGiven(), Is.Empty);
    }

    /// <summary>
    /// The mirror of the test above, for the press a frame begins after releasing an earlier one: one frame
    /// can carry a whole click and the press that follows it, and that press began on a widget too, so it is
    /// the interface's until the button comes up however far onto the game it is dragged.
    /// </summary>
    [Test]
    public void NextFrame_APressBegunOnAWidgetInTheFrameOfAnEarlierClick_StaysWithTheInterface()
    {
        using var game = new ClaimedInputGame();

        game.ClickAndPressAgainAt(OverTheWidget);
        Assert.That(game.Held(ClaimedInputGame.Select), Is.False, "the frame the second press began in");

        game.DragTo(BesideTheWidget);
        Assert.That(game.Held(ClaimedInputGame.Select), Is.False, "the interface's press, not the game's");

        game.ReleaseAt(BesideTheWidget);

        Assert.Multiple(() =>
        {
            Assert.That(game.Held(ClaimedInputGame.Select), Is.False, "the button came up on the interface's press");
            Assert.That(game.OrdersGiven(), Is.Empty);
        });
    }

    /// <summary>
    /// A key the game bound a command to gives the game no order while a field is being typed in: the W of
    /// "wheat" is a letter and not an order to walk (goal.md, <i>Missing on main</i>, "Typing would give game
    /// orders"). The same key gives its order again the moment the player leaves the field.
    /// </summary>
    [Test]
    public void NextFrame_AKeyBoundToACommandWhileAFieldHoldsTheKeyboard_GivesNoOrderUntilTheFieldIsLeft()
    {
        using var game = new ClaimedInputGame();

        // The same key is pressed twice, once with the field being typed in and once with the button holding
        // the keyboard instead. The orders are read at the end, because the frame's marker is a key too and
        // a field being typed in holds that back as well.
        game.Click(at: OverTheWidget, down: OverTheField);
        Assert.That(game.AFieldHoldsTheKeyboard, Is.True, "the press gave the field the keyboard");
        game.PressTheKeyBoundToWalking();

        game.Click(at: OverTheWidget, down: OverTheWidget);
        Assert.That(game.AFieldHoldsTheKeyboard, Is.False, "the player clicked onto the button");
        game.PressTheKeyBoundToWalking();

        Assert.That(
            game.OrdersGiven(),
            Is.EqualTo(new[] { WalkOrder }),
            "two presses of the key, and only the one made outside the field gave its order");
    }

    /// <summary>
    /// With no interface step set the host resolves and submits exactly as it did before there was one: a
    /// click anywhere on the screen, over where a widget would be or beside it, gives its order.
    /// </summary>
    [Test]
    public void NextFrame_WithNoInputStep_SubmitsWhatWasPressedWhereverThePointerIs(
        [Values(OverTheWidget, BesideTheWidget)] int at)
    {
        using var game = new ClaimedInputGame(withAnInterface: false);

        game.Click(at);

        Assert.That(game.OrdersGiven(), Is.EqualTo(new[] { ClickOrder }));
    }

    /// <summary>
    /// What the interface step costs a running frame in managed memory: nothing. The pointer moves, the
    /// wheel turns and the step answers on every measured frame, and the host resolves its bindings against
    /// the answer.
    /// </summary>
    [Test]
    public void NextFrame_WithAnInputStepOnEveryFrame_AllocatesNothing()
    {
        using var game = new ClaimedInputGame();

        Assert.That(Allocation.Measure(10, 64, game.MoveAndScrollOverAFrame), Is.Zero);
    }

    // A module that brings nothing but the engine's binding def type: a def type reaches a load only through
    // a module, and these tests want no world behind the bindings at all.
    private sealed class BindingsAlone : IModule
    {
        public NamespacedId Id => new("test:bindings-alone");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<InputBindingDef>(InputBindings.DefType, BindingMetadata.Default);

        public void Register(ModuleBuilder builder)
        {
        }
    }

    /// <summary>
    /// A host whose session door records the orders it is handed, with one screen of one button over the
    /// left half of it and the game's own actions mapped: the left button and the wheel turned away from
    /// the player each give an order of their own, and a key gives the marker that says the driver has
    /// caught up.
    /// </summary>
    private sealed class ClaimedInputGame : IDisposable
    {
        /// <summary>The action the test pack binds to the left mouse button.</summary>
        public static NamespacedId Select => new("testpack.bindings:select");

        /// <summary>The action it binds to the wheel turned away from the player.</summary>
        public static NamespacedId Zoom => new("testpack.bindings:zoom");

        /// <summary>The action it binds to a letter key, which is also a letter a field is typed with.</summary>
        public static NamespacedId Walk => new("testpack.bindings:walk");

        // Bound to a key, so no pointer claim can touch it: its order is the last one queued, and the
        // session submits in the order it was queued, so every order of the test is in once this one is.
        private static NamespacedId Marker => new("testpack.bindings:fire");

        private const byte MarkerOrder = 9;

        private static NamespacedId AnOrder => new("test:an-order");

        private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Warning);
        private readonly GameHost _host;
        private readonly PackSet _packs;
        private readonly WidgetTree _tree = new();
        private readonly ConcurrentQueue<byte> _given = new();
        private readonly KeySet _keysTaken = new();

        public ClaimedInputGame(bool withAnInterface = true)
        {
            _host = new GameHost(
                _log,
                new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
                ScreenPixels,
                ScreenPixels);
            _packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "bindings")]);
            var load = ContentLoad.Of(
                _packs, ModuleDefTypes.Of(new BindingsAlone()), new RuleValueCatalogue([]), _host.Bindings.Load);
            Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

            var face = new FixedAdvanceFontFace();
            _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Width = ScreenPixels / 2, Height = ScreenPixels / 2 },
                new ButtonWidget("buy", face, 2),
                id: "button");
            _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.TextField),
                new WidgetLayout { Width = ScreenPixels / 2, Height = ScreenPixels / 2 },
                new TextFieldWidget(face, 2),
                id: "field");
            _tree.LayOut(ScreenPixels, ScreenPixels);

            _host.StartSimulation(
                1,
                16,
                1,
                _ => new SessionPort(
                    static () => false,
                    (_, _, payload) =>
                    {
                        _given.Enqueue(payload[0]);
                        return 0;
                    },
                    static () => 0,
                    static () => 0ul));
            _host.QueueSpeed(0);
            _host.Commands.Add(Select, AnOrder, static payload => payload.WriteByte(ClickOrder));
            _host.Commands.Add(Zoom, AnOrder, static payload => payload.WriteByte(WheelOrder));
            _host.Commands.Add(Marker, AnOrder, static payload => payload.WriteByte(MarkerOrder));
            _host.Commands.Add(Walk, AnOrder, static payload => payload.WriteByte(WalkOrder));
            if (withAnInterface)
            {
                _host.InputStep = input =>
                {
                    _tree.ReportPointer(PointerFrameOf(input));

                    // A field being typed in takes the whole keyboard, because every letter is then the
                    // field's; with nothing being typed in, the game gets every key as before.
                    _keysTaken.Clear();
                    if (_tree.KeyboardIsTaken)
                    {
                        _keysTaken.AddEveryKey();
                    }

                    return new TakenInput
                    {
                        PointerIsTaken = _tree.PointerIsTaken,
                        KeysTaken = _keysTaken,
                        TextIsBeingTyped = _tree.KeyboardIsTaken,
                    };
                };
            }

            // One frame of nothing, so the pointer starts where no test put it and nothing a construction
            // injected is still waiting to be pumped.
            _host.Injection.MoveMouse(0, 0, 0, 0);
            Frame();
        }

        /// <summary>
        /// The orders the session was handed, read once the driver has certainly caught up with the frames
        /// so far: the marker is pressed, and its arrival means every order queued before it is in.
        /// </summary>
        public byte[] OrdersGiven()
        {
            _host.Injection.PressKey(Key.Space);
            Frame();
            Assert.That(
                SpinWait.SpinUntil(() => _given.Contains(MarkerOrder), 60_000),
                Is.True,
                "the marker order reached the session");
            return [.. _given.Where(static order => order != MarkerOrder)];
        }

        /// <summary>Whether a bound action reads as held as of the last frame.</summary>
        public bool Held(NamespacedId action) => _host.Bindings.Action(action).IsHeld;

        /// <summary>Whether a widget that is typed into holds the keyboard as of the last frame.</summary>
        public bool AFieldHoldsTheKeyboard => _tree.KeyboardIsTaken;

        /// <summary>
        /// Presses the letter key the game bound an order to, and pumps the frame that answers it. The key is
        /// let go again, so a later frame carries no press of its own.
        /// </summary>
        public void PressTheKeyBoundToWalking()
        {
            _host.Injection.PressKey(Key.W);
            Frame();
            _host.Injection.ReleaseKey(Key.W);
        }

        /// <summary>A whole click where the pointer is put, pressed in one frame and released in the next.</summary>
        public void Click(int at, int down = OverTheWidget)
        {
            PressAt(at, down);
            ReleaseAt(at, down);
        }

        public void PressAt(int at, int down = OverTheWidget)
        {
            _host.Injection.MoveMouse(at, down, 0, 0);
            _host.Injection.PressMouseButton(MouseButton.Left, at, down);
            Frame();
        }

        /// <summary>
        /// One frame carrying a press, its release and a second press, which is what a player clicking faster
        /// than the frame rate hands the host.
        /// </summary>
        public void ClickAndPressAgainAt(int at)
        {
            _host.Injection.MoveMouse(at, OverTheWidget, 0, 0);
            _host.Injection.PressMouseButton(MouseButton.Left, at, OverTheWidget);
            _host.Injection.ReleaseMouseButton(MouseButton.Left, at, OverTheWidget);
            _host.Injection.PressMouseButton(MouseButton.Left, at, OverTheWidget);
            Frame();
        }

        public void DragTo(int at)
        {
            _host.Injection.MoveMouse(at, OverTheWidget, 0, 0);
            Frame();
        }

        public void ReleaseAt(int at, int down = OverTheWidget)
        {
            _host.Injection.ReleaseMouseButton(MouseButton.Left, at, down);
            Frame();
        }

        /// <summary>
        /// One frame of a pointer that moves and a wheel that turns, which is the frame the interface step
        /// does its most work in: the pointer crosses on and off the widget as the run number alternates.
        /// </summary>
        public void MoveAndScrollOverAFrame(int run)
        {
            _host.Injection.MoveMouse(run % 2 == 0 ? OverTheWidget : BesideTheWidget, OverTheWidget, 1, 0);
            _host.Injection.ScrollWheel(0, 1);
            _host.NextFrame(default);
        }

        /// <summary>One notch of the wheel away from the player, where the pointer is put.</summary>
        public void Scroll(int at)
        {
            _host.Injection.MoveMouse(at, OverTheWidget, 0, 0);
            _host.Injection.ScrollWheel(0, 1);
            Frame();
        }

        public void Dispose()
        {
            _host.Dispose();
            _packs.Dispose();
            _log.Dispose();
        }

        // Which button is the pointer's and how far its wheel turned in notches are the host's to say, and
        // this is the whole of what a game writes to put a screen in front of its own input.
        private static PointerFrame PointerFrameOf(InputState input) =>
            new((int)input.MouseX, (int)input.MouseY)
            {
                WentDown = input.WasMouseButtonPressed(MouseButton.Left),
                WentUp = input.WasMouseButtonReleased(MouseButton.Left),
                IsDown = input.IsMouseButtonHeld(MouseButton.Left),
                WheelNotches = (int)input.WheelY,
            };

        private void Frame()
        {
            var before = _host.Report.HostFrame;
            _host.NextFrame(default);
            Assert.That(_host.Report.HostFrame, Is.GreaterThan(before), "the frame pumped");
            Assert.That(_host.Report.RefusedOrders, Is.Zero, "no order was refused for want of capacity");
        }
    }
}
