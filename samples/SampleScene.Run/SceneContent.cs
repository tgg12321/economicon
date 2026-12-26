// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;

namespace SampleScene.Run;

/// <summary>
/// What one read of the sample's packs came to: the defs and the compiled rules its world is built on, and
/// the fingerprint of exactly that read. One load serves the world and the look, as a game's own program
/// loads its content once (.claude/rules/moddability.md: the game's own content is a pack).
/// </summary>
/// <param name="Defs">The defs the packs hold, which is what a reload of those folders swaps.</param>
/// <param name="Rules">The rules they compile to, bound to the world's stores as its modules register.</param>
/// <param name="Fingerprint">The fingerprint a save, a replay or a joining client compares.</param>
internal sealed record SceneContent(DefDatabase Defs, CompiledRules Rules, ContentFingerprint Fingerprint);
