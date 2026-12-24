// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// What kind of value a player setting holds. A mod declares settings of these kinds, never a kind of its
/// own: a kind is a mechanism the engine reads, writes and shows, so the set is the engine's and closed
/// (design section 10).
/// </summary>
internal enum SettingKind
{
    /// <summary>A whole number between a lowest and a highest value: a display, a scale, a volume.</summary>
    Whole,

    /// <summary>One of a declared list of options: a window mode, a language.</summary>
    Choice,
}
