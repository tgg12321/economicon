// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform.Tests;

internal static class SdlGpu
{
    /// <summary>The names SDL gives its GPU backends (the name of each bootstrap in SDL's src/gpu).</summary>
    public static readonly string[] Backends = ["direct3d12", "vulkan", "metal"];
}
