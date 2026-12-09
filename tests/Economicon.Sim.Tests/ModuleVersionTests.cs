// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Sim.Tests;

public class ModuleVersionTests
{
    // M3 hashes the module list with its versions into the content fingerprint, so one version needs one
    // spelling: three numbers, always all three, always invariant digits.
    [Test]
    public void ToString_OfAVersion_IsItsThreeNumbersDotSeparated()
    {
        var version = new ModuleVersion(1, 2, 3);

        Assert.That(version.ToString(), Is.EqualTo("1.2.3"));
    }
}
