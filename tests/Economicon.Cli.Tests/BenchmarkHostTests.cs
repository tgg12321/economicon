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
    // are marked with here: the fast gate reads econ as unoptimised and the full gate reads nothing at all
    // (T7's record: the reader is tested in both gates' configurations).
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
    public void OfThisProcess_OnThisMachine_IsThisMachineAndTheMarkOnEconAndTheEngine()
    {
        var host = BenchmarkHost.OfThisProcess();

        Assert.That(host.Machine, Is.EqualTo(Machine.OfThisProcess()));
        Assert.That(host.UnoptimisedAssembly, Is.EqualTo(ThisBuildsUnoptimisedAssembly));
    }
}
