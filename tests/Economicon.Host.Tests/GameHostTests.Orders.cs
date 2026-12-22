// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;
using TestMod.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private static void Main()
    {
        var smoke = new GameHostTests();
        foreach (var rate in new[] { 0, 10, 20, 40 })
        {
            smoke.MappedOrder(rate, click: false);
            smoke.MappedOrder(rate, click: true);
        }
    }

    [Test]
    public void MappedOrder([Values(0, 10, 20, 40)] int rate, [Values] bool click)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(rate == 0);
        using var host = new GameHost(log, new RendererSettings(2, 42, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var probe = new Probe(entered, release) { HoldFrom = 1 };
        var gate = new Gate { Hold = false };
        using var packs = PackSet.Open([Path.Combine(AppContext.BaseDirectory, "bindings")]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(probe), new RuleValueCatalogue([]), host.Bindings.Load);
        Assert.That(load.Errors, Is.Empty);
        var clock = new Clock();
        var upload = new NamespacedId("test:upload");
        Texture? texture = null;
        host.OpenView(upload, frame => texture ??= frame.Renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 }));
        Assert.That(SpinWait.SpinUntil(() =>
        {
            host.NextFrame(default);
            return texture?.IsReady == true;
        }, 10000), Is.True);
        host.CloseView(upload);
        using var white = texture!;
        var value = new NamespacedId("test:value");
        var id = new NamespacedId("test:effect");
        var floor = new FloorView(3);
        var buffer = new PublicationHandover<long>(3, 1);
        var publication = new Publication<long>(buffer, new Counts());
        probe.Publish = builder =>
        {
            var table = builder.AddTableStore(value, 1, typeof(long));
            var action = builder.AddAction(new ActionDeclaration<byte>(new NamespacedId("test:set"), new SetValue(table))
            {
                Writes = [value],
            });
            builder.AddCommandType(probe.Id, action, static (ref ByteReader reader) => reader.ReadByte("value"));
            builder.AddPublication(new PublicationDeclaration(id, new PublishedColumn(value, 0)) { Reads = [value] });
        };
        Action? afterPump = null;
        probe.Connect = world =>
        {
            floor.Open(host, world);
            host.OpenView(id, buffer, () => world.Subscribe(id, publication), () => world.Unsubscribe(id),
                (frame, lease) =>
                {
                    afterPump?.Invoke();
                    afterPump = null;
                    frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(8, 8));
                    var key = frame.Input.WasKeyPressed(Key.Space);
                    if (key || frame.Input.WasMouseButtonPressed(MouseButton.Left))
                    {
                        Pixel(frame.Renderer, white, 0, key ? (byte)255 : (byte)127);
                        frame.Respond();
                    }

                    if (!lease.Rows.IsEmpty)
                    {
                        Pixel(frame.Renderer, white, 1, (byte)lease.Rows[0]);
                    }
                });
        };
        host.StartSimulation(1, 1, 1, jobs => Build(log, metrics, jobs, gate, probe, new FloorModule()), clock, playerSlot: 1);
        host.Commands.Add(new NamespacedId("testpack.bindings:fire"), probe.Id, writer => writer.WriteByte(61));
        FloorView.MapSelection(host.Commands, probe.Id);
        var interval = rate == 0 ? 50 : 1000 / rate;
        host.QueueSpeed(rate == 0 ? 20 : rate);
        Applied(host, rate == 0 ? 20 : rate, 0);
        clock.Add(interval);
        clock.Settle();
        TheFloorsTexelOnTheGpu(host);
        try
        {
            if (rate == 0)
            {
                host.QueueSpeed(0);
                Applied(host, 0, 1);
            }
            else
            {
                clock.Add(interval);
                Assert.That(entered.Wait(2000), Is.True);
            }

            if (click)
            {
                afterPump = () => host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
                Picture(host, 0, 0, 0);
            }
            else
            {
                host.Injection.PressKey(Key.Space);
            }

            Picture(host, 0, click ? 127 : 255, 0);
            Picture(host, 0, 0, 0);
            Assert.That(host.Tick, Is.EqualTo(1));
            if (rate == 20 && !click)
            {
                host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
                Picture(host, 0, 127, 0, refused: 1);
            }
        }
        finally
        {
            release.Set();
        }

        VerifyOrder(host, probe, gate, clock, rate, click, interval);
        Assert.That(floor.Handover.TryTake(out _), Is.False, "Closed floor still received a publication");
    }

    private static void VerifyOrder(GameHost host, Probe probe, Gate gate, Clock clock, int rate, bool click, int interval)
    {
        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 2000), Is.True, "Missing press receipt");
        var payload = click ? 97 : 61;
        Console.WriteLine($"Rate {rate}, click {click}, target {target}, payload {payload}");
        var reader = new ByteReader(gate.Order);
        Assert.That(reader.ReadByte("kind"), Is.EqualTo(1));
        Assert.That(reader.ReadUInt64("type"), Is.EqualTo(probe.Id.Key));
        Assert.That(reader.ReadInt32("slot"), Is.EqualTo(1));
        Assert.That(reader.ReadInt64("tick"), Is.EqualTo(target));
        Assert.That(gate.Order![^1], Is.EqualTo(payload));
        Assert.That(target, Is.EqualTo(rate == 0 ? 2 : 3));
        if (rate == 0)
        {
            if (click)
            {
                host.Injection.ReleaseMouseButton(MouseButton.Left, 1, 1);
                host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
            }
            else
            {
                host.Injection.ReleaseKey(Key.Space);
                host.Injection.PressKey(Key.Space);
            }

            Picture(host, 0, click ? 127 : 255, 0);
            long second = -1;
            Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out second), 2000), Is.True, "Missing re-press receipt");
            Assert.That(second, Is.EqualTo(target));
            Assert.That(gate.Order![^1], Is.EqualTo(payload));
            Assert.That(host.Tick, Is.EqualTo(1));
            host.QueueSpeed(20);
            Applied(host, 20, 1);
        }
        else
        {
            Picture(host, 1, 0, 0);
        }

        while (host.Tick <= target)
        {
            var tick = host.Tick;
            clock.Add(interval);
            clock.Settle();
            Assert.That(host.Tick, Is.EqualTo(tick + 1));
            Picture(host, tick, 0, tick == target ? payload : 0);
        }

        Assert.That(host.CloseView(FloorModule.WarmthView), Is.True);
        clock.Add(interval);
        clock.Settle();
        Picture(host, target + 1, 0, payload, closed: true);
        Assert.That(host.TryReadTarget(out _), Is.False);
        if (rate == 20 && !click)
        {
            host.Injection.ReleaseMouseButton(MouseButton.Left, 1, 1);
            Picture(host, target + 1, 0, payload, closed: true);
            host.Injection.PressMouseButton(MouseButton.Left, 1, 1);
            Picture(host, target + 1, 127, payload, closed: true);
            Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out _), 2000), Is.True);
        }
    }

    // The mod's floor view makes its own texel in its first draw, and a texture's pixels reach the GPU over
    // the frames after that, so the frames until then skip the floor's sprites (Economicon.Render,
    // IRenderer). Drawn here, before a press is in flight, so the strict frames below see the whole floor.
    private static void TheFloorsTexelOnTheGpu(GameHost host)
    {
        var pixels = new byte[8 * 8 * 4];
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    host.NextFrame(new Rgba(0, 0, 0, 255));
                    host.WaitForFrame();
                    host.ReadPixels(pixels);
                    return pixels[0] != 0;
                },
                10000),
            Is.True,
            "the floor's texel reached the GPU");
    }

    private static void Pixel(IRenderer renderer, Texture white, int x, byte channel) =>
        renderer.DrawSprite(RenderPass.Overlays, white, new Material(TextureFilter.Nearest),
            new Sprite(new Vector2(x, 6), Vector2.One, new TexelRect(0, 0, 1, 1), new Rgba(0, channel, 0, 255)));

    private static void Picture(GameHost host, long tick, int marker, int effect, bool closed = false, int refused = 0)
    {
        var next = host.Report.HostFrame + 1;
        var render = host.NextFrame(new Rgba(0, 0, 0, 255));
        host.WaitForFrame();
        Assert.That(render.SubmittedFrame, Is.EqualTo(next));
        Assert.That(render.CompletedFrame, Is.EqualTo(next));
        Assert.That(host.Report.ResponseLatency.HasValue, Is.EqualTo(marker != 0));
        var pixels = new byte[8 * 8 * 4];
        host.ReadPixels(pixels);
        Assert.That(pixels[6 * 32 + 1], Is.EqualTo(marker));
        Assert.That(pixels[6 * 32 + 5], Is.EqualTo(effect));
        Assert.That(pixels[0], Is.EqualTo(closed ? 0 : FloorModule.WarmthAfter(tick + 1)[0]));
        var json = host.Report.ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.That(root.GetProperty("hostFrame").GetInt64(), Is.EqualTo(next));
        var expected = marker == 0 ? "null" : next.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.That(root.GetProperty("pumpedFrame").GetRawText(), Is.EqualTo(expected));
        Assert.That(root.GetProperty("responseFrame").GetRawText(), Is.EqualTo(expected));
        Assert.That(root.GetProperty("publicationTick").GetInt64(), Is.EqualTo(tick));
        var views = root.GetProperty("publicationTicks");
        Assert.That(views.GetProperty("test:effect").GetInt64(), Is.EqualTo(tick));
        Assert.That(views.TryGetProperty("testmod:floor-warmth", out var floor), Is.EqualTo(!closed));
        if (!closed)
        {
            Assert.That(floor.GetInt64(), Is.EqualTo(tick));
        }

        Assert.That(root.GetProperty("refusedOrders").GetInt32(), Is.EqualTo(refused));

        Console.WriteLine(json);
    }
}
