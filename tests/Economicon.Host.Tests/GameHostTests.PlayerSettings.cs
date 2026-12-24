// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The player's own settings put into force by the host: the scale a view sizes its interface by, the sizes
/// a pointer is read against, and the cost of handing a change over to be written
/// (work/window-settings/plan.json, T4).
/// </summary>
public partial class GameHostTests
{
    // Twice the 6.9 ms frame a game holds at 144 fps: no frame may cost more because a setting was saved
    // (work/window-settings/goal.md, Performance).
    private const double LongestFrameInMilliseconds = 13.9;

    private static readonly Display OneScreen = new("A screen", new WindowPlace(0, 0, 1920, 1080));

    [TestCase(1f, 100)]
    [TestCase(1f, 150)]
    [TestCase(2f, 125)]
    public void OpenView_WithThePlayersInterfaceScaleSet_SeesTheScaleAndTheWindowUnitsThePictureWasDrawnAt(
        float displayScale, int percent)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var renderer = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, renderer, 320, 180, displayScale: displayScale);
        var settings = new PlayerSettings();
        host.UsePlayerSettings(new EngineSettings(settings, [OneScreen]));
        settings.SetWhole(EngineSettings.InterfaceScaleId, percent);
        var seenPercent = 0;
        var seenUnits = (Width: 0, Height: 0);
        var seenPixels = (Width: 0, Height: 0);
        host.OpenView(new NamespacedId("test:scale"), frame =>
        {
            seenPercent = frame.InterfaceScalePercent;
            seenUnits = frame.SizeInWindowUnits;
            seenPixels = frame.SizeInPixels;
        });

        host.NextFrame(default);

        Assert.Multiple(() =>
        {
            Assert.That(seenPercent, Is.EqualTo(percent));
            Assert.That(seenPixels, Is.EqualTo((320, 180)));
            Assert.That(
                seenUnits,
                Is.EqualTo((320 / (int)displayScale, 180 / (int)displayScale)),
                "the units a window on a display of this scale would report");
            Assert.That(
                UiScale.PixelInTheWindow(seenUnits.Width - 0.5f, seenUnits.Width, seenPixels.Width),
                Is.EqualTo(seenPixels.Width - 1),
                "a pointer at the right-hand edge lands on the picture's last column");
            Assert.That(
                UiScale.Of(displayScale, seenPercent).PixelsOf(100),
                Is.EqualTo((int)(100 * displayScale * percent / 100f)),
                "the interface scales by the display's scale and the player's percentage together");
        });
    }

    [Test]
    public void OpenView_WithNoPlayerSettingsAtAll_SeesTheScaleOfAPlayerWhoAskedForNoChange()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var renderer = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, renderer, 16, 8);
        var seenPercent = 0;
        host.OpenView(new NamespacedId("test:scale"), frame => seenPercent = frame.InterfaceScalePercent);

        host.NextFrame(default);

        Assert.That(seenPercent, Is.EqualTo(EngineSettings.InterfaceScaleWhenUnchanged));
    }

    [Test]
    public void NextFrame_WithASettingChangedEveryFrame_HandsEachChangeOverWithoutCostingAFrameItsBudget()
    {
        var folderPath = Path.Combine(
            Path.GetTempPath(), FormattableString.Invariant($"economicon-host-settings-{Guid.NewGuid():N}"));
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var renderer = new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, renderer, 16, 8);
        var settings = new PlayerSettings();
        var engine = new EngineSettings(settings, [OneScreen]);
        try
        {
            using (var file = new SettingsFile(PlayerFolder.At(folderPath), settings))
            {
                host.UsePlayerSettings(engine, file);
                var longest = TimeSpan.Zero;

                // The first frames warm the path up; the rest are judged. Each sets a different value, so
                // every judged frame really has a change to hand over.
                for (var frame = 1; frame <= 120; frame++)
                {
                    settings.SetWhole(
                        EngineSettings.InterfaceScaleId,
                        EngineSettings.SmallestInterfaceScale + (frame % 100));
                    var started = Stopwatch.GetTimestamp();
                    host.NextFrame(default);
                    var took = Stopwatch.GetElapsedTime(started);
                    if (frame > 20)
                    {
                        longest = took > longest ? took : longest;
                    }
                }

                file.WaitForTheSave();
                TestContext.Out.WriteLine(
                    FormattableString.Invariant(
                        $"longest frame {longest.TotalMilliseconds:0.000} ms, {file.SavesWritten} saves written"));
                Assert.Multiple(() =>
                {
                    Assert.That(longest.TotalMilliseconds, Is.LessThan(LongestFrameInMilliseconds));
                    Assert.That(file.SavesWritten, Is.GreaterThan(0), "the frames really did hand changes over");
                    Assert.That(
                        file.ThreadThatWroteTheLastSave,
                        Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                        "no frame wrote the file itself");
                });
            }
        }
        finally
        {
            if (Directory.Exists(folderPath))
            {
                Directory.Delete(folderPath, recursive: true);
            }
        }
    }
}
