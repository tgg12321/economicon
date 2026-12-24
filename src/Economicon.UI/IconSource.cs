// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Where the texture of a themed icon comes from: <see cref="IRenderer.LoadTexture"/> in a hosted game,
/// which reads the picture through the host's art source and gives the same handle for one ID however many
/// styles name it.
/// </summary>
/// <param name="icon">The icon's <c>pack:name</c>, which a style of the theme named.</param>
public delegate ArtTexture IconSource(NamespacedId icon);
