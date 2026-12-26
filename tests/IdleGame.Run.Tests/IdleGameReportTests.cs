// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using IdleGame.Presentation;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// The one thing a run writes, and the lines the program writes beside it. An agent reads the report instead
/// of looking at a window, so every field a run reports has to arrive in the JSON, and the host's own report
/// has to arrive whole rather than reshaped.
/// </summary>
public class IdleGameReportTests
{
    /// <summary>
    /// The sentence a run gives about a mod it would not load, as the load writes one: where the fault is
    /// and what was wrong with it (IdleGameRun.Report).
    /// </summary>
    private const string ARefusal =
        "mods/ASalvageMod/pack.json:5:60: pack 'salvage' needs pack 'nothing.installed', which is not loaded";

    private static IdleGameReport AReport(int frames = 8, long requested = 4, long tick = 12) =>
        new("/content/IdleGame/pack", ["idle"], Seed: 1, Width: 640, Height: 360, Visible: false, frames,
            requested, tick, GpuBackend: "vulkan", Host: """{"hostFrame":8}""", TheWorkshopsDrawn,
            TheReadingsShown, TheScreenShown, TheSavesShown, TheTimeAwayShown);

    /// <summary>A frame that drew three workshops, each on its own patch of yard, in one batch of each.</summary>
    private static WorkshopsDrawn TheWorkshopsDrawn =>
        new(WorkshopsView.WorkshopPicture, WorkshopsView.YardMaterial, ShownTick: 11, Workshops: 3,
            Sprites: 3, SpriteDrawCalls: 1, Patches: 3, PatchDrawCalls: 1, Ready: true);

    /// <summary>What the screens showed: a purse, the content there is to show, and a chart of some prices.</summary>
    private static ReadingsShown TheReadingsShown =>
        new(ShownTick: 11, Purse: 250, Goods: 3, Kinds: 3, Upgrades: 3, Bought: 1, ShownGood: 0,
            ShownPrice: 7.5, PricePoints: 11);

    /// <summary>
    /// What the screen showed: which of the packs' screens was on view, the look and language it was drawn
    /// in, the widget the keyboard belongs to, and the widget tree itself, which goes into the report as it
    /// stands.
    /// </summary>
    private static ScreenShown TheScreenShown =>
        new("idle.screens:market", "idle.screens:dusk", Language: "en", Focused: "idle.screens:sell",
            Widgets: 9, GlyphsDrawn: 74, GlyphsPending: 0, Sprites: 96, DrawCalls: 3,
            Tree: """{"frame":8,"total":9}""");

    /// <summary>
    /// What the saving came to: where the slots live, how often the game saves itself, and what two of the
    /// four slots hold - one a save and one nothing.
    /// </summary>
    private static SavesShown TheSavesShown =>
        new("/saves", AutosaveSeconds: 60, Written: 2, Failure: null,
            [
                new SavedSlot(Slot: 0, Tick: 11, new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero), Bytes: 4096, Refused: null),
                new SavedSlot(Slot: 1, Tick: null, WrittenAt: null, Bytes: 0, Refused: null),
            ]);

    /// <summary>
    /// What a run that carried a saved game on made of the time it was away: the slot it came from, how long
    /// the clock said it had been, and a catch-up stopped with ticks still owed.
    /// </summary>
    private static TimeAwayShown TheTimeAwayShown =>
        new(Slot: 1, Refused: null, new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero),
            AwaySeconds: 1800.5, CapSeconds: 3600, TicksMissed: 36_010, TicksRun: 400, TicksLeft: 35_610,
            Slices: 2, Stopped: true);

    [Test]
    public void ToJson_OfARunThatPlayed_CarriesEveryFieldAndTheHostsReportWhole()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var report = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("contentRoot").GetString(), Is.EqualTo("/content/IdleGame/pack"));
            Assert.That(report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.EqualTo(["idle"]).AsCollection);
            Assert.That(report.GetProperty("seed").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("width").GetInt32(), Is.EqualTo(640));
            Assert.That(report.GetProperty("height").GetInt32(), Is.EqualTo(360));
            Assert.That(report.GetProperty("visible").GetBoolean(), Is.False);
            Assert.That(report.GetProperty("frames").GetInt32(), Is.EqualTo(8));
            Assert.That(report.GetProperty("requestedTicks").GetInt64(), Is.EqualTo(4));
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(12));
            Assert.That(report.GetProperty("gpuBackend").GetString(), Is.EqualTo("vulkan"));
            Assert.That(report.GetProperty("played").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("host").GetProperty("hostFrame").GetInt64(), Is.EqualTo(8));
        });
    }

    /// <summary>
    /// What the drawn workshops add to the report: the picture and the material they were drawn with, named
    /// by their IDs, how many of each reached the GPU and in how many draw calls. An agent reads it instead
    /// of opening a window (design principle 7).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatDrewTheWorkshops_NamesThePicturesTheYardAndTheDrawCallsTheyReached()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var drawn = json.RootElement.GetProperty("workshops");
        Assert.Multiple(() =>
        {
            Assert.That(drawn.GetProperty("picture").GetString(), Is.EqualTo("idle:workshop"));
            Assert.That(drawn.GetProperty("yard").GetString(), Is.EqualTo("idle.look:yard"));
            Assert.That(drawn.GetProperty("shownTick").GetInt64(), Is.EqualTo(11));
            Assert.That(drawn.GetProperty("workshops").GetInt32(), Is.EqualTo(3));
            Assert.That(drawn.GetProperty("sprites").GetInt32(), Is.EqualTo(3));
            Assert.That(drawn.GetProperty("spriteDrawCalls").GetInt32(), Is.EqualTo(1));
            Assert.That(drawn.GetProperty("patches").GetInt32(), Is.EqualTo(3));
            Assert.That(drawn.GetProperty("patchDrawCalls").GetInt32(), Is.EqualTo(1));
            Assert.That(drawn.GetProperty("ready").GetBoolean(), Is.True);
        });
    }

    /// <summary>
    /// What the screens add to the report: the tick their numbers came from, the purse, how much content
    /// there is to show, how many upgrades are bought and what the price chart holds. An agent reads the
    /// numbers a player would read without a window being opened (design principle 7).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatShowedTheGame_CarriesThePurseTheContentAndThePriceChart()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var shown = json.RootElement.GetProperty("readings");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("shownTick").GetInt64(), Is.EqualTo(11));
            Assert.That(shown.GetProperty("purse").GetInt64(), Is.EqualTo(250));
            Assert.That(shown.GetProperty("goods").GetInt32(), Is.EqualTo(3));
            Assert.That(shown.GetProperty("kinds").GetInt32(), Is.EqualTo(3));
            Assert.That(shown.GetProperty("upgrades").GetInt32(), Is.EqualTo(3));
            Assert.That(shown.GetProperty("bought").GetInt32(), Is.EqualTo(1));
            Assert.That(shown.GetProperty("shownGood").GetInt32(), Is.Zero);
            Assert.That(shown.GetProperty("shownPrice").GetDouble(), Is.EqualTo(7.5));
            Assert.That(shown.GetProperty("pricePoints").GetInt32(), Is.EqualTo(11));
        });
    }

    /// <summary>
    /// What the screen adds to the report: the screen on view by its ID, the look and the language it was
    /// drawn in, what its text cost the GPU, and the widget tree written through whole, so an agent reads
    /// the screen a player would see and aims a click by ID without a window (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void ToJson_OfARunShowingAScreen_NamesItAndCarriesItsWidgetTreeWhole()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var shown = json.RootElement.GetProperty("screen");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("screen").GetString(), Is.EqualTo("idle.screens:market"));
            Assert.That(shown.GetProperty("look").GetString(), Is.EqualTo("idle.screens:dusk"));
            Assert.That(shown.GetProperty("language").GetString(), Is.EqualTo("en"));
            Assert.That(shown.GetProperty("focused").GetString(), Is.EqualTo("idle.screens:sell"));
            Assert.That(shown.GetProperty("widgets").GetInt32(), Is.EqualTo(9));
            Assert.That(shown.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(74));
            Assert.That(shown.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(shown.GetProperty("sprites").GetInt32(), Is.EqualTo(96));
            Assert.That(shown.GetProperty("drawCalls").GetInt32(), Is.EqualTo(3));
            Assert.That(shown.GetProperty("tree").GetProperty("total").GetInt32(), Is.EqualTo(9));
        });
    }

    // A run that has shown no screen yet has no tree to write, and null is what a reader is given rather
    // than an empty object it would have to tell from a screen of no widgets.
    [Test]
    public void ToJson_OfARunThatHasLaidOutNoScreen_WritesTheTreeAsNull()
    {
        var report = AReport() with { Screen = TheScreenShown with { Tree = null } };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(
            json.RootElement.GetProperty("screen").GetProperty("tree").ValueKind,
            Is.EqualTo(JsonValueKind.Null));
    }

    // A run whose world published nothing showed no numbers either, so the tick they came from is null.
    [Test]
    public void ToJson_OfARunThatShowedNoTickYet_WritesTheShownTickOfTheReadingsAsNull()
    {
        var report = AReport() with { Readings = TheReadingsShown with { ShownTick = null } };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(
            json.RootElement.GetProperty("readings").GetProperty("shownTick").ValueKind,
            Is.EqualTo(JsonValueKind.Null));
    }

    // A run whose world has published nothing drew no workshops, and null is what a reader has to be given
    // rather than a tick it would have to tell from a real one.
    [Test]
    public void ToJson_OfARunThatDrewNoTickYet_WritesTheShownTickAsNull()
    {
        var report = AReport() with { Workshops = TheWorkshopsDrawn with { ShownTick = null } };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(
            json.RootElement.GetProperty("workshops").GetProperty("shownTick").ValueKind,
            Is.EqualTo(JsonValueKind.Null));
    }

    // A run without a renderer reports no backend, and null is what a reader has to be given rather than
    // a missing property it would have to tell from a backend named the empty string.
    [Test]
    public void ToJson_OfARunWithoutARenderer_WritesTheBackendAsNull()
    {
        var report = AReport() with { GpuBackend = null };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(json.RootElement.GetProperty("gpuBackend").ValueKind, Is.EqualTo(JsonValueKind.Null));
    }

    // Both halves of played, so a run that drew frames over a world that fell short of the ticks it was
    // asked for, or ticked a world it never drew, is not reported as a game that was played.
    [TestCase(0, 4, 12, false)]
    [TestCase(8, 4, 3, false)]
    [TestCase(1, 1, 1, true)]
    public void Played_OfARun_IsTrueOnlyWhenItDrewAFrameAndReachedTheTicksAskedFor(
        int frames, long requested, long tick, bool played)
    {
        var report = AReport(frames, requested, tick);

        Assert.That(report.Played, Is.EqualTo(played));
    }

    /// <summary>
    /// What the saving adds to the report: where the slots live, how often the game saves itself, how many
    /// saves were written, and the tick and the time of every slot. An agent reads which slot holds what
    /// without loading any of them (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatSaved_NamesTheFolderTheIntervalAndWhatEverySlotHolds()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var saves = json.RootElement.GetProperty("saves");
        var slots = saves.GetProperty("slots").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(saves.GetProperty("folder").GetString(), Is.EqualTo("/saves"));
            Assert.That(saves.GetProperty("autosaveSeconds").GetInt32(), Is.EqualTo(60));
            Assert.That(saves.GetProperty("written").GetInt64(), Is.EqualTo(2));
            Assert.That(saves.GetProperty("failure").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(slots, Has.Length.EqualTo(2));
            Assert.That(slots[0].GetProperty("slot").GetInt32(), Is.Zero);
            Assert.That(slots[0].GetProperty("tick").GetInt64(), Is.EqualTo(11));
            Assert.That(
                slots[0].GetProperty("writtenAt").GetDateTime(),
                Is.EqualTo(new DateTime(2026, 12, 24, 9, 30, 0, DateTimeKind.Utc)));
            Assert.That(slots[0].GetProperty("bytes").GetInt64(), Is.EqualTo(4096));
            Assert.That(slots[1].GetProperty("tick").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(slots[1].GetProperty("writtenAt").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// What the time away adds to the report: the slot the game was carried on from, when it was written,
    /// how long the clock said it had been away, the cap, and the ticks it missed, ran and has left. An
    /// agent reads how far a catch-up got without a window being opened (design principle 7).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatCarriedASavedGameOn_CarriesTheTicksMissedRunAndLeft()
    {
        using var json = JsonDocument.Parse(AReport().ToJson());

        var away = json.RootElement.GetProperty("timeAway");
        Assert.Multiple(() =>
        {
            Assert.That(away.GetProperty("slot").GetInt32(), Is.EqualTo(1));
            Assert.That(away.GetProperty("refused").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(away.GetProperty("savedAt").GetDateTimeOffset(),
                Is.EqualTo(new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero)));
            Assert.That(away.GetProperty("awaySeconds").GetDouble(), Is.EqualTo(1800.5));
            Assert.That(away.GetProperty("capSeconds").GetInt32(), Is.EqualTo(3600));
            Assert.That(away.GetProperty("ticksMissed").GetInt64(), Is.EqualTo(36_010));
            Assert.That(away.GetProperty("ticksRun").GetInt64(), Is.EqualTo(400));
            Assert.That(away.GetProperty("ticksLeft").GetInt64(), Is.EqualTo(35_610));
            Assert.That(away.GetProperty("slices").GetInt32(), Is.EqualTo(2));
            Assert.That(away.GetProperty("stopped").GetBoolean(), Is.True);
        });
    }

    // A run that started a new game carried nothing on, and null is what a reader has to be given for the
    // slot and the time rather than a zero it would have to tell from a save written this very second.
    [Test]
    public void ToJson_OfARunThatStartedANewGame_WritesTheSlotAndTheSaveTimeAsNull()
    {
        var report = AReport() with
        {
            Away = TheTimeAwayShown with { Slot = null, SavedAt = null },
        };

        using var json = JsonDocument.Parse(report.ToJson());

        var away = json.RootElement.GetProperty("timeAway");
        Assert.Multiple(() =>
        {
            Assert.That(away.GetProperty("slot").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(away.GetProperty("savedAt").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // A slot the game could not read says so where an agent reads everything else about the run.
    [Test]
    public void ToJson_OfARunWhoseSlotWasRefused_CarriesWhatWasWrongWithIt()
    {
        var report = AReport() with
        {
            Away = TheTimeAwayShown with { Refused = "Slot 1 holds no save." },
        };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(
            json.RootElement.GetProperty("timeAway").GetProperty("refused").GetString(),
            Is.EqualTo("Slot 1 holds no save."));
    }

    /// <summary>
    /// A run that left a player's mod out carries every refusal in its report, each the engine's own
    /// sentence about the pack. The bug this catches is a report whose list of them is written as empty
    /// however many mods the run refused, which is a player's mod gone with nothing said anywhere an agent
    /// or the start script reads (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void ToJson_OfARunThatRefusedAMod_CarriesEveryRefusalInRefusedMods()
    {
        var report = AReport() with { RefusedMods = [ARefusal, "mods/Rubbish: no pack.json anywhere in it"] };

        using var json = JsonDocument.Parse(report.ToJson());

        Assert.That(
            json.RootElement.GetProperty("refusedMods").EnumerateArray().Select(mod => mod.GetString()),
            Is.EqualTo([ARefusal, "mods/Rubbish: no pack.json anywhere in it"]).AsCollection);
    }

    /// <summary>
    /// What a player watching a console is told about a mod the game would not load: one line on the error
    /// stream naming the folder he installed it into and what was wrong with it, while the report itself
    /// goes to the output as it always does. The bug this catches is a mod left out in silence, which a
    /// player reads as a mod that does nothing (.claude/rules/moddability.md).
    /// </summary>
    [Test]
    public void Written_OfARunThatRefusedAMod_NamesItOnTheErrorStreamAsWellAsInTheReport()
    {
        var report = AReport() with { RefusedMods = [ARefusal] };
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Written(report, new IdleGameArguments(Ticks: 4, Seed: 1), output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok));
            Assert.That(error.ToString(), Does.Contain(InstalledMods.FolderName));
            Assert.That(error.ToString(), Does.Contain(ARefusal));
            Assert.That(
                error.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries),
                Has.Length.EqualTo(1),
                "one line for the one mod refused");
            Assert.That(output.ToString(), Does.Contain("refusedMods"), "and the report still goes out");
        });
    }

    // A run with nothing installed beside it says nothing about mods, which is every build as it is
    // downloaded: a line about mods on the error stream of such a run is a line a player would ask about.
    [Test]
    public void Written_OfARunThatRefusedNoMod_SaysNothingOnTheErrorStream()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Program.Written(AReport(), new IdleGameArguments(Ticks: 4, Seed: 1), output, error);

        Assert.That(error.ToString(), Is.Empty);
    }
}
