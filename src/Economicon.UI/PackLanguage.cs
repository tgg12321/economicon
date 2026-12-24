// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.UI;

/// <summary>One language a load's packs declared, checked: its def ID, where it was written, and its code.</summary>
public sealed record PackLanguage
{
    /// <summary>The def's own <c>pack:name</c>, which is what a mod patches it by.</summary>
    public required NamespacedId Id { get; init; }

    /// <summary>The pack, file and line the language was written on, for a message about it.</summary>
    public required ContentLocation Where { get; init; }

    /// <summary>The code a wording names this language by.</summary>
    public required string Code { get; init; }

    /// <summary>Whether this def named itself the language every text falls back to.</summary>
    public bool IsDefault { get; init; }
}
