// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One truth a layout file sets, as a record of its own so the field holding it can be left out: a def file
/// has no optional truth, only an optional record (<see cref="PixelsDef"/> says the same of a number), and a
/// truth no file wrote has to read as unset so the kind's own answer stands.
/// </summary>
public sealed record TruthDef
{
    /// <summary>What the file set it to, <c>truth</c> being the engine's own word for one of these.</summary>
    public required bool Truth { get; init; }
}
