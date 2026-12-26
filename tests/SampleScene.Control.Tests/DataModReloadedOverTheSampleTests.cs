// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Cli.Tests;
using Economicon.Quality.Tests;
using NUnit.Framework;
using SampleScene.Presentation;
using SampleScene.Run;

namespace SampleScene.Control.Tests;

/// <summary>
/// A data mod edited while the sample runs. The mod carries no code and patches one widget of the screen the
/// run is showing - the engine's own development tools - and these cases save its layout file into the pack
/// folder of a running sample and read what the tools' screen says afterwards, as an agent reads it: over the
/// control API, with no window looked at (work/m5-mod-dev-mode/goal.md, <i>Done when</i>, "A data mod's
/// layout edited live"). A mistake saved into the same file names that mod's own pack, file and line and
/// leaves what is on screen where it is, and saving the file fixed clears the message.
/// </summary>
/// <remarks>
/// Not parallel: a run owns a real device, and SDL's state is process-wide. Slow: each case copies the
/// sample's content, loads it, makes that device and draws the scene and the tools ready, then waits for the
/// watcher's quiet window and a read of the packs.
/// </remarks>
[TestFixture]
[NonParallelizable]
[Category("Slow")]
public sealed class DataModReloadedOverTheSampleTests
{
    /// <summary>Room for the tools' own panel, which is 900 by 760 logical pixels, and the scene behind it.</summary>
    private const int Width = 1024;
    private const int Height = 768;

    /// <summary>The tick the run is held at: enough for the scene to have published its figures.</summary>
    private const long Tick = 5;

    /// <summary>The widget of the tools' console this mod patches the text of.</summary>
    private const string TheHeading = "economicon.devtools:console-heading";

    /// <summary>And the widget a refused read of the packs leaves its pack, file and line in.</summary>
    private const string TheFaultStrip = "economicon.devtools:reload-fault";

    /// <summary>The file of the mod a modder edits, under its own pack folder.</summary>
    private const string TheLayoutFile = "defs/tools.json";

    /// <summary>What the heading says as the mod ships, which is what the run starts on.</summary>
    private const string WhatTheModShips = "Console, from the sample's mod";

    /// <summary>What a save over that file says instead.</summary>
    private const string WhatASaveSays = "Console, saved while the sample ran";

    /// <summary>
    /// Far longer than a save takes to reach the screen, and only ever waited out when it never does: the
    /// watcher's quiet window is a quarter of a second and the read a handful of frames. The one-second
    /// budget this is held to is measured on the owner's own PC with every other timing of this goal
    /// (goal.md, <i>Performance</i>); what a case here prints is this machine's own number.
    /// </summary>
    private static readonly TimeSpan GiveUpAfter = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    private string _folder = null!;
    private string _content = null!;

    [SetUp]
    public void CopyTheContentThisRunEdits()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sample-reload-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);

        // A copy of its own, because these cases save over a pack file: a run of the suite must leave the
        // content beside the binaries exactly as the build put it there.
        _content = Path.Combine(_folder, "samples");
        CopyFolder(SampleSceneRun.BesideTheProgram, _content);
    }

    [TearDown]
    public void RemoveTheCopy()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void SavedLayoutOfADataMod_WhileTheSampleRuns_ShowsOnTheScreenItPatches()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick, modded: true, _content);
        using var client = ControlCaller.ConnectTo(_folder);
        Assert.That(
            TextOf(client, TheHeading),
            Is.EqualTo(WhatTheModShips),
            "the run starts on what the mod's own layout file says");

        var saved = Stopwatch.StartNew();
        Save(TheLayoutFile, ThePatchSaying(WhatASaveSays));
        var shown = SpinWait.SpinUntil(
            () => string.Equals(TextOf(client, TheHeading), WhatASaveSays, StringComparison.Ordinal),
            GiveUpAfter);
        var took = saved.ElapsedMilliseconds;

        // Read before the run is stopped: every reading of a screen is answered by a frame of that run.
        var fault = TextOf(client, TheFaultStrip);
        _ = client.Call("host:stop");

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.True, $"the saved layout never reached the screen within {GiveUpAfter}");
            Assert.That(fault, Is.Empty, "and the read it came in was refused nothing");
            TestContext.Out.WriteLine(
                FormattableString.Invariant($"the saved layout reached the running screen in {took} ms"));
        });
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    [Test]
    public void SavedMistakeInADataMod_WhileTheSampleRuns_NamesThatModsOwnPackFileAndLine()
    {
        using var run = ControlledRun.StartWithTheToolsOpen(_folder, Width, Height, Tick, modded: true, _content);
        using var client = ControlCaller.ConnectTo(_folder);

        Save(TheLayoutFile, ThePatchSaying("7", quoted: false));
        var reported = SpinWait.SpinUntil(() => TextOf(client, TheFaultStrip).Length > 0, GiveUpAfter);
        var fault = TextOf(client, TheFaultStrip);
        var heading = TextOf(client, TheHeading);

        // Saved again, as a modder saves the file once the message says what is wrong with it.
        Save(TheLayoutFile, ThePatchSaying(WhatASaveSays));
        var cleared = SpinWait.SpinUntil(() => TextOf(client, TheFaultStrip).Length == 0, GiveUpAfter);
        var fixedHeading = TextOf(client, TheHeading);
        _ = client.Call("host:stop");

        Assert.Multiple(() =>
        {
            Assert.That(reported, Is.True, $"the saved mistake was never reported within {GiveUpAfter}");
            Assert.That(
                fault,
                Does.StartWith($"{SamplePacks.ToolsModId}/{TheLayoutFile}:"),
                "the mistake is named in the mod's own pack and file, not in the pack it patches");
            Assert.That(fault, Does.Contain("wrong-field-type"), "and says what is wrong with it");
            Assert.That(
                heading, Is.EqualTo(WhatTheModShips), "while the screen goes on showing the content in use");
            Assert.That(cleared, Is.True, "the file saved again clears the message");
            Assert.That(fixedHeading, Is.EqualTo(WhatASaveSays), "and that save is on screen");
        });
        Assert.That(run.FinishesWell(), Is.EqualTo(ExitCode.Ok));
    }

    // The mod's whole layout file, as an editor saves it: one patch of the tools' console heading.
    private static string ThePatchSaying(string text, bool quoted = true)
    {
        var said = quoted ? $"\"{text}\"" : text;
        return $$"""
        [
          {
            "type": "engine:widget",
            "id": "{{TheHeading}}",
            "patch": { "text": {{said}} }
          }
        ]
        """;
    }

    // What one widget of the tools' screen says, read over the control API out of the widget tree the frame
    // the request was served at had laid out.
    private static string TextOf(Economicon.Cli.ControlClient client, string widget)
    {
        using var answer = JsonDocument.Parse(client.Call("ui:tree"));
        foreach (var each in answer.RootElement.GetProperty("result").GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(each.GetProperty("id").GetString(), widget, StringComparison.Ordinal))
            {
                return each.GetProperty("text").GetString() ?? string.Empty;
            }
        }

        Assert.Fail($"The tools' screen holds no widget '{widget}'.");
        return string.Empty;
    }

    private void Save(string file, string content) =>
        File.WriteAllText(
            Path.Combine(SamplePacks.ToolsModIn(_content), file.Replace('/', Path.DirectorySeparatorChar)),
            content);

    // The whole content folder, as a copy a case may save into. The sample's packs hold a font, pictures and
    // sounds beside their def files, and a run reads them all.
    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.EnumerateDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
