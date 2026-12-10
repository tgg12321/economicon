// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// One pack in the load order, with the reason it sits where it does - which is what <c>econ content
/// validate</c> and a game's mod screen show a player beside each pack.
/// </summary>
/// <param name="Manifest">The pack's manifest: its ID, version, dependencies and whether it carries code.</param>
/// <param name="Reason">Why the pack sits where it does.</param>
/// <param name="Follows">
/// The ID of the pack it loads after, when <paramref name="Reason"/> is
/// <see cref="PackOrderReason.FollowsDependency"/>; empty otherwise.
/// </param>
public readonly record struct OrderedPack(PackManifest Manifest, PackOrderReason Reason, string Follows);
