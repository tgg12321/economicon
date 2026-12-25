// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// One sound that is not playing and why, as the mixer remembers it: a game and an agent read these to see
/// what a run asked for and did not get, with no window and nobody listening
/// (work/engine-audio/progress.md, T4).
/// </summary>
/// <param name="Cause">Which of the three things went wrong.</param>
/// <param name="Sound">The sound it was about, or no ID at all for samples that came from no pack.</param>
/// <param name="Reason">
/// What to do about it, in a sentence. A refusal the frame thread records carries a sentence that was
/// already written, never one built for the occasion: a frame allocates nothing.
/// </param>
public readonly record struct SoundRefusal(SoundRefused Cause, NamespacedId Sound, string Reason);
