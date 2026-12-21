// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>Value accepted by a named engine shader input.</summary>
public enum ShaderParameter
{
    /// <summary>Premultiplied RGBA.</summary>
    Colour,

    /// <summary>Texture identified by pack and name.</summary>
    Texture,

    /// <summary>Finite number.</summary>
    Number,
}
