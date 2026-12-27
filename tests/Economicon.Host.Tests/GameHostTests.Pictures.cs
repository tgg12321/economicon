// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    private static readonly NamespacedId Panel = new("test:panel");
    private static readonly NamespacedId Mark = new("test:mark");
    private static readonly Rgba Window = new(10, 20, 30, 255);
    private static readonly Rgba Backdrop = new(60, 70, 80, 255);
    private static readonly Rgba Red = new(255, 0, 0, 255);

    // Long enough that no load makes a capture late, short enough that a capture that will never finish fails
    // the test instead of hanging the gate.
    private static readonly TimeSpan ACaptureThatHasStopped = TimeSpan.FromSeconds(30);

    private string _pictures = null!;

    [SetUp]
    public void MakeAPictureFolder()
    {
        _pictures = Path.Combine(Path.GetTempPath(), "econ-host-pictures-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_pictures);
    }

    [TearDown]
    public void RemoveThePictureFolder()
    {
        if (Directory.Exists(_pictures))
        {
            Directory.Delete(_pictures, recursive: true);
        }
    }

    // The picture must hold the one view asked for, at the pixel size asked for and drawn for that size, from
    // the publication the view had already read: a capture of the window's own size, or one that let the
    // other open view draw, would pass for it otherwise.
    [Test]
    public void TryCaptureView_DrawsThatViewAloneAtTheSizeAsked()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        using var white = WhiteTexture(host);
        var publication = new PublicationHandover<long>(3, 1);
        var panelDraws = 0;
        var markDraws = 0;
        var unsubscribed = false;
        host.OpenView(Panel, publication, () => { }, () => unsubscribed = true, (frame, lease) =>
        {
            panelDraws++;
            FillHalf(frame, white, ColourOfTick(lease.Tick));
        });
        host.OpenView(Mark, frame =>
        {
            markDraws++;
            Fill(frame, white, Red);
        });
        publication.RowsToFill()[0] = 1;
        publication.Publish(7, 1);
        var shown = host.NextFrame(Window).SubmittedFrame;

        var file = Path.Combine(_pictures, "panel.png");
        using var tellingItsCaller = new ManualResetEventSlim();
        using var letItFinish = new ManualResetEventSlim();
        var taken = default(CapturedFrame);
        var started = host.TryCaptureView(
            Panel, 6, 3, Backdrop, file,
            picture =>
            {
                taken = picture;
                tellingItsCaller.Set();
                letItFinish.Wait(ACaptureThatHasStopped);
            },
            out var frame, out var shownTick);

        // A capture tells its caller while it still holds its slot, so a capture held inside that call is one
        // certainly still in flight: left to itself, a picture of eighteen pixels is written and done before
        // the next statement here runs, and then the second capture is served instead of refused and the view
        // draws for it (progress.md, T18). The host says when the files are there; the clock would say when
        // this PC got round to them.
        var told = tellingItsCaller.Wait(ACaptureThatHasStopped);
        var second = host.TryCaptureView(Panel, 6, 3, Backdrop, file, _ => { }, out _, out _);
        letItFinish.Set();
        host.WaitForEveryPicture();
        var picture = new PngDecoder().Read(File.ReadAllBytes(file), file);
        host.NextFrame(Window);
        Assert.Multiple(() =>
        {
            Assert.That(started, Is.True);
            Assert.That(told, Is.True, "the capture told its caller");
            Assert.That(second, Is.False, "a second capture while the first is in flight");
            Assert.That(taken.Failure, Is.Null);
            Assert.That(shownTick, Is.EqualTo(7));
            Assert.That(frame, Is.EqualTo(shown + 1), "the frame the picture holds");
            Assert.That((picture.Width, picture.Height), Is.EqualTo((6, 3)));
            Assert.That(At(picture, 0, 0), Is.EqualTo(ColourOfTick(7)));
            Assert.That(At(picture, 2, 2), Is.EqualTo(ColourOfTick(7)), "the view drew for the size asked");
            Assert.That(At(picture, 3, 0), Is.EqualTo(Backdrop));
            Assert.That(At(picture, 5, 2), Is.EqualTo(Backdrop));
            Assert.That(panelDraws, Is.EqualTo(3), "the panel drew the capture and both frames");
            Assert.That(markDraws, Is.EqualTo(2), "the other view drew only the frames");
            Assert.That(unsubscribed, Is.False, "the publication stayed subscribed");
        });
    }

    [Test]
    public void TryCaptureView_WithAnIdNoViewHas_ThrowsNamingTheViewAndTheOpenOnes()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(Panel, _ => { });

        var refused = Assert.Throws<ArgumentException>(() => host.TryCaptureView(
            Mark, 4, 4, Backdrop, Path.Combine(_pictures, "missing.png"), _ => { }, out _, out _));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("test:mark"));
            Assert.That(refused.Message, Does.Contain("test:panel"));
            Assert.That(Directory.GetFiles(_pictures), Is.Empty);
        });
    }

    [Test]
    public void TryCaptureView_WithNoViewOpenAtAll_ThrowsSayingSoRatherThanNamingAnEmptyList()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);

        var refused = Assert.Throws<ArgumentException>(() => host.TryCaptureView(
            Mark, 4, 4, Backdrop, Path.Combine(_pictures, "missing.png"), _ => { }, out _, out _));

        Assert.That(refused!.Message, Does.Contain("no view is open"));
    }

    // The renderer's own limit answers before a target or a transfer buffer of that size is asked for, so a
    // client naming a huge or empty picture is told rather than allocating one.
    [TestCase(0, 4)]
    [TestCase(4, 0)]
    [TestCase(-1, 4)]
    [TestCase(4, 9000)]
    public void TryCaptureView_WithASizeTheRendererRefuses_ThrowsAndWritesNothing(int width, int height)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.OpenView(Panel, _ => { });

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => host.TryCaptureView(
            Panel, width, height, Backdrop, Path.Combine(_pictures, "refused.png"), _ => { }, out _, out _));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.Message, Does.Contain("4096"));
            Assert.That(Directory.GetFiles(_pictures), Is.Empty);
        });
    }

    // A view capture submits a frame of its own, and the renderer keeps one report, so the host remembers
    // which frame its window last showed rather than reading the report that the capture has overwritten.
    [Test]
    public void TryCaptureFrame_AfterAViewWasCaptured_StillNamesTheFrameTheWindowShowed()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        using var white = WhiteTexture(host);
        host.OpenView(Panel, frame => Fill(frame, white, Red));
        var shown = host.NextFrame(Window).SubmittedFrame;
        host.TryCaptureView(
            Panel, 4, 4, Backdrop, Path.Combine(_pictures, "view.png"), _ => { }, out var captured, out _);

        // Not the capture's own word: it tells its caller while it still holds its slot, so a frame captured
        // on that word is refused for a capture in flight. The host says when its pictures are done with
        // (progress.md, T18).
        host.WaitForEveryPicture();

        var taken = host.TryCaptureFrame(Path.Combine(_pictures, "frame.png"), _ => { }, out var frame);

        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.True);
            Assert.That(captured, Is.EqualTo(shown + 1), "the view capture's own frame");
            Assert.That(frame, Is.EqualTo(shown), "the frame the window showed");
        });
    }

    // A view that makes its texture in its own first draw - as a view opened behind a serve does, since no
    // frame runs before the first request - paints nothing into that first picture: the pixels are still on
    // their way to the GPU, so the sprite is skipped and the picture is the clear colour. Whoever asked for it
    // can only know to ask again if the capture says what it could not draw; without this a served world
    // would answer with a black picture and call it a success.
    [Test]
    public void TryCaptureView_OfAViewStillCarryingItsTextureToTheGpu_SaysWhatThePictureSkipped()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        Texture? white = null;
        host.OpenView(Panel, frame =>
        {
            white ??= frame.Renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            Fill(frame, white, Red);
        });
        var file = Path.Combine(_pictures, "pending.png");
        host.TryCaptureView(Panel, 4, 4, Backdrop, file, _ => { }, out _, out _);
        host.WaitForEveryPicture();
        var skippedAtFirst = host.SpritesTheLastViewPictureSkipped;

        var skippedInTheEnd = PictureUntilNothingIsSkipped(host, file);

        var picture = new PngDecoder().Read(File.ReadAllBytes(file), file);
        Assert.Multiple(() =>
        {
            Assert.That(skippedAtFirst, Is.EqualTo(1), "the sprite the first picture could not draw");
            Assert.That(skippedInTheEnd, Is.Zero, "what the picture asked for again skipped");
            Assert.That(At(picture, 0, 0), Is.EqualTo(Red), "the pixel that picture painted");
        });
        white!.Dispose();
    }

    // What a caller does with a view whose texture is still on its way: ask for the picture again until it
    // skipped nothing, as a served world does (Economicon.Cli, ServedWorld.Pictures.cs). How many pictures
    // that takes is the upload thread's and the GPU's to decide - a busy PC takes more than one - so the
    // count is bounded rather than fixed, and the skip count it ends on is what the test judges.
    private static int PictureUntilNothingIsSkipped(GameHost host, string file)
    {
        for (var taken = 0; taken < 8 && host.SpritesTheLastViewPictureSkipped > 0; taken++)
        {
            host.TryCaptureView(Panel, 4, 4, Backdrop, file, _ => { }, out _, out _);
            host.WaitForEveryPicture();
        }

        return host.SpritesTheLastViewPictureSkipped;
    }

    // A host with no frames of its own - a served world's, which draws only when a client asks for a picture -
    // has nothing to carry a capture along, so whoever asked for the picture must be able to wait for the file
    // itself. Without this, an answer naming the file would name one not written yet, or not there at all.
    [Test]
    public void WaitForEveryPicture_AfterCapturingAView_ReturnsOnlyOnceTheFileIsWritten()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        using var white = WhiteTexture(host);
        host.OpenView(Panel, frame => Fill(frame, white, Red));
        var file = Path.Combine(_pictures, "waited.png");
        host.TryCaptureView(Panel, 4, 4, Backdrop, file, _ => { }, out _, out _);

        host.WaitForEveryPicture();

        var picture = new PngDecoder().Read(File.ReadAllBytes(file), file);
        Assert.Multiple(() =>
        {
            Assert.That((picture.Width, picture.Height), Is.EqualTo((4, 4)));
            Assert.That(At(picture, 0, 0), Is.EqualTo(Red));
        });
    }

    // A colour no other tick gives, so a picture drawn from the wrong publication cannot pass for the right one.
    private static Rgba ColourOfTick(long tick) => new(0, (byte)(100 + tick), 0, 255);

    private static Rgba At(PngImage picture, int x, int y)
    {
        var pixels = picture.Pixels.Span;
        var at = ((y * picture.Width) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }

    // The other open view draws in its own pass: a pass takes one camera a frame, however many views draw.
    private static void Fill(ViewFrame frame, Texture white, Rgba colour) =>
        Paint(frame, white, colour, frame.SizeInPixels.Width, RenderPass.Scene);

    // Half the picture the view is drawing into, whatever size that is: a view that laid out for the window
    // instead would colour four of the capture's six columns, not three.
    private static void FillHalf(ViewFrame frame, Texture white, Rgba colour) =>
        Paint(frame, white, colour, frame.SizeInPixels.Width / 2, RenderPass.Overlays);

    private static void Paint(ViewFrame frame, Texture white, Rgba colour, int columns, RenderPass pass)
    {
        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(pass, OrthographicCamera.OverPixels(width, height));
        frame.Renderer.DrawSprite(pass, white, new Material(TextureFilter.Nearest),
            new Sprite(Vector2.Zero, new Vector2(columns, height), new TexelRect(0, 0, 1, 1), colour));
    }

    // What a capture of the host's own frame needs is made once a run: the thread that waits the GPU copy,
    // reads the pixels and writes the file, and the download buffer a whole window of pixels comes back
    // through. Both fall in the frame the first picture is asked for unless something makes them earlier,
    // which is a hitch in the frame a player pressed a key in (work/moment-report-frame/goal.md).
    [Test]
    public void PrepareOnePieceOfACapture_BeforeAnyPictureIsAskedFor_LeavesTheFirstCaptureNothingToMake()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.NextFrame(Window);
        var nothingMadeYet = host.PiecesOfACaptureMade;

        var theThread = host.PrepareOnePieceOfACapture();
        var theBuffer = host.PrepareOnePieceOfACapture();
        var nothingLeft = host.PrepareOnePieceOfACapture();
        var prepared = host.PiecesOfACaptureMade;

        var taken = host.TryCaptureFrame(Path.Combine(_pictures, "prepared.png"), _ => { }, out _);
        host.WaitForEveryPicture();

        Assert.Multiple(() =>
        {
            Assert.That(nothingMadeYet, Is.Zero, "a host nobody has asked for a picture makes nothing");
            Assert.That(theThread, Is.True, "the capture thread was a piece to make");
            Assert.That(theBuffer, Is.True, "the download buffer was the next");
            Assert.That(nothingLeft, Is.False, "and nothing was left after them");
            Assert.That(prepared, Is.EqualTo(2), "the pieces the preparation made");
            Assert.That(taken, Is.True, "the capture was taken");
            Assert.That(host.PiecesOfACaptureMade, Is.EqualTo(prepared), "the capture's own frame made none");
        });
    }

    // The window is told once that text is being typed, and the first telling is what loads whatever the
    // system puts behind typing - on Windows, the input method. A game whose first telling falls in the frame
    // a player opened a text box in pays that there, which is the hitch this prepares against
    // (work/moment-report-frame/goal.md). A host with no window on screen has nothing to tell and still
    // counts the piece, so whoever prepares a piece a frame counts the same either way.
    [Test]
    public void PrepareTheSystemsTextInput_BeforeAnyTextIsTyped_MakesItsOnePieceOnce()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        var nothingMadeYet = host.PiecesOfTheSystemsTextInputMade;

        var theTelling = host.PrepareTheSystemsTextInput();
        var nothingLeft = host.PrepareTheSystemsTextInput();

        Assert.Multiple(() =>
        {
            Assert.That(nothingMadeYet, Is.Zero, "a host nobody has typed in has told nothing");
            Assert.That(theTelling, Is.True, "the telling was a piece to make");
            Assert.That(nothingLeft, Is.False, "and nothing was left after it");
            Assert.That(host.PiecesOfTheSystemsTextInputMade, Is.EqualTo(1), "the piece it made");
        });
    }

    // The counterpart: with nothing prepared, the frame that asks for the picture makes both pieces itself.
    // This is what the count is for - a frame that raises it did work that happens once a run - and a
    // preparation taken out shows up here as the press frame making its capture again.
    [Test]
    public void TryCaptureFrame_WithNothingPrepared_MakesWhatTheCaptureNeedsInThatFrame()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
        host.NextFrame(Window);

        var taken = host.TryCaptureFrame(Path.Combine(_pictures, "unprepared.png"), _ => { }, out _);
        host.WaitForEveryPicture();

        Assert.Multiple(() =>
        {
            Assert.That(taken, Is.True, "the capture was taken");
            Assert.That(host.PiecesOfACaptureMade, Is.EqualTo(2), "the thread and the download buffer");
        });
    }

    // A texture is uploaded over frames, so the one the views paint with is ready before anything is captured.
    private static Texture WhiteTexture(GameHost host)
    {
        Texture? texture = null;
        var upload = new NamespacedId("test:upload");
        host.OpenView(upload, frame => texture ??= frame.Renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 }));
        Assert.That(SpinWait.SpinUntil(() =>
        {
            host.NextFrame(default);
            return texture?.IsReady == true;
        }, 60_000), Is.True);
        host.CloseView(upload);
        return texture!;
    }
}
