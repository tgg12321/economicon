// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The two lines <c>.github/sample-fingerprints.ps1</c> appends to every machine's fingerprint file, named
/// in one place: the script writes them, the comparing job is told to require them, and the tests of the
/// script, the comparison and the workflow all hold them to the same two names.
/// </summary>
internal static class SampleFingerprintLines
{
    public const string BasePack = "samples:base-pack";

    public const string BasePackAndDataMod = "samples:base-pack-and-data-mod";

    /// <summary>Both names as compare-trails.ps1 takes them: one comma-separated -Required string.</summary>
    public const string Required = BasePack + "," + BasePackAndDataMod;
}
