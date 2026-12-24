// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One field of a copied widget's state: the name and, for a run of text, the value, held as a start and a
/// length in the copy's one character buffer. No reference of its own, as <see cref="CopiedWidget"/> holds
/// none: a screen's fields are swept on every copy, and a reference in them would have the garbage collector
/// walk the whole array each time it looked at the copy.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal struct CopiedField
{
    public int NameAt;
    public int NameLength;
    public int TextAt;
    public int TextLength;

    /// <summary>The number of a whole field, 0 or 1 for a truth, and nothing for a run of text.</summary>
    public long Whole;

    public ReportedFieldKind Kind;
}
