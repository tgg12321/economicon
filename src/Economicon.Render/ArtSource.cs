// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Render;

/// <summary>
/// Where a renderer reads art: given a <c>pack:name</c> ID, the PNG file the packs loaded for this run hold
/// under it. Called on the renderer's loading thread, never on the thread running frames, so it may read from
/// disc. Throw to say the ID is not there or cannot be read: the texture is then left failed, with the message
/// on it and in the log.
/// </summary>
public delegate ArtFile ArtSource(NamespacedId id);
