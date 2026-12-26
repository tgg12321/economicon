// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Quality.Tests;

/// <summary>
/// The machine these tests run on, in the words the things they read and write are named by: its trail,
/// which is the system and the architecture CI's file names are built from, what a capture or a stored
/// reference of one sample variant is called on it (<c>.github/sample-capture.ps1</c>), and the system a
/// build for it is packed for. The names are what the downloadable evidence and the committed references are
/// read by, so the tests spell them out rather than asking the helpers.
/// </summary>
internal static class ThisMachine
{
    /// <summary>System and architecture, the two words every capture and reference name carries.</summary>
    public static string Trail { get; } = $"{System()}-{Architecture()}";

    /// <summary>
    /// The system a build for this machine is packed for, as the packing step names it
    /// (<c>quality/Economicon.Pack.targets</c>, <c>EconomiconPackSystem</c>). A test that packs a build and
    /// then starts it has to pack for this machine: a build for another system is a file the operating
    /// system refuses to run.
    /// </summary>
    public static string PackedSystem { get; } = ThePackedSystem();

    /// <summary>What a program called <paramref name="name"/> is called once packed for this machine.</summary>
    public static string ProgramNamed(string name) => OperatingSystem.IsWindows() ? $"{name}.exe" : name;

    /// <summary>What this machine's capture or reference of <paramref name="variant"/> is called.</summary>
    public static string SampleNamed(string variant) => $"sample-{Trail}-{variant}";

    /// <summary>What this machine's capture of <paramref name="variant"/> from the named build is called.</summary>
    public static string SampleNamed(string variant, string build) => $"sample-{Trail}-{build}-{variant}";

    private static string System() =>
        OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";

    private static string Architecture() => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    // The three the release job packs for (.github/ci-machines.ps1) and the engine has a native library for,
    // and no others: a machine outside them has no release build to prove anything with, and says so here
    // rather than packing for a system it cannot start.
    private static string ThePackedSystem() => Trail switch
    {
        "windows-x64" => "win-x64",
        "linux-x64" => "linux-x64",
        "macos-arm64" => "osx-arm64",
        _ => throw new PlatformNotSupportedException(
            $"Release builds are packed for win-x64, linux-x64 and osx-arm64, and this is {Trail}."),
    };
}
