// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.UnoptimisedBuild.Tests;

/// <summary>
/// The optimizer-mark reader on a host that has an unoptimised assembly in every configuration: this project
/// is built with the optimizer off whatever the gate builds, so its own assembly carries the compiler's mark
/// in the fast gate and in the full one alike (work/m1-measurement/progress.md, T26).
/// </summary>
public class BenchmarkHostTests
{
    [Test]
    public void UnoptimisedAmong_TheMarkOnAnAssemblyAfterTheFirst_IsFoundInEveryConfiguration()
    {
        Assert.That(
            BenchmarkHost.UnoptimisedAmong(typeof(object), typeof(BenchmarkHostTests)),
            Is.EqualTo("Economicon.Cli.UnoptimisedBuild.Tests"));
    }
}
