// SPDX-License-Identifier: AGPL-3.0-only

extern alias idlegame;

using System.Text;
using System.Text.Json;
using Economicon.Render;
using IdleGame.Presentation;

namespace Economicon.Cli;

/// <content>
/// What a pass of the game leaves behind for a report, a test and the row's own verdict to read. Every one of
/// these is read after the pass and never by a frame, so what they gather costs no measured frame anything.
/// </content>
internal sealed partial class IdleFrameLoad
{
    /// <summary>
    /// The folder the game's packs were read out of, which is the copy this pass laid out: a measured row's
    /// and a test's never agree, so neither reads or saves into what the other has in hand.
    /// </summary>
    internal string ContentRoot => _root;

    /// <summary>The frames the row's measured window has drawn.</summary>
    internal long FramesRun => _framesRun;

    /// <summary>
    /// Frames of the row that drew a screen other than the one it is a row of, which a pass must have none
    /// of: every other number of the pass is about the screen the row names.
    /// </summary>
    internal long FramesOnAnotherScreen => _framesOnAnotherScreen;

    /// <summary>What the last frame drew of the game's workshops, as the run reports it.</summary>
    internal WorkshopsDrawn Workshops => _game.Report().Workshops;

    /// <summary>The widgets of the screen the last frame laid out.</summary>
    internal int Widgets => _game.Screens.Widgets;

    /// <summary>The characters of the screen the last frame drew.</summary>
    internal int GlyphsDrawn => _game.Screens.GlyphsDrawn;

    /// <summary>The saves the game's own timer has written since the row's measured window opened.</summary>
    internal long SavesWritten => _game.SavesWritten - _savesWhenTheRowBegan;

    /// <summary>The ticks the game missed, as the time away became at the game's own rate.</summary>
    internal long TicksMissed => _game.Away().TicksMissed;

    /// <summary>The ticks of the absence the row's own frames have run.</summary>
    internal long TicksCaughtUp => _game.TicksCaughtUp - _ticksCaughtUpWhenTheRowBegan;

    /// <summary>The ticks of the absence still to run when the row's window closed.</summary>
    internal long TicksStillToRun => this.TicksMissed - _game.TicksCaughtUp;

    /// <summary>Whether the game is still carrying on the time it was away.</summary>
    internal bool CatchingUpStill => _game.CatchingUpStill;

    /// <summary>
    /// How long the row's own frames took to carry the whole absence on, which is the number the catch-up row
    /// is measured for and nothing judges (work/m7-idle-game/plan.json, T10). Zero on a row with no absence,
    /// and still running on one whose absence never finished.
    /// </summary>
    internal TimeSpan CarriedOnIn => _carryingOn.Elapsed;

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the host's own art and upload threads,
    /// which is where a picture is decoded and geometry is carried to the GPU. The thread a save's bytes are
    /// written on counts its own and is not reachable from here, so the saving row's other-thread bytes are
    /// the loading threads' alone (work/tool-speed-scenes/progress.md, T5).
    /// </summary>
    internal long BytesTheOtherThreadsAllocated => _game.Host.BytesTheLoadingThreadsAllocated;

    /// <inheritdoc cref="UiScene.MeasuredUnder"/>
    internal string MeasuredUnder =>
        DrawnUnder.Line(_game.Host.GpuBackend, _widthInPixels, _heightInPixels, _game.Host.FramesInFlight);

    /// <summary>The draw calls the last frame's interface pass issued.</summary>
    internal int UiDrawCalls => _render is { } frame ? frame.Passes[(int)RenderPass.Ui].DrawCalls : 0;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced
    {
        get
        {
            var drawn = this.Workshops;
            return FormattableString.Invariant($"{drawn.Workshops} workshops standing and {drawn.Sprites} drawn")
                + FormattableString.Invariant($" under the '{_screen}' screen's {this.Widgets} widgets and ")
                + FormattableString.Invariant($"{this.GlyphsDrawn} characters, over {_framesRun} frames")
                + (_savesItself
                    ? FormattableString.Invariant($", the game saving itself {this.SavesWritten} times")
                    : string.Empty)
                + (_away > TimeSpan.Zero
                    ? FormattableString.Invariant(
                            $", and carrying on {this.TicksCaughtUp} of the {this.TicksMissed} ticks the ")
                        + FormattableString.Invariant(
                            $"absence missed, in {this.CarriedOnIn.TotalSeconds:F3} s")
                    : string.Empty);

        }
    }

    /// <summary>
    /// What the last frame drew and how far the game got, as one JSON object, or the JSON <c>null</c> before
    /// the first frame (.claude/rules/visibility.md).
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            if (_framesRun == 0)
            {
                return "null";
            }

            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("framesRun", _framesRun);
                writer.WriteString("screen", _screen);
                writer.WriteNumber("framesOnAnotherScreen", _framesOnAnotherScreen);
                writer.WriteNumber("widgets", this.Widgets);
                writer.WriteNumber("glyphsDrawn", this.GlyphsDrawn);
                writer.WriteNumber("uiDrawCalls", this.UiDrawCalls);
                writer.WriteNumber("savesWritten", this.SavesWritten);
                writer.WriteNumber("secondsAway", (long)_away.TotalSeconds);
                writer.WriteNumber("ticksMissed", this.TicksMissed);
                writer.WriteNumber("ticksCaughtUp", this.TicksCaughtUp);
                writer.WriteBoolean("catchingUpStill", this.CatchingUpStill);
                writer.WriteNumber("carriedOnInMilliseconds", (long)this.CarriedOnIn.TotalMilliseconds);
                this.Workshops.Write(writer, "workshops");
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>The whole numbers a pass leaves behind, each under a name of its own.</summary>
    internal IReadOnlyDictionary<string, long> Counts()
    {
        var drawn = this.Workshops;
        return new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["framesRun"] = _framesRun,
            ["framesOnAnotherScreen"] = _framesOnAnotherScreen,
            ["workshopsStanding"] = drawn.Workshops,
            ["workshopsDrawn"] = drawn.Sprites,
            ["yardPatchesDrawn"] = drawn.Patches,
            ["widgets"] = this.Widgets,
            ["glyphsDrawn"] = this.GlyphsDrawn,
            ["uiDrawCalls"] = this.UiDrawCalls,
            ["savesWritten"] = this.SavesWritten,
            ["ticksMissed"] = this.TicksMissed,
            ["ticksCaughtUp"] = this.TicksCaughtUp,
            ["carriedOnInMilliseconds"] = (long)this.CarriedOnIn.TotalMilliseconds,
            ["wrotePacks"] = this.WrotePacks ? 1 : 0,
        };
    }

    /// <summary>
    /// What the scene itself failed at, or nothing: the promises of the row that only the row can check, so a
    /// miss fails it rather than leaving a number for somebody to read off the report.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        var drawn = this.Workshops;
        if (_game.Saves().Failure is { } failure)
        {
            faults.Add($"a save of this game was refused: {failure}");
        }

        if (_framesOnAnotherScreen > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_framesOnAnotherScreen} of the row's {_framesRun} frames drew a screen other than '{_screen}'"));
        }

        if (drawn.Workshops != IdleGamePacks.CrowdedWorkshops)
        {
            faults.Add(
                FormattableString.Invariant($"the game stood {drawn.Workshops} workshops, where the budget ")
                + FormattableString.Invariant($"is stated over {IdleGamePacks.CrowdedWorkshops}"));
        }

        if (drawn.Sprites != drawn.Workshops || drawn.Patches != drawn.Workshops)
        {
            faults.Add(FormattableString.Invariant(
                $"the last frame drew {drawn.Sprites} workshops on {drawn.Patches} patches of yard, where ")
                + FormattableString.Invariant($"{drawn.Workshops} stand"));
        }

        if (this.GlyphsDrawn == 0)
        {
            faults.Add($"the last frame drew no character of the '{_screen}' screen");
        }

        if (_savesItself && this.SavesWritten == 0)
        {
            faults.Add(
                FormattableString.Invariant($"the game's own timer wrote no save over the row's {_framesRun} ")
                + "frames, so no frame of the row was drawn while one was being written");
        }

        if (_away > TimeSpan.Zero)
        {
            faults.AddRange(TheCatchUpsFaults());
        }

        return faults;
    }

    // What the catch-up row alone can fail at: an absence that was over before its window opened measures
    // nothing, and one still running when the window closed was measured only in part.
    private IEnumerable<string> TheCatchUpsFaults()
    {
        if (this.TicksCaughtUp == 0)
        {
            yield return FormattableString.Invariant(
                    $"the catch-up ran none of its {this.TicksMissed} ticks inside the row's {_framesRun} ")
                + "frames: it was over before the measured window opened";
        }

        if (this.CatchingUpStill)
        {
            yield return FormattableString.Invariant(
                    $"the row ended with {this.TicksStillToRun} of the {this.TicksMissed} ticks the game ")
                + "missed still to run";
        }
    }
}
