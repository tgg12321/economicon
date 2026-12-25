// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// The tools' profiler over a running game: the world's systems under the module that brought each, with
/// what their ticks cost, and the passes of the frame being drawn with what each cost the frame thread. The
/// systems came out of an answer the run wrote at a tick boundary and the passes off the host's own frame
/// report; everything here is driven by widget ID with no graphics
/// (work/m5-inspector-profiler/goal.md, <i>Profiler view</i>).
/// </summary>
/// <remarks>One game host at a time in a process, as every other fixture that opens one here.</remarks>
[NonParallelizable]
public class ProfilerTests
{
    private const string Systems = "economicon.devtools:profiler-systems-button";
    private const string Forward = "economicon.devtools:profiler-forward";
    private const string Back = "economicon.devtools:profiler-back";
    private const string State = "economicon.devtools:profiler-state";
    private const string Page = "economicon.devtools:profiler-page";
    private const string Listing = "economicon.devtools:profiler-systems";
    private const string FramePasses = "economicon.devtools:profiler-frame-passes";
    private const string HitchState = "economicon.devtools:profiler-hitch-state";
    private const string Hitches = "economicon.devtools:profiler-hitches";

    // The passes a frame runs, in the order the engine runs them (Economicon.Render.RenderPass), which is the
    // order the panel lists them in.
    private static readonly string[] PassNamesInOrder = ["shadows", "scene", "overlays", "ui"];

    // No frame is this fast, so every frame of a run armed with it is a hitch, whatever PC it runs on.
    private static readonly TimeSpan NoFrameIsThisFast = TimeSpan.FromTicks(1);

    // No frame is this slow, so a run armed with it captures nothing however busy the PC is.
    private static readonly TimeSpan NoFrameIsThisSlow = TimeSpan.FromHours(1);

    // Frames enough to warm every path the tools' own frame takes, then the frames whose bytes are counted,
    // as the tools' other allocation tests count them (ToolsFrameAllocationTests).
    private const int WarmUpFrames = 40;
    private const int MeasuredFrames = 200;

    [Test]
    public void Profiler_BeforeAnythingIsAsked_SaysSoRatherThanShowingTimesOfNoTick()
    {
        using var game = WorldUnderTheTools.Started();

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(State), Is.EqualTo("Nothing asked yet."));
            Assert.That(game.WhatItShows(Listing), Does.Contain("Nothing"));
        });
    }

    [Test]
    public void Profiler_AskedWhichSystemsTheWorldRuns_ShowsEachUnderTheModuleThatBroughtIt()
    {
        using var game = WorldUnderTheTools.Started();

        game.ClickAndWaitForTheAnswer(Systems);

        var shown = game.WhatItShows(Listing);
        Assert.Multiple(() =>
        {
            // A module's own line carries no leading spaces and its systems are indented under it, so the
            // grouping is what a reader sees and not something the lines have to be matched up by.
            Assert.That(ModuleLinesOf(shown), Is.Not.Empty, shown);
            Assert.That(SystemLinesOf(shown), Is.Not.Empty, shown);
            Assert.That(game.WhatItShows(State), Does.Contain("tick").And.Contain("timed over"));
        });
    }

    // goal.md, Mods: a mod's systems sit under the mod, because a module registers its systems the same way
    // the engine's own parts do and the answer groups by whoever registered them.
    [Test]
    public void Profiler_AskedWhichSystemsTheWorldRuns_ShowsAModsOwnSystemUnderTheMod()
    {
        using var game = WorldUnderTheTools.Started();

        game.ClickAndWaitForTheAnswer(Systems);

        Assert.That(
            TheModuleOfTheSystem(game.WhatItShows(Listing), TestMod.CatalogueModule.System.ToString()),
            Is.EqualTo(TestMod.CatalogueModule.Named));
    }

    [Test]
    public void Profiler_AskedWhichSystemsTheWorldRuns_ShowsEachSystemsPhaseAndItsThreeTickTimes()
    {
        using var game = WorldUnderTheTools.Started();

        game.ClickAndWaitForTheAnswer(Systems);

        // The system, the phase and three times, which is what the pack's own heading says the line holds.
        var parts = SystemLinesOf(game.WhatItShows(Listing))[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Multiple(() =>
        {
            Assert.That(parts, Has.Length.EqualTo(5), game.WhatItShows(Listing));
            Assert.That(parts[1], Is.Not.Empty, "the part of the tick the system runs in");
            Assert.That(
                parts[2..].Select(time => double.Parse(time, System.Globalization.CultureInfo.InvariantCulture)),
                Has.All.GreaterThanOrEqualTo(0),
                "its latest, middle and worst tick in microseconds");
        });
    }

    [Test]
    public void Profiler_PagedForwardAndBack_WalksTheSystemsAndComesBackToTheFirstPage()
    {
        using var game = WorldUnderTheTools.StartedProfiling();
        game.ClickAndWaitForTheAnswer(Systems);
        var first = game.WhatItShows(Listing);

        game.ClickAndWaitForTheAnswer(Forward);
        var second = game.WhatItShows(Listing);
        game.ClickAndWaitForTheAnswer(Back);

        Assert.Multiple(() =>
        {
            Assert.That(second, Is.Not.EqualTo(first), "the page moved on");
            Assert.That(game.WhatItShows(Listing), Is.EqualTo(first), "and back to the one it started at");
            Assert.That(
                game.WhatItShows(Page),
                Does.Contain(game.SystemCount.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                "the page line says how many systems the world runs in all");
        });
    }

    [Test]
    public void Profiler_OnEveryFrame_ShowsEveryPassOfTheFrameBeingDrawnWithWhatItCost()
    {
        using var game = WorldUnderTheTools.Started();

        game.Frames(2);

        var lines = game.WhatItShows(FramePasses).Split('\n');
        Assert.Multiple(() =>
        {
            Assert.That(
                lines.Select(line => line.Split(' ')[0]),
                Is.EqualTo(PassNamesInOrder),
                "every pass of the frame, in the order the frame runs them");
            Assert.That(
                lines.Select(line => double.Parse(
                    line.Split(' ')[1], System.Globalization.CultureInfo.InvariantCulture)),
                Has.All.GreaterThanOrEqualTo(0),
                "each with what recording it cost the frame thread, in milliseconds");
        });
    }

    // visibility.md: what the panel shows, an agent reads off the widget tree by ID with no window, which is
    // how the profiler is driven and checked without a human looking at one.
    [Test]
    public void TheProfilerReadOffTheTree_CarriesTheSystemsTheFramesPassesAndTheHitches()
    {
        using var game = WorldUnderTheTools.Started();
        game.CaptureHitchesOver(NoFrameIsThisFast);
        game.ClickAndWaitForTheAnswer(Systems);

        game.Frames(2);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItLaidOut(Listing).Lines, Is.GreaterThan(1), "the systems, under their modules");
            Assert.That(game.WhatItLaidOut(FramePasses).Lines, Is.EqualTo(PassNamesInOrder.Length));
            Assert.That(
                game.WhatItLaidOut(Hitches).Lines,
                Is.GreaterThan(1),
                "a captured hitch with the zones it was in under it");
            Assert.That(game.WhatItLaidOut(HitchState).Lines, Is.EqualTo(1));
        });
    }

    [Test]
    public void Profiler_WithNoHitchCaptureArmed_SaysSoRatherThanShowingAnEmptyList()
    {
        using var game = WorldUnderTheTools.Started();

        game.Frames(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.WhatItShows(HitchState), Does.Contain("No"));
            Assert.That(game.WhatItShows(Hitches), Is.Not.Empty);
        });
    }

    [Test]
    public void Profiler_AfterFramesOverTheHitchBudget_ListsEachOfThemWithTheZonesItWasIn()
    {
        using var game = WorldUnderTheTools.Started();
        game.CaptureHitchesOver(NoFrameIsThisFast);

        // Three frames for two hitches: the panel reads what the run captured before the frame it is reading
        // for is drawn, so the newest frame's hitch is on show one frame later.
        game.Frames(3);

        var shown = game.WhatItShows(Hitches);
        Assert.Multiple(() =>
        {
            Assert.That(
                HitchLinesOf(shown),
                Has.Length.EqualTo(2),
                $"one line for each frame that went over, and its zones under it: {shown}");
            Assert.That(ZoneLinesOf(shown), Is.Not.Empty, shown);
            Assert.That(shown, Does.Contain("frame:pump"), "the stage of the frame the zone was in");
            Assert.That(game.WhatItShows(HitchState), Does.Contain("2"), "how many frames went over");
        });
    }

    [Test]
    public void Profiler_WithAHitchCaptureArmedAndNoFrameOverIt_AllocatesNothingPerWarmedFrame()
    {
        // Nothing is captured until a frame goes over, so the panel rebuilds nothing and the frame that
        // checks allocates nothing (work/m5-inspector-profiler/goal.md, T8).
        using var game = WorldUnderTheTools.StartedProfiling();
        game.CaptureHitchesOver(NoFrameIsThisSlow);
        game.ClickAndWaitForTheAnswer(Systems);
        game.Frames(WarmUpFrames);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => game.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(game.WhatItShows(HitchState), Does.Contain("0"), "and no frame was a hitch");
        });
    }

    [Test]
    public void Profiler_WithTheSystemsOfTwoHundredOnShow_AllocatesNothingPerWarmedFrame()
    {
        using var game = WorldUnderTheTools.StartedProfiling();
        game.ClickAndWaitForTheAnswer(Systems);
        game.Frames(WarmUpFrames);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => game.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(
                game.SystemCount,
                Is.GreaterThanOrEqualTo(WorldUnderTheTools.SystemsOfTheProfiledWorld),
                "over a world of at least two hundred systems");
            Assert.That(game.WhatItShows(FramePasses), Is.Not.Empty, "and the frame's passes stayed on show");
        });
    }

    // The lines of a hitch, which name the frame and carry no leading spaces; its zones are indented under it.
    private static string[] HitchLinesOf(string shown) =>
        [.. shown.Split('\n').Where(line => line.StartsWith("frame ", StringComparison.Ordinal))];

    private static string[] ZoneLinesOf(string shown) =>
        [.. shown.Split('\n').Where(line => line.StartsWith(' '))];

    // The lines of a module, which carry its ID and no leading spaces.
    private static string[] ModuleLinesOf(string shown) =>
        [.. shown.Split('\n').Where(line => !line.StartsWith(' '))];

    // The lines of a system, which are the indented ones under the module that brought it, with the
    // indent taken off.
    private static string[] SystemLinesOf(string shown) =>
        [.. shown.Split('\n').Where(line => line.StartsWith(' ')).Select(line => line.Trim())];

    // Which module the listing shows a system under: the last module line above that system's own line.
    private static string TheModuleOfTheSystem(string shown, string system)
    {
        var module = string.Empty;
        foreach (var line in shown.Split('\n'))
        {
            if (!line.StartsWith(' '))
            {
                module = line;
            }
            else if (line.Trim().StartsWith(system, StringComparison.Ordinal))
            {
                return module;
            }
        }

        return string.Empty;
    }
}
