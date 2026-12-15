// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// A <see cref="ContentError"/> on a path that can only report by throwing, carried whole so the catcher
/// still has the pack, the file and the kind rather than a sentence. Loading a pack reports its faults as
/// values (<see cref="PackOpenResult"/>, <see cref="PackFileResult"/>); only a caller the engine reaches
/// through a delegate it does not own, such as the renderer's art source, has nowhere to put one.
/// </summary>
public sealed class ContentException(ContentError error)
    : Exception(error.Message)
{
    /// <summary>What was wrong, with the pack and file it was wrong in.</summary>
    public ContentError Error => error;
}
