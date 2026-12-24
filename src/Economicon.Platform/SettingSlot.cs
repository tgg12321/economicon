// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Core;

namespace Economicon.Platform;

/// <summary>
/// One declared player setting: what the engine, the game or a mod declared it as, and the row its value
/// lives in. Both kinds hold their value as a <see cref="long"/> - a whole setting its number, a choice the
/// index of the chosen option - so one column of values serves both and a read is an index and never a
/// lookup by text.
/// </summary>
internal sealed class SettingSlot
{
    internal required NamespacedId Id { get; init; }

    internal required SettingKind Kind { get; init; }

    /// <summary>When a set to this setting reaches whoever reads it.</summary>
    internal required SettingEffect Effect { get; init; }

    /// <summary>The lowest value a set may give it: 0 for a choice, the first option.</summary>
    internal required long Minimum { get; init; }

    /// <summary>The highest value a set may give it: the last option's index for a choice.</summary>
    internal required long Maximum { get; init; }

    internal required long Default { get; init; }

    /// <summary>A choice's options in the order they were declared; empty for a whole setting.</summary>
    internal required ImmutableArray<string> Options { get; init; }

    /// <summary>The row of the registry's values this setting's value lives in.</summary>
    internal required int Row { get; init; }
}
