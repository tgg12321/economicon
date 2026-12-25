// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.UI;

namespace Economicon.Cli;

/// <content>What a pass of the scene counted, what it reports and what it finds wrong with itself.</content>
internal sealed partial class ThemeSwitchLoad
{
    private int _switchesStarted;
    private int _switchesDrawn;
    private int _switchesLeavingALookOrLanguage;
    private int _mostFramesASwitchTook;
    private int _mostGlyphsWarmed;
    private int _atlasRefills;
    private long _framesMissingGlyphs;
    private long _framesInAnotherFace;
    private long _linesFilled;
    private long _bytesBefore;
    private long _bytesOfSwitchFrames;
    private long _bytesOfOtherFrames;

    // Written by the thread a load runs on.
    private long _bytesTheLoadsAllocated;
    private int _loadsOnTheFrameThread;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced => FormattableString.Invariant(
        $"{_load.Produced}, {_switchesDrawn} of {_switches} switches of look and language drawn");

    /// <summary>The whole numbers the pass counted about its switches.</summary>
    internal IReadOnlyDictionary<string, long> Counts() => new Dictionary<string, long>(StringComparer.Ordinal)
    {
        ["framesRun"] = _frame,
        ["cellTextsRebuilt"] = _load.Counts()["cellTextsRebuilt"],
        ["linesFilled"] = _linesFilled,
        ["switchesStarted"] = _switchesStarted,
        ["switchesDrawn"] = _switchesDrawn,
        ["mostFramesASwitchTook"] = _mostFramesASwitchTook,
        ["mostGlyphsWarmed"] = _mostGlyphsWarmed,
        ["framesMissingGlyphs"] = _framesMissingGlyphs,
        ["framesInAnotherFace"] = _framesInAnotherFace,
        ["bytesTheLoadsAllocated"] = Interlocked.Read(ref _bytesTheLoadsAllocated),
        ["frameThreadBytesOfSwitchFrames"] = _bytesOfSwitchFrames,
        ["frameThreadBytesOfOtherFrames"] = _bytesOfOtherFrames,
    };

    /// <summary>
    /// What the last frame was drawn in and drew, as one JSON object: the look and language on the screen,
    /// where the switch stands (<see cref="PresentationSwitchJson"/>) and the glyphs and draw calls.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            using var switching = new MemoryStream();
            PresentationSwitchJson.Write(_switching, switching);
            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _load.LastFrame);
                writer.WriteString("theme", _drawnWith?.Theme.Theme.ToString());
                writer.WriteString("language", _drawnWith?.Language);
                writer.WriteNumber("rowsLaidOut", _load.RowsLaidOut);
                writer.WriteNumber("glyphRunsRebuilt", _load.CellTextsRebuilt);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("uiDrawCalls", _scene.UiDrawCalls);
                writer.WritePropertyName("switch");
                writer.WriteRawValue(switching.ToArray());
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What broke a promise the goal makes about switching that no time shows
    /// (work/m5-themes-text/goal.md, <c>Performance</c>): every switch reached the screen
    /// and changed both the look and the language, no load ran on the frame thread, no frame drew with glyphs
    /// missing or with text laid out in a face other than the font it was drawn in, and a frame that neither started a switch nor put one in use allocated nothing, its text read
    /// by ID among the rest.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        AddIf(
            _switchesDrawn == 0 || _switchesDrawn < _switches,
            $"{_switchesDrawn} of {_switches} switches reached the screen; the last is {_switching.State}");
        AddIf(
            _switchesLeavingALookOrLanguage > 0,
            $"{_switchesLeavingALookOrLanguage} switches left the look or the language as it was");
        AddIf(_loadsOnTheFrameThread > 0, $"{_loadsOnTheFrameThread} loads ran on the frame thread");
        AddIf(_framesMissingGlyphs > 0, $"{_framesMissingGlyphs} frames drew with glyphs missing");
        AddIf(
            _framesInAnotherFace > 0,
            $"{_framesInAnotherFace} frames drew text laid out in a face other than the font drawn");
        AddIf(_atlasRefills > 0, $"switching refilled the atlas {_atlasRefills} times");
        AddIf(
            _bytesOfOtherFrames > 0,
            $"the frames between switches allocated {_bytesOfOtherFrames} bytes on the frame thread");
        return faults;

        void AddIf(bool broken, FormattableString fault)
        {
            if (broken)
            {
                faults.Add(FormattableString.Invariant(fault));
            }
        }
    }

    // The switch's own load, watched from the thread the engine runs it on.
    private PresentationSet? Loaded(PresentationLoad load, ICollection<ContentError> faults)
    {
        if (Environment.CurrentManagedThreadId == _frameThread)
        {
            Interlocked.Increment(ref _loadsOnTheFrameThread);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        var set = load(faults);
        Interlocked.Add(ref _bytesTheLoadsAllocated, GC.GetAllocatedBytesForCurrentThread() - before);
        return set;
    }

    private void CountTheSwitchDrawn(PresentationSet? before, PresentationSet now)
    {
        _switchesDrawn++;
        if (before is not null
            && (before.Theme.Theme == now.Theme.Theme
                || string.Equals(before.Language, now.Language, StringComparison.Ordinal)))
        {
            _switchesLeavingALookOrLanguage++;
        }

        _mostFramesASwitchTook = Math.Max(_mostFramesASwitchTook, _switching.FramesTaken);
        _mostGlyphsWarmed = Math.Max(_mostGlyphsWarmed, _switching.GlyphsWarmed);
        _atlasRefills += _switching.Refills;
    }

    private void Count(bool switching)
    {
        _framesMissingGlyphs += _scene.LastText.GlyphsPending > 0 ? 1 : 0;
        var bytes = GC.GetAllocatedBytesForCurrentThread() - _bytesBefore;
        if (switching)
        {
            _bytesOfSwitchFrames += bytes;
        }
        else if (_frame >= _warmUpFrames)
        {
            _bytesOfOtherFrames += bytes;
        }
    }

    private void ForgetTheSetupFrames()
    {
        _switchesDrawn = 0;
        _switchesLeavingALookOrLanguage = 0;
        _mostFramesASwitchTook = 0;
        _mostGlyphsWarmed = 0;
        _atlasRefills = 0;
        _framesMissingGlyphs = 0;
        _framesInAnotherFace = 0;
        _linesFilled = 0;
        _bytesOfSwitchFrames = 0;
        _bytesOfOtherFrames = 0;
        Interlocked.Exchange(ref _bytesTheLoadsAllocated, 0);
    }
}
