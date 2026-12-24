// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// One wording a load's packs declared, read and checked: which text it words, in which language, and the
/// wording itself as it was written. The parts it was parsed into are the library's own
/// (<see cref="TextLibrary.Fill"/>); this is what the pack wrote, for a message or a listing about it.
/// </summary>
public sealed record PackText
{
    /// <summary>The def's own <c>pack:name</c>, which is what a mod patches it by.</summary>
    public required NamespacedId Id { get; init; }

    /// <summary>The pack, file and line the wording was written on: where a line on screen came from.</summary>
    public required ContentLocation Where { get; init; }

    /// <summary>The text this words, which is what a widget asks for.</summary>
    public required NamespacedId Text { get; init; }

    /// <summary>The language of this wording. The load has a language of this code.</summary>
    public required string Language { get; init; }

    /// <summary>The wording as the pack wrote it, braces and all.</summary>
    public required string Value { get; init; }
}
