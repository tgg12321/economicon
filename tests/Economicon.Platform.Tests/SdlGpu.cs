// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform.Tests;

internal static class SdlGpu
{
    /// <summary>The names SDL gives its GPU backends (the name of each bootstrap in SDL's src/gpu).</summary>
    public static readonly string[] Backends = ["direct3d12", "vulkan", "metal"];

    /// <summary>
    /// The backends the SDL in use compiled in for the system the tests run on, in the order of its own
    /// table: SDL 3.5.0 holds them private, metal, direct3d12, vulkan, and compiles Direct3D 12 on Windows,
    /// Metal on Apple, Vulkan wherever it has a video driver, and the private backend in no public build
    /// (work/gpu-driver-choice/progress.md, T1).
    /// </summary>
    public static string[] BackendsOfThisSystem =>
        OperatingSystem.IsWindows() ? ["direct3d12", "vulkan"]
        : OperatingSystem.IsMacOS() ? ["metal", "vulkan"]
        : ["vulkan"];

    /// <summary>
    /// The drivers the engine itself names at start-up on the system the tests run on, in the order it tries
    /// them: Direct3D 12 then Vulkan on Windows, and nothing at all elsewhere, where SDL's own pick stands
    /// (goal.md, *Done when*).
    /// </summary>
    public static string?[] OrderTheEngineNames =>
        OperatingSystem.IsWindows() ? ["direct3d12", "vulkan"] : [null];
}
