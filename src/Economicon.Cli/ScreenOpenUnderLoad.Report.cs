// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.UI;

namespace Economicon.Cli;

// What a pass of the scene reports once its frames are over: its faults, its counts and its last frame.
internal sealed partial class ScreenOpenUnderLoad
{
    /// <summary>What the pass measured, for the report's one line.</summary>
    public string Produced => string.Create(
        CultureInfo.InvariantCulture,
        $"{_widgetsBuilt} widgets open {OpenedAfter.TotalMilliseconds:F0} ms after the request, {_framesWhileReading} frames drawn while the pack was read, {_framesOfTheScreen} frames of the screen{(WrotePack ? ", pack written by this pass" : string.Empty)}");

    /// <summary>What the pass got wrong, each in one line, or nothing where it held every requirement.</summary>
    public IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_faults != 0)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The scenario's own pack under '{PackFolder}' did not load: {_faults} faults."));
        }

        if (_widgetsBuilt != _widgets)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The screen holds {_widgets} widgets and the pass built {_widgetsBuilt} of them."));
        }

        if (WidgetsShowingAnotherValue() is > 0 and var stale)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{stale} widgets of the screen show another value than the one they are bound to holds."));
        }

        if (OpenedAfter > OpenLimit)
        {
            faults.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"The screen's first frame came {OpenedAfter.TotalMilliseconds:F0} ms after the request, past the {OpenLimit.TotalMilliseconds:F0} ms the goal allows."));
        }

        if (_readerThread == Environment.CurrentManagedThreadId)
        {
            faults.Add("The pack was read and checked on the frame thread.");
        }

        return faults;
    }

    /// <summary>
    /// What the screen and the last frame of the pass hold, as one JSON object: the screen that is open, the
    /// widgets it holds, what the opening cost and what the frame under it laid out and drew
    /// (.claude/rules/visibility.md). Built here and nowhere else, so no measured frame pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            var bytes = new MemoryStream();
            using (var json = new Utf8JsonWriter(bytes))
            {
                json.WriteStartObject();
                json.WriteString("screen", _tree.Screen?.ToString());
                json.WriteNumber("widgets", _widgetsBuilt);
                json.WriteNumber("openNanoseconds", (long)OpenedAfter.TotalNanoseconds);
                json.WriteNumber("readNanoseconds", (long)Read.TotalNanoseconds);
                json.WriteNumber("buildNanoseconds", (long)Build.TotalNanoseconds);
                json.WriteNumber("bindNanoseconds", (long)Bind.TotalNanoseconds);
                json.WriteNumber("widgetsBound", WidgetsBound());
                json.WriteNumber("framesWhileReading", _framesWhileReading);
                json.WriteNumber("framesOfTheScreen", _framesOfTheScreen);
                json.WriteNumber("quads", _list.Quads.Length);
                json.WriteNumber("glyphRuns", _list.GlyphRuns.Length);
                json.WriteNumber("glyphs", _list.Glyphs.Length);
                json.WritePropertyName("under");
                json.WriteRawValue(_tableLoad.LastFrameJson);
                json.WriteEndObject();
            }

            return Encoding.UTF8.GetString(bytes.ToArray());
        }
    }

    /// <summary>
    /// The whole numbers the pass leaves behind: what the opening cost, what the reading took beside the
    /// frames, the widgets built, and the frames of each sort, beside the table load's own
    /// (.claude/rules/visibility.md). Read after a pass, never by a frame.
    /// </summary>
    public IReadOnlyDictionary<string, long> Counts()
    {
        var counts = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            ["openNanoseconds"] = (long)OpenedAfter.TotalNanoseconds,
            ["readNanoseconds"] = (long)Read.TotalNanoseconds,
            ["buildNanoseconds"] = (long)Build.TotalNanoseconds,
            ["bindNanoseconds"] = (long)Bind.TotalNanoseconds,
            ["openingFrameNanoseconds"] = (long)OpeningFrame.TotalNanoseconds,
            ["widgetsBuilt"] = _widgetsBuilt,
            ["widgetsBound"] = WidgetsBound(),
            ["framesWhileReading"] = _framesWhileReading,
            ["framesOfTheScreen"] = _framesOfTheScreen,
        };
        foreach (var count in _tableLoad.Counts())
        {
            counts[count.Key] = count.Value;
        }

        return counts;
    }

    /// <summary>
    /// The widgets of the open screen whose text is not what the view model holds now, which is none after any
    /// frame of it, the first included. Read between frames, never by one.
    /// </summary>
    public int WidgetsShowingAnotherValue() =>
        BoundWidgets().Count(text => !text.Text.Equals(_view.Now(text.BoundTo!), StringComparison.Ordinal));

    /// <summary>The widgets of the open screen that show a value of the view model: its text widgets.</summary>
    public int WidgetsBound() => BoundWidgets().Count();

    private IEnumerable<TextWidget> BoundWidgets()
    {
        var kind = _tree.KindFor(WidgetTree.Text);
        for (var widget = 1; widget < _tree.Count; widget++)
        {
            if (_tree.KindOf(widget) == kind && _tree.StateOf<TextWidget>(widget) is { BoundTo: not null } text)
            {
                yield return text;
            }
        }
    }
}
