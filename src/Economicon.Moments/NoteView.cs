// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.UI;

namespace Economicon.Moments;

/// <summary>
/// What the note box shows and what its two controls ask for: the one line it says and the submit and cancel
/// commands its layout file names. Nothing here builds a widget and nothing here knows a report: the box
/// reads what was asked and the report surface acts on it.
/// </summary>
[ViewModel]
internal sealed partial class NoteView
{
    private WhatThePlayerAsked _asked;

    /// <summary>
    /// The line above the field: what the box is asking for while a note is being typed, and where the
    /// report went or why there is none once it has ended.
    /// </summary>
    [Bound("said")]
    public partial string Said { get; set; }

    /// <summary>Finishes the report with whatever stands in the field.</summary>
    [Bound("submit")]
    public void Submit() => _asked = WhatThePlayerAsked.ToSubmit;

    /// <summary>Gives the moment up, publishing nothing.</summary>
    [Bound("cancel")]
    public void Cancel() => _asked = WhatThePlayerAsked.ToCancel;

    /// <summary>
    /// What was asked since this was last read, and nothing from then until the next click or press: the
    /// report acts on one asking once, however many frames pass before it reads this.
    /// </summary>
    internal WhatThePlayerAsked TakeWhatWasAsked()
    {
        var asked = _asked;
        _asked = WhatThePlayerAsked.Nothing;
        return asked;
    }
}
