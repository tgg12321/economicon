// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The host `econ bench` measures on, as the program that starts a run reads it: this machine, and the
/// assembly whose code the JIT does not optimise (work/m1-measurement/progress.md, T7).
/// </summary>
public class BenchmarkHostTests
{
    // The gate builds the tests and the engine in one configuration, so this is what the engine's assemblies
    // are marked with here: the fast gate reads econ as unoptimised and the full gate reads nothing at all.
    // Every assertion against it is therefore against null in the full gate, which is Release; the project
    // Economicon.Cli.UnoptimisedBuild.Tests holds the one assertion that stands in both (T7, T26).
#if DEBUG
    private const string? ThisBuildsUnoptimisedAssembly = "econ";
#else
    private const string? ThisBuildsUnoptimisedAssembly = null;
#endif

    [Test]
    public void UnoptimisedAmong_AnAssemblyTheRuntimeShipsOptimised_IsNone()
    {
        Assert.That(BenchmarkHost.UnoptimisedAmong(typeof(object)), Is.Null);
    }

    [Test]
    public void UnoptimisedAmong_TheAssembliesOfThisBuild_NamesEconInADebugBuildAndNoneInARelease()
    {
        Assert.That(
            BenchmarkHost.UnoptimisedAmong(typeof(Program), typeof(EngineInfo)),
            Is.EqualTo(ThisBuildsUnoptimisedAssembly));
    }

    [Test]
    public void UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFound()
    {
        // System.Private.CoreLib is always optimised, so the first anchor can never answer and the mark on
        // econ has to be found on the second. A host that mixes configurations - a Release econ over a Debug
        // engine, the mix M0 saw in a game repo - is an input a run reaches, and a reader that stopped at its
        // first anchor would measure unoptimised engine code there without saying so (questions.md, A11).
        // This asserts that on the fast gate's Debug build only; the same assertion for Release is in
        // Economicon.Cli.UnoptimisedBuild.Tests, whose own assembly carries the mark in every configuration.
        Assert.That(
            BenchmarkHost.UnoptimisedAmong(typeof(object), typeof(Program)),
            Is.EqualTo(ThisBuildsUnoptimisedAssembly));
    }

    [Test]
    public void OfThisProcess_OnThisMachine_IsThisMachineAndTheMarkOnEconAndTheEngine()
    {
        var host = BenchmarkHost.OfThisProcess();

        Assert.That(host.Machine, Is.EqualTo(Machine.OfThisProcess()));
        Assert.That(host.UnoptimisedAssembly, Is.EqualTo(ThisBuildsUnoptimisedAssembly));
    }
}
