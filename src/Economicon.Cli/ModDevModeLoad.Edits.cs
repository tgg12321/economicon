// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Diagnostics;

namespace Economicon.Cli;

/// <content>
/// The three saves a pass makes and what each of them has to put on the screen: the layout file, the theme
/// file and the text file, each written whole as an editor writes it and each timed from the write to the
/// frame that first drew what it said (work/m5-mod-dev-mode/goal.md, <c>Performance</c>).
/// </content>
internal sealed partial class ModDevModeLoad
{
    /// <summary>
    /// The longest a save may take to reach the screen, which the goal states as one second from the write
    /// (work/m5-mod-dev-mode/goal.md, <c>Performance</c>). The watcher's own quiet window is 250 ms of it
    /// (<c>PackWatch.QuietWindow</c>), so what is left over for the read, the warming and the frames is the
    /// three quarters of a second after that.
    /// </summary>
    internal static readonly TimeSpan OnScreenWithin = TimeSpan.FromSeconds(1);

    // The load writes and removes its own pack, so its folder is checked against this prefix under the
    // machine's temporary folder before anything is written (BenchPackFixture).
    private const string FolderPrefix = "econ-bench-mod-dev-mode";

    // The files a pass saves over, in the order it saves them, and what each of them is called in the report.
    private static readonly ImmutableArray<(string What, string Path)> TheEdits =
    [
        ("layout", ModDevModePack.LayoutFile),
        ("theme", ModDevModePack.ThemeFile),
        ("text", ModDevModePack.TextFile),
    ];

    // What each save's timing came to, filled in as the screen shows it; a save still on its way reads zero.
    private readonly TimeSpan[] _onScreenAfter = new TimeSpan[Edits];

    private int _editsSaved;
    private int _editsOnScreen;
    private long _savedAt;

    /// <summary>What the save of <paramref name="edit"/> is called in the report.</summary>
    internal static string WhatWasSaved(int edit) => TheEdits[edit].What;

    /// <summary>
    /// What the save of <paramref name="edit"/> took from the write to the frame that first drew it, or
    /// nothing while that save is still on its way.
    /// </summary>
    internal TimeSpan OnScreenAfter(int edit) => _onScreenAfter[edit];

    /// <summary>Whether every save of the pass reached the screen inside <see cref="OnScreenWithin"/>.</summary>
    internal bool EveryEditHeldItsSecond =>
        _editsOnScreen == Edits && Array.TrueForAll(_onScreenAfter, after => after <= OnScreenWithin);

    // The bytes the save of one edit writes: the one file that edit changes, the rest of the pack left alone,
    // which is what a modder's editor leaves behind.
    private static byte[] BytesSaved(int edit) => edit switch
    {
        0 => ModDevModePack.Layout(TheLabelTheEditSaves),
        1 => ModDevModePack.Looks(TheColourTheEditSaves),
        _ => ModDevModePack.Texts(TheWordingTheEditSaves),
    };

    // The next save, once the warm-up is over and the save before it is on the screen: one edit is in flight
    // at a time, so each is timed from its own write and none folds into another's read.
    private void SaveTheEditThatIsDue()
    {
        if (!_modeIsOn || _editsSaved == Edits || _frame < _warmUpFrames || _editsSaved != _editsOnScreen)
        {
            return;
        }

        var edit = _editsSaved;
        _editsSaved++;

        // Read from the system clock and not from the clock the watch settles a burst by: what the budget is
        // a promise about is the time a modder waits, which a test driving the quiet window does not shorten.
        _savedAt = Stopwatch.GetTimestamp();
        File.WriteAllBytes(Path.Combine(this.PackFolder, TheEdits[edit].Path), BytesSaved(edit));
    }

    // Called on a frame that put a screen built again on view, which is the only kind of frame a save can
    // first be drawn in: the edit in flight is timed to the end of this frame if what it saved is now on the
    // screen, and left in flight if the read that landed was an earlier one's.
    private void TakeWhateverTheEditInFlightReached()
    {
        if (_editsOnScreen == _editsSaved || !TheSaveIsOnScreen(_editsOnScreen))
        {
            return;
        }

        _onScreenAfter[_editsOnScreen] = Stopwatch.GetElapsedTime(_savedAt);
        _editsOnScreen++;
    }

    // What each save has to have changed in what the frame just drew: the label the layout file gives its own
    // widget, the colour the theme file gives the panel the widgets sit in, and the words the text file gives
    // the line that says a wording by ID rather than holding one.
    private bool TheSaveIsOnScreen(int edit) => edit switch
    {
        0 => _tree.TextOf(_tree.WidgetOf(ModDevModePack.Label)).SequenceEqual(TheLabelTheEditSaves),
        1 => _tree.StyleOf(_tree.WidgetOf(ModDevModePack.Panel)).Background is { } panel && panel == TheColourTheEditSaves,
        _ => _tree.TextOf(_tree.WidgetOf(ModDevModePack.Said)).SequenceEqual(TheWordingTheEditSaves),
    };
}
