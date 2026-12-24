// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// What one field of a widget's reported state holds. Three kinds and no more: a kind reports what an agent
/// reads a screen by, which is text, a count or a yes or no. A price or a rate belongs to the rows a table
/// holds, which are read as rows and not as one widget's state.
/// </summary>
public enum ReportedFieldKind
{
    /// <summary>A run of characters, such as the view model property a widget is bound to.</summary>
    Text,

    /// <summary>A whole number, such as a caret's place or which row is picked.</summary>
    Whole,

    /// <summary>Yes or no, such as whether a button is being pressed.</summary>
    Truth,
}
