// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace Economicon.Cli;

/// <content>
/// What a pass of the scene counted, what it reports and what it finds wrong with itself: the answers and the
/// inputs against the two limits the goal states beside the frame's own budget
/// (work/m5-ui-control/goal.md, <c>Performance</c>).
/// </content>
public sealed partial class TreeReadLoad
{
    private int _answersWhenTheRunBegan;
    private int _inputsWhenTheRunBegan;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    public string Produced => FormattableString.Invariant(
        $"{_framesRun} frames of {_tree.Count} widgets in {_panels.Panels} panels, {AnswersWritten} whole-tree answers of up to {MostWidgetsInAnAnswer} widgets, the longest taking {LongestAnswerTaken.TotalMilliseconds:0.000} ms of the {LongestAnswer.TotalMilliseconds:0} ms allowed, {InputsApplied} inputs applied at most {GreatestFramesAnInputWaited} frames after they were asked, {_framesTheAgentWasBusyAt} frames the agent was still writing the answer before at, {_quietFrames} frames nobody asked at allocating {_bytesOfQuietFrames} bytes");

    /// <summary>The whole numbers the pass counted about its answers and its inputs.</summary>
    public IReadOnlyDictionary<string, long> Counts() => new Dictionary<string, long>(StringComparer.Ordinal)
    {
        ["framesRun"] = _framesRun,
        ["answersWritten"] = AnswersWritten,
        ["widgetsInTheLastAnswer"] = WidgetsInTheLastAnswer,
        ["mostWidgetsInAnAnswer"] = MostWidgetsInAnAnswer,
        ["longestAnswerMicroseconds"] = (long)LongestAnswerTaken.TotalMicroseconds,
        ["inputsApplied"] = InputsApplied,
        ["inputsRefused"] = InputsRefused,
        ["framesAnInputWaitedAtMost"] = GreatestFramesAnInputWaited,
        ["quietFrames"] = _quietFrames,
        ["bytesOfQuietFrames"] = _bytesOfQuietFrames,
        ["framesTheAgentWasBusyAt"] = _framesTheAgentWasBusyAt,
        ["bytesTheAgentAllocated"] = Interlocked.Read(ref _bytesTheAgentAllocated),
    };

    /// <summary>
    /// What the last frame served and drew and what the pass's answers and inputs came to, as one JSON
    /// object, or the JSON <c>null</c> before the first frame: the widgets of the screen and of the last
    /// answer, the longest answer against the limit the goal allows one, the frames an input waited and the
    /// frame the last one was applied at. Built here and nowhere else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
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
                writer.WriteNumber("frame", _frame - 1);
                writer.WriteNumber("framesRun", _framesRun);
                writer.WriteNumber("widgets", _tree.Count);
                writer.WriteNumber("panels", _panels.Panels);
                writer.WriteNumber("answersWritten", AnswersWritten);
                writer.WriteNumber("widgetsInTheLastAnswer", WidgetsInTheLastAnswer);
                writer.WriteNumber("mostWidgetsInAnAnswer", MostWidgetsInAnAnswer);
                writer.WriteNumber("widgetsADefaultAnswerHoldsAtMost", ScreenCopy.DefaultLimit);
                writer.WriteNumber("longestAnswerMilliseconds", LongestAnswerTaken.TotalMilliseconds);
                writer.WriteNumber("anAnswerIsAllowedMilliseconds", LongestAnswer.TotalMilliseconds);
                writer.WriteBoolean("everyAnswerInsideItsLimit", LongestAnswerTaken <= LongestAnswer);
                writer.WriteNumber("inputsApplied", InputsApplied);
                writer.WriteNumber("inputsRefused", InputsRefused);
                writer.WriteNumber("framesAnInputWaitedAtMost", GreatestFramesAnInputWaited);
                writer.WriteNumber("lastInputFrame", LastInputFrame);
                writer.WriteNumber("quietFrames", _quietFrames);
                writer.WriteNumber("bytesOfQuietFrames", _bytesOfQuietFrames);
                writer.WriteNumber("framesTheAgentWasBusyAt", _framesTheAgentWasBusyAt);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("uiDrawCalls", UiDrawCalls);
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What broke a promise the goal makes about reading a running screen that the frame times do not show
    /// (work/m5-ui-control/goal.md, <c>Performance</c>): every answer came inside the time one is allowed,
    /// no default answer held more widgets than one page, every input reached its widget at the frame after
    /// it was asked, and the pass really read the tree and really drove inputs.
    /// </summary>
    public IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        var problem = Volatile.Read(ref _whatTheAgentThrew);
        AddIf(problem is not null, $"the agent's reading of the screen failed: {problem}");
        AddIf(AnswersWritten == 0, $"no answer was written over the pass's {_framesRun} frames");
        AddIf(InputsApplied == 0, $"no input was applied over the pass's {_framesRun} frames");
        AddIf(
            LongestAnswerTaken > LongestAnswer,
            $"an answer took {LongestAnswerTaken.TotalMilliseconds:0.000} ms, past the {LongestAnswer.TotalMilliseconds:0} ms one is allowed");
        AddIf(
            MostWidgetsInAnAnswer > ScreenCopy.DefaultLimit,
            $"an answer held {MostWidgetsInAnAnswer} widgets, past the {ScreenCopy.DefaultLimit} a default answer holds");
        AddIf(
            GreatestFramesAnInputWaited > 1,
            $"an input was applied {GreatestFramesAnInputWaited} frames after it was asked, not at the frame after it");
        AddIf(InputsRefused > 0, $"{InputsRefused} inputs reached no widget of the screen");
        AddIf(
            _bytesOfQuietFrames > 0,
            $"the {_quietFrames} frames nobody asked the tree at allocated {_bytesOfQuietFrames} bytes on the frame thread");
        return faults;

        void AddIf(bool broken, FormattableString fault)
        {
            if (broken)
            {
                faults.Add(FormattableString.Invariant(fault));
            }
        }
    }

    // The setup frames and the answers they warmed are no part of the pass: the counts start where the
    // caller's own first frame does.
    private void ForgetTheSetupFrames()
    {
        _frame = 0;
        _framesRun = 0;
        _quietFrames = 0;
        _bytesOfQuietFrames = 0;
        _framesTheAgentWasBusyAt = 0;
        _answersWhenTheRunBegan = _reads.AnswersWritten;
        _inputsWhenTheRunBegan = _reads.InputsApplied;
        Interlocked.Exchange(ref _longestAnswerTicks, 0);
        Interlocked.Exchange(ref _framesAnInputWaitedAtMost, 0);
        Interlocked.Exchange(ref _inputsRefused, 0);
        Interlocked.Exchange(ref _bytesTheAgentAllocated, 0);
    }
}
