// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The real gate, run on a copy of the repo whose Economicon.Core has a changed public API and an untouched
/// golden file. One copy serves every case: each case puts its change back before it ends.
/// </summary>
[Category("Slow")]
public class PublicApiGateTests
{
    private const string EngineInfo = "src/Economicon.Core/EngineInfo.cs";
    private const string SimTier = "src/Economicon.Core/SimTier.cs";

    private const string NameConstant = "    public const string Name";
    private const string ProbeAndNameConstants = "    public const int Probe = 7;\n\n" + NameConstant;

    // SimTier.A is the one public member nothing in the repo compiles against yet: without it the build still
    // passes, so what fails is the golden test.
    private const string TierL = "    L,";
    private const string TiersLAndA = TierL + "\n\n"
        + "    /// <summary>Authority: identical across runs and thread counts on the same binary and CPU family.</summary>\n"
        + "    A,";

    private const string TierA = "    A,";
    private const string TierAWithAnotherValue = "    A = 2,";

    private const string GoldenTest = "EconomiconCore_PublicApi_MatchesTheGoldenFile";

    private RepoCopy _repo;

    [OneTimeSetUp]
    public async Task CopyTheRepo() => _repo = await RepoCopy.CreateAsync();

    [OneTimeTearDown]
    public void RemoveTheCopy() => _repo.Dispose();

    // The gate prints the listing the golden test received and the golden file's, so it names the member
    // whichever of the two holds it.
    [TestCase(EngineInfo, NameConstant, ProbeAndNameConstants, "public const System.Int32 Probe = 7",
        TestName = "{m}(a constant added to EngineInfo)")]
    [TestCase(SimTier, TiersLAndA, TierL, "public const Economicon.Core.SimTier A = 1",
        TestName = "{m}(SimTier.A removed)")]
    [TestCase(SimTier, TierA, TierAWithAnotherValue, "public const Economicon.Core.SimTier A = 2",
        TestName = "{m}(SimTier.A given another value)")]
    public async Task Check_WithAPublicApiChangeAndTheGoldenFileUntouched_IsRedNamingTheMemberUntilItIsReverted(
        string file, string original, string changed, string member)
    {
        _repo.Replace(file, original, changed);
        var withTheChange = await _repo.CheckAsync();
        _repo.Replace(file, changed, original);
        var reverted = await _repo.CheckAsync();

        Assert.Multiple(() =>
        {
            Assert.That(withTheChange.ExitCode, Is.EqualTo(1), withTheChange.Output);
            Assert.That(withTheChange.Output, Does.Contain(GoldenTest).And.Contain(member));
            Assert.That(reverted.ExitCode, Is.Zero, reverted.Output);
        });
    }
}
