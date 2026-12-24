// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// A bound button's command, from the click to the effect: the frame the click is pumped in gives the view
/// model's command, which queues an order through the host; the world applies it at the tick it targets, and
/// what it did reaches the screen in a later publication, never out of the click. A click the order queue has
/// no room for is counted in the frame's report instead of being thrown at the screen.
/// </summary>
public partial class GameHostTests
{
    /// <summary>The payload of the one command a click gives, and so the value the store ends up holding.</summary>
    private const byte CratesOrdered = 7;

    /// <summary>The action the button's command is mapped to, which no pack binds to a key.</summary>
    private static NamespacedId LoadCrates => new("test:load-crates");

    // The whole path, end to end: the click is injected before a frame, that frame gives the command and
    // queues one order, the session takes it, and a later frame reads what it did off the view model.
    [Test]
    public void BoundButtonsCommandQueuesOneOrderInTheFrameAfterTheClickAndItsEffectComesBackPublished()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Warning);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        using var host = new GameHost(
            log,
            new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame),
            ScreenPixels,
            ScreenPixels);
        var probe = new Probe(entered, release);
        var gate = new Gate { Hold = false };
        var store = new NamespacedId("test:stock");
        var view = new NamespacedId("test:stock-view");
        var stock = new StockView(host, LoadCrates);
        var buffer = new PublicationHandover<long>(3, 1);
        var publication = new Publication<long>(buffer, new Counts());
        probe.Publish = builder =>
        {
            var table = builder.AddTableStore(store, 1, typeof(long));
            var action = builder.AddAction(
                new ActionDeclaration<byte>(new NamespacedId("test:load"), new SetValue(table))
                {
                    Writes = [store],
                });
            builder.AddCommandType(probe.Id, action, static (ref ByteReader reader) => reader.ReadByte("crates"));
            builder.AddPublication(
                new PublicationDeclaration(view, new PublishedColumn(store, 0)) { Reads = [store] });
        };
        probe.Connect = world => host.OpenView(
            view,
            buffer,
            () => world.Subscribe(view, publication),
            () => world.Unsubscribe(view),
            (_, lease) =>
            {
                if (!lease.Rows.IsEmpty)
                {
                    stock.Crates = lease.Rows[0];
                }
            });
        var screen = ButtonBoundTo(host, stock, "Load");
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, gate, probe), playerSlot: 1);
        host.Commands.Add(LoadCrates, probe.Id, static payload => payload.WriteByte(CratesOrdered));
        host.NextFrame(default);
        Assert.That(stock.Crates, Is.Zero, "nothing has been ordered yet");

        ClickTheButton(host);
        host.NextFrame(default);

        Assert.That(
            SpinWait.SpinUntil(() => host.TryReadTarget(out _), 2000),
            Is.True,
            "the frame the click was pumped in queued one order, and the session took it");
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    host.NextFrame(default);
                    return stock.Crates == CratesOrdered;
                },
                2000),
            Is.True,
            "a later publication carried what the command did to the store");
        Assert.Multiple(() =>
        {
            Assert.That(host.TryReadTarget(out _), Is.False, "one click gave one order");
            Assert.That(host.Report.RefusedOrders, Is.Zero);
            Assert.That(screen.Clicks, Is.EqualTo(1));
        });
        host.Dispose();
    }

    // A full ring is the one thing that can go wrong between the click and the sim, and it is the host's to
    // report: the screen's click is answered as every other, and the frame says an order was refused.
    [Test]
    public void BoundButtonClickedWhileTheOrderQueueIsFull_CountsARefusedOrderAndThrowsNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Warning);
        using var host = new GameHost(
            log,
            new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame),
            ScreenPixels,
            ScreenPixels);
        var stock = new StockView(host, LoadCrates);
        var screen = ButtonBoundTo(host, stock, "Load");
        host.StartSimulation(
            1,
            1,
            1,
            static _ => new SessionPort(static () => false, static (_, _, _) => 0, static () => 0));
        host.Commands.Add(LoadCrates, new NamespacedId("test:load"), static payload => payload.WriteByte(1));
        host.QueueSpeed(0);
        host.NextFrame(default);

        // The one order the ring holds, never collected, so the click's own order finds no room. A full ring
        // is the caller's to clear with TryReadTarget, so nothing the simulation does empties it.
        host.QueueOrder(1, new NamespacedId("test:load"), [CratesOrdered]);
        ClickTheButton(host);
        host.NextFrame(default);

        var json = host.Report.ToJson();
        Assert.Multiple(() =>
        {
            Assert.That(host.Report.RefusedOrders, Is.EqualTo(1), "the click's order found no room");
            Assert.That(screen.Clicks, Is.EqualTo(1), "and the screen answered the click all the same");
            Assert.That(
                JsonDocument.Parse(json).RootElement.GetProperty("refusedOrders").GetInt32(),
                Is.EqualTo(1),
                "which an agent reads out of the frame's own report");
        });
        Console.WriteLine(json);
        host.Dispose();
    }

    // One button over the whole screen, bound to the view model's command by name, with the pointer reported
    // to it from the host's own input step: the whole of what a game writes to put a button in front of the
    // simulation.
    private static BoundButtonScreen ButtonBoundTo(GameHost host, StockView stock, string command)
    {
        var screen = new BoundButtonScreen(stock, command);
        host.InputStep = screen.ReportThePointer;
        return screen;
    }

    // A whole click where the button is, injected before the frame that pumps it.
    private static void ClickTheButton(GameHost host)
    {
        host.Injection.MoveMouse(1, 1, 0, 0);
        host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
        host.Injection.ReleaseMouseButton(MouseButton.Left, 1, 1);
    }

    private sealed class BoundButtonScreen
    {
        private readonly WidgetTree _tree = new();
        private readonly BoundValues<StockView> _bound;

        internal BoundButtonScreen(StockView stock, string command)
        {
            _bound = new BoundValues<StockView>(stock);
            var button = _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Width = ScreenPixels, Height = ScreenPixels },
                new ButtonWidget("Load", new FixedAdvanceFontFace(), 2),
                "button");
            _tree.LayOut(ScreenPixels, ScreenPixels);
            _bound.Gives(_tree, button, command, stock.Give);
        }

        /// <summary>How many clicks gave the bound command.</summary>
        internal int Clicks { get; private set; }

        internal TakenInput ReportThePointer(InputState input)
        {
            var clicked = _tree.ReportPointer(
                new PointerFrame((int)input.MouseX, (int)input.MouseY)
                {
                    WentDown = input.WasMouseButtonPressed(MouseButton.Left),
                    WentUp = input.WasMouseButtonReleased(MouseButton.Left),
                    IsDown = input.IsMouseButtonHeld(MouseButton.Left),
                },
                WidgetLooks.Neutral);
            if (_bound.Clicked(_tree, clicked))
            {
                Clicks++;
            }

            return new TakenInput { PointerIsTaken = _tree.PointerIsTaken };
        }
    }
}
