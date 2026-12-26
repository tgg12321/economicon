// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Tests;
using NUnit.Framework;

namespace Economicon.Moments.Tests;

/// <summary>
/// What the picture of a moment holds, read out of the PNG the report wrote: the frame the window last
/// showed before the box appeared, and never the box itself (goal.md, "Capture the selected current window
/// picture before the note interface obscures it").
/// </summary>
/// <remarks>
/// Not run beside another fixture: these tests open a game host, draw into it and inject input, and one
/// process holds one SDL app, whose event queue every host in it reads.
/// </remarks>
[NonParallelizable]
public class NoteInThePictureTests
{
    // Big enough for the whole box to stand in the window, so a picture taken while it was up holds it.
    private const int WindowWideEnoughForTheBox = 640;

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-moment-picture-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    /// <summary>
    /// The picture of the moment is the frame the window last showed when the key was pressed, which the box
    /// was not in: it holds the one colour the game drew and nothing of the box, while the picture of a
    /// moment reported while the box was already up does hold it. Without the second half the first would
    /// pass on a box that never drew a pixel at all.
    /// </summary>
    [Test]
    public void Picture_OfAFrameWhoseBoxWasOpen_HoldsTheSceneAndNotTheBox()
    {
        using var game = new GameThatReportsAMoment(
            _reports, windowSize: WindowWideEnoughForTheBox, drawTheBox: true);

        var withoutTheBox = ReportAMoment(game);
        var withTheBox = ReportAMoment(game);

        Assert.Multiple(() =>
        {
            Assert.That(
                ColoursIn(withoutTheBox),
                Is.EqualTo(1),
                "the frame the box had not been drawn into yet holds the scene alone");
            Assert.That(
                ColoursIn(withTheBox),
                Is.GreaterThan(1),
                "the frame the box was drawn into holds it, so the first picture is no empty window");
        });
    }

    // How many distinct colours the picture holds. The game here draws one flat colour, so one colour is a
    // picture of the game alone and more than one is a picture with the box standing in it.
    private static int ColoursIn(byte[] png)
    {
        var picture = PngFile.Read(png);
        var colours = new HashSet<uint>();
        for (var at = 0; at + picture.Channels <= picture.Pixels.Length; at += picture.Channels)
        {
            colours.Add(BitConverter.ToUInt32(
            [
                picture.Pixels[at],
                picture.Pixels[at + 1],
                picture.Pixels[at + 2],
                picture.Channels > 3 ? picture.Pixels[at + 3] : byte.MaxValue,
            ]));
        }

        return colours.Count;
    }

    // One whole report, from the press to the published bundle, and the bytes of the picture it wrote.
    private static byte[] ReportAMoment(GameThatReportsAMoment game)
    {
        game.Press(game.TheReportKey);
        var folder = game.Reporting.Collecting!.Report.Folder;

        // Frames with the box up, so its glyphs reach the GPU and the window shows it before the next press
        // takes its picture.
        game.Frames(16);
        game.Type("the mill stalled");
        game.ClickTheBoxsControl(NoteBox.Submit);
        game.FramesUntilTheReportEnds();
        var picture = Path.Combine(folder, "picture.png");
        Assert.That(
            SpinWait.SpinUntil(() => File.Exists(picture), 5_000), Is.True, "the picture was written");
        return File.ReadAllBytes(picture);
    }
}
