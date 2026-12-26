// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Render;

namespace Economicon.Cli;

/// <content>What a pass of the scene counted, what it reports and what it finds wrong with itself.</content>
internal sealed partial class ModDevModeLoad
{
    private long _refreshed;
    private long _readsBegun;
    private long _screensBuiltAgain;
    private long _refusals;
    private long _bytesBefore;
    private long _bytesOfReloadFrames;
    private long _bytesOfOtherFrames;
    private ContentError? _lastFault;

    // Written by the thread a read of the packs runs on.
    private long _bytesTheReloadsAllocated;
    private int _readsOnTheFrameThread;

    /// <summary>Whether mod-development mode is on for this pass, as the engine's own switch answers it.</summary>
    internal bool ModeIsOn => _modeIsOn;

    /// <summary>The folders this pass watches for a save, which is none with the mode off.</summary>
    internal int WatchesStarted => _watch is null ? 0 : 1;

    /// <summary>The saves the watcher has reported to the reload, which is none with the mode off.</summary>
    internal int SavesSeen => _reload?.SavesSeen ?? 0;

    /// <summary>The reads of the pack that reached the screen, which is none with the mode off.</summary>
    internal int Reloads => _reload?.Reloads ?? 0;

    /// <summary>The saves of this pass that have been written.</summary>
    internal int EditsSaved => _editsSaved;

    /// <summary>The saves of this pass that a frame has drawn.</summary>
    internal int EditsOnScreen => _editsOnScreen;

    /// <summary>The screens the reads built again and a frame put on view.</summary>
    internal long ScreensBuiltAgain => _screensBuiltAgain;

    /// <summary>The frames the pass has run, the setup's forgotten.</summary>
    internal long FramesRun => _frame;

    /// <summary>The bytes the frames that neither read nor swapped anything allocated on the frame thread.</summary>
    internal long BytesOfTheOtherFrames => _bytesOfOtherFrames;

    /// <summary>The widgets the screen on view holds, the panel among them.</summary>
    internal int Widgets => _tree.Count;

    /// <summary>What the label the layout file gives its own widget says on the screen now.</summary>
    internal string LabelOnScreen => _tree.TextOf(_tree.WidgetOf(ModDevModePack.Label)).ToString();

    /// <summary>What the line that says a wording by ID says on the screen now.</summary>
    internal string WordingOnScreen => _tree.TextOf(_tree.WidgetOf(ModDevModePack.Said)).ToString();

    /// <summary>
    /// The colour the panel the widgets sit in is drawn in now, or nothing where the look in use gives it
    /// none.
    /// </summary>
    internal Rgba? ColourOnScreen => _tree.StyleOf(_tree.WidgetOf(ModDevModePack.Panel)).Background;

    /// <summary>What a pass leaves behind, in words, for a scenario to report.</summary>
    internal string Produced =>
        _modeIsOn
            ? FormattableString.Invariant(
                $"{_tree.Count} widgets over {_frame} frames with the mode on, {_editsOnScreen} of {Edits} saves drawn: {Timings()}")
            : FormattableString.Invariant(
                $"{_tree.Count} widgets over {_frame} frames with the mode off, {this.WatchesStarted} watches started and {_bytesOfOtherFrames} bytes a frame");

    /// <summary>
    /// The whole numbers a pass leaves behind: what the mode was, what it watched, the saves written and
    /// drawn, each save's own milliseconds to the screen, and the bytes the two kinds of frame allocated
    /// (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    internal IReadOnlyDictionary<string, long> Counts()
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["modeIsOn"] = _modeIsOn ? 1 : 0,
            ["watchesStarted"] = this.WatchesStarted,
            ["framesRun"] = _frame,
            ["widgets"] = _tree.Count,
            ["readoutsRefreshed"] = _refreshed,
            ["savesSeen"] = this.SavesSeen,
            ["readsBegun"] = _readsBegun,
            ["reloads"] = this.Reloads,
            ["readsRefused"] = _refusals,
            ["screensBuiltAgain"] = _screensBuiltAgain,
            ["editsSaved"] = _editsSaved,
            ["editsOnScreen"] = _editsOnScreen,
            ["onScreenWithinMicroseconds"] = (long)OnScreenWithin.TotalMicroseconds,
            ["bytesTheReloadsAllocated"] = Interlocked.Read(ref _bytesTheReloadsAllocated),
            ["frameThreadBytesOfReloadFrames"] = _bytesOfReloadFrames,
            ["frameThreadBytesOfOtherFrames"] = _bytesOfOtherFrames,
        };

        for (var edit = 0; edit < Edits; edit++)
        {
            counts[$"onScreenAfterMicroseconds.{TheEdits[edit].What}"] =
                (long)_onScreenAfter[edit].TotalMicroseconds;
        }

        return counts;
    }

    /// <summary>
    /// What the last frame drew and where the mode's reload stands, as one JSON object
    /// (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for it.
    /// </summary>
    internal string LastFrameJson
    {
        get
        {
            using var json = new MemoryStream();
            using (var writer = new Utf8JsonWriter(json))
            {
                writer.WriteStartObject();
                writer.WriteNumber("frame", _frame);
                writer.WriteBoolean("modeIsOn", _modeIsOn);
                writer.WriteNumber("watchesStarted", this.WatchesStarted);
                writer.WriteString("label", this.LabelOnScreen);
                writer.WriteString("wording", this.WordingOnScreen);
                writer.WriteString("panelColour", this.ColourOnScreen?.ToString());
                writer.WriteNumber("widgets", _tree.Count);
                writer.WriteNumber("savesSeen", this.SavesSeen);
                writer.WriteNumber("reloads", this.Reloads);
                writer.WriteNumber("screensBuiltAgain", _screensBuiltAgain);
                writer.WriteNumber("glyphsDrawn", _scene.LastText.GlyphsDrawn);
                writer.WriteNumber("uiDrawCalls", _scene.UiDrawCalls);
                writer.WriteString("lastFault", _lastFault?.ToString());
                writer.WriteStartObject("onScreenAfterMilliseconds");
                for (var edit = 0; edit < Edits; edit++)
                {
                    writer.WriteNumber(TheEdits[edit].What, _onScreenAfter[edit].TotalMilliseconds);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(json.ToArray());
        }
    }

    /// <summary>
    /// What broke a promise the goal makes that no frame time shows: every save reached the screen, and did
    /// so inside its second; no read was refused or ran on the frame thread; and a run with the mode off
    /// watched nothing, read nothing and allocated nothing on the frame thread
    /// (work/m5-mod-dev-mode/goal.md, <c>Performance</c>).
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        AddIf(
            _modeIsOn && _editsOnScreen < Edits,
            $"{_editsOnScreen} of {Edits} saves reached the screen; {Timings()}");
        for (var edit = 0; edit < Edits; edit++)
        {
            AddIf(
                _onScreenAfter[edit] > OnScreenWithin,
                $"the saved {TheEdits[edit].What} file took {Milliseconds(_onScreenAfter[edit])} ms to reach the screen, over the {Milliseconds(OnScreenWithin)} ms allowed");
        }

        AddIf(_refusals > 0, $"{_refusals} reads of the pack were refused: {_lastFault}");
        AddIf(_readsOnTheFrameThread > 0, $"{_readsOnTheFrameThread} reads of the pack ran on the frame thread");
        AddIf(
            !_modeIsOn && (this.WatchesStarted > 0 || this.SavesSeen > 0 || _editsSaved > 0),
            $"the row with the mode off started {this.WatchesStarted} watches, saw {this.SavesSeen} saves and wrote {_editsSaved} of its own");
        AddIf(
            _bytesOfOtherFrames > 0,
            $"the frames that neither read nor swapped anything allocated {_bytesOfOtherFrames} bytes on the frame thread");
        return faults;

        void AddIf(bool broken, FormattableString fault)
        {
            if (broken)
            {
                faults.Add(FormattableString.Invariant(fault));
            }
        }
    }

    private static string Milliseconds(TimeSpan taken) =>
        taken.TotalMilliseconds.ToString("0.0", CultureInfo.InvariantCulture);

    // The reload's own work - reading the pack again, and building the screen again - watched from the
    // thread the engine runs it on.
    private void OnTheReloadsOwnThread(Action work)
    {
        if (Environment.CurrentManagedThreadId == _frameThread)
        {
            Interlocked.Increment(ref _readsOnTheFrameThread);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        work();
        Interlocked.Add(ref _bytesTheReloadsAllocated, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private string Timings()
    {
        var said = new StringBuilder();
        for (var edit = 0; edit < Edits; edit++)
        {
            said.Append(said.Length == 0 ? string.Empty : ", ")
                .Append(TheEdits[edit].What)
                .Append(' ')
                .Append(_editsOnScreen > edit ? Milliseconds(_onScreenAfter[edit]) : "not yet")
                .Append(_editsOnScreen > edit ? " ms" : string.Empty);
        }

        return said.ToString();
    }

    private void Count(bool reloaded)
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread() - _bytesBefore;
        if (reloaded)
        {
            _bytesOfReloadFrames += bytes;
        }
        else if (_frame >= _warmUpFrames)
        {
            _bytesOfOtherFrames += bytes;
        }
    }

    private void ForgetTheSetupFrames()
    {
        _refreshed = 0;
        _bytesOfReloadFrames = 0;
        _bytesOfOtherFrames = 0;
        Interlocked.Exchange(ref _bytesTheReloadsAllocated, 0);
    }
}
