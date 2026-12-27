// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The real gate, run on a copy of the repo whose Economicon.Core has a changed public API and untouched
/// declared API files (PublicAPI.*.txt). One copy serves every case: each case puts its change back before
/// it ends, and the copy is checked once more when they have all run.
/// </summary>
[Category("Slow")]
public class PublicApiGateTests
{
    private const string EngineInfo = "src/Economicon.Core/EngineInfo.cs";
    private const string SimTier = "src/Economicon.Core/SimTier.cs";

    private const string NameConstant = "    public const string Name";
    private const string ProbeAndNameConstants = "    public const int Probe = 7;\n\n" + NameConstant;

    // SimTier.A is the one public member nothing in the repo compiles against yet: without it the code still
    // compiles, so the gate's only error is the one about the declared API.
    private const string TierL = "    L,";
    private const string TiersLAndA = TierL + "\n\n"
        + "    /// <summary>Authority: identical across runs and thread counts on the same binary and CPU family.</summary>\n"
        + "    A,";

    private const string TierA = "    A,";
    private const string TierAWithAnotherValue = "    A = 2,";

    // The analyzer's two errors: RS0016 for a public symbol the files do not declare, RS0017 for a declared
    // one the code no longer has.
    private const string Undeclared = "error RS0016: Symbol '";
    private const string Missing = "error RS0017: Symbol '";

    private RepoCopy _repo;

    [OneTimeSetUp]
    public async Task CopyTheRepo() => _repo = await RepoCopy.CreateAsync();

    [OneTimeTearDown]
    public void RemoveTheCopy() => _repo.Dispose();

    [TestCase(EngineInfo, NameConstant, ProbeAndNameConstants,
        Undeclared + "const Economicon.Core.EngineInfo.Probe = 7 -> int'",
        TestName = "{m}(a constant added to EngineInfo)")]
    [TestCase(SimTier, TiersLAndA, TierL,
        Missing + "Economicon.Core.SimTier.A = 1 -> Economicon.Core.SimTier'",
        TestName = "{m}(SimTier.A removed)")]
    [TestCase(SimTier, TierA, TierAWithAnotherValue,
        Undeclared + "Economicon.Core.SimTier.A = 2 -> Economicon.Core.SimTier'",
        TestName = "{m}(SimTier.A given another value)")]
    public async Task Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbol(
        string file, string original, string changed, string error)
    {
        CommandResult withTheChange;
        _repo.Replace(file, original, changed);
        try
        {
            withTheChange = await _repo.CheckAsync();
        }
        finally
        {
            _repo.Replace(file, changed, original);
        }

        Assert.Multiple(() =>
        {
            Assert.That(withTheChange.ExitCode, Is.EqualTo(1), withTheChange.Output);
            Assert.That(withTheChange.Output, Does.Contain(error));
        });
    }

    // Last, over the build output the changes left behind. Every case puts back the same files, so checking after
    // each one ran every fast test of the repo three times on one tree. Over the values part of the repo, which
    // builds the whole engine and runs Core's own tests: with every fast test of the repo in it this one check
    // passed 15 minutes on a hosted Windows runner (CI runs 52057189554 and 52062035633), and the other jobs of
    // the same run have run every one of those tests already.
    [Test]
    [DependsOnTest(nameof(Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbol))]
    public async Task Check_AfterEveryPublicApiChangeIsReverted_IsGreen()
    {
        var reverted = await _repo.CheckAsync(".github/gate-values.slnf");

        Assert.That(reverted.ExitCode, Is.Zero, reverted.Output);
    }
}
