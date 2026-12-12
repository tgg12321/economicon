// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class EngineInfoTests
{
    [Test]
    public void ContractVersion_IsNonNegative() => Assert.That(EngineInfo.ContractVersion, Is.GreaterThanOrEqualTo(0));

    // A replay records this number and is refused on a build whose number differs
    // (work/m2-replays/progress.md, T2). It is pinned here so that raising it is a deliberate change to this
    // test as well, made together with re-recording the replay goldens the raise makes stale.
    [Test]
    public void SimulationVersion_IsTheNumberThisBuildRecordsInEveryReplay() =>
        Assert.That(EngineInfo.SimulationVersion, Is.EqualTo(1));
}
