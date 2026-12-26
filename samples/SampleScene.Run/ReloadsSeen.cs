// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleScene.Run;

/// <summary>
/// What a run's content reloads came to, as the report says them: how many edits to its pack folders the
/// engine's driver recorded, whatever became of each, and why the world is still running on the content it
/// had where the last of them never came into use. An agent reads both without a window being opened
/// (.claude/rules/visibility.md). Nothing at all for a run that watched no folder, which is every run with
/// mod-development mode off.
/// </summary>
/// <param name="Recorded">How many reloads the run has had, counting those the driver no longer holds.</param>
/// <param name="WhyTheWorldKeptItsContent">
/// The engine's own words for what it would not make a reload for, or null where the world is on what was
/// last saved.
/// </param>
/// <param name="Presentation">
/// What the saves came to on the presentation side, as the engine's own report writes it: the saves seen, the
/// reads they started, the reads that reached the screen, the pack, file and line of the last refused one and
/// the look and wording in use. Written as JSON by the engine and carried whole, or null for a run that
/// watched no folder.
/// </param>
internal readonly record struct ReloadsSeen(
    long Recorded, string? WhyTheWorldKeptItsContent, string? Presentation);
