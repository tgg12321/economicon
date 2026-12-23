// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The lines <c>.github/sample-fingerprints.ps1</c> appends to every machine's fingerprint file, named in
/// one place: the script writes them, the comparing job is told to require them, and the tests of the
/// script, the comparison and the workflow all hold them to the same names.
/// </summary>
internal static class SampleFingerprintLines
{
    public const string BasePack = "samples:base-pack";

    public const string BasePackAndDataMod = "samples:base-pack-and-data-mod";

    /// <summary>
    /// The committed pack that carries a mod's code, whose line carries the hash of every file of it whose
    /// bytes became an assembly: the part of a fingerprint that is new to a pack with code in it, and the
    /// one the comparison would otherwise never see a pack folder's version of
    /// (work/m6-code-fingerprint/goal.md, *Done when*, "The same file gives the same fingerprint").
    /// </summary>
    public const string CodePack = "testmods:code-pack";

    /// <summary>Every name as compare-trails.ps1 takes them: one comma-separated -Required string.</summary>
    public const string Required = BasePack + "," + BasePackAndDataMod + "," + CodePack;
}
