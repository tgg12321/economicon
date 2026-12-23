// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Quality.Tests;

/// <summary>
/// The machine these tests run on, in the words CI's file names are built from: its trail, which is the
/// system and the architecture, and what a capture or a stored reference of one sample variant is called on
/// it (<c>.github/sample-capture.ps1</c>). The names are what the downloadable evidence and the committed
/// references are read by, so the tests spell them out rather than asking the helpers.
/// </summary>
internal static class ThisMachine
{
    /// <summary>System and architecture, the two words every capture and reference name carries.</summary>
    public static string Trail { get; } = $"{System()}-{Architecture()}";

    /// <summary>What this machine's capture or reference of <paramref name="variant"/> is called.</summary>
    public static string SampleNamed(string variant) => $"sample-{Trail}-{variant}";

    /// <summary>What this machine's capture of <paramref name="variant"/> from the named build is called.</summary>
    public static string SampleNamed(string variant, string build) => $"sample-{Trail}-{build}-{variant}";

    private static string System() =>
        OperatingSystem.IsWindows() ? "windows" : OperatingSystem.IsMacOS() ? "macos" : "linux";

    private static string Architecture() => RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();
}
