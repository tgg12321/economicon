// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The step of loading that found a fault. A later step runs only when the earlier ones found nothing, so no
/// error is ever a follow-on of another (design section 7).
/// </summary>
public enum ContentStage
{
    /// <summary>No stage: the default value.</summary>
    None = 0,

    /// <summary>Reading what a pack holds: its archive, its files, its manifest and their text.</summary>
    Reading = 1,

    /// <summary>
    /// Putting the packs in load order: what each pack depends on, which game versions it works with and
    /// the player's own order. It runs only when reading found no fault, because a pack whose manifest
    /// could not be read has no known ID for another pack to depend on.
    /// </summary>
    Ordering = 2,
}
