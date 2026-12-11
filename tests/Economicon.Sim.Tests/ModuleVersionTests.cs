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

    // A scenario, a replay and a save all name their modules by ID and version as text, so the text a version
    // is written as has to come back as that same version and nothing else.
    [TestCase("1.2.3", 1, 2, 3)]
    [TestCase("0.0.0", 0, 0, 0)]
    [TestCase("2.1.0", 2, 1, 0)]
    [TestCase("2147483647.0.10", 2147483647, 0, 10)]
    public void TryParse_OfThreeNumbers_ReadsThemInOrder(string text, int major, int minor, int patch)
    {
        var read = ModuleVersion.TryParse(text, out var version);

        Assert.That((read, version), Is.EqualTo((true, new ModuleVersion(major, minor, patch))));
    }

    // Anything but the one spelling is refused, so two texts can never name one version: a version with a
    // part missing or one too many, a negative or signed part, a part that is not digits, a part padded with
    // zeros, a part over what an int holds, or space around any of it.
    [TestCase("")]
    [TestCase("1")]
    [TestCase("1.2")]
    [TestCase("1.2.3.4")]
    [TestCase("1.2.")]
    [TestCase(".2.3")]
    [TestCase("1..3")]
    [TestCase("-1.2.3")]
    [TestCase("1.-2.3")]
    [TestCase("+1.2.3")]
    [TestCase("1.2.x")]
    [TestCase("1.02.3")]
    [TestCase("01.2.3")]
    [TestCase("2147483648.0.0")]
    [TestCase(" 1.2.3")]
    [TestCase("1.2.3 ")]
    [TestCase("1,2,3")]
    public void TryParse_OfTextThatIsNotThreeNumbers_RefusesIt(string text)
    {
        var read = ModuleVersion.TryParse(text, out var version);

        Assert.That((read, version), Is.EqualTo((false, default(ModuleVersion))));
    }

    [Test]
    public void TryParse_OfWhatToStringWrote_IsTheSameVersion()
    {
        var version = new ModuleVersion(4, 11, 206);

        var read = ModuleVersion.TryParse(version.ToString(), out var back);

        Assert.That((read, back), Is.EqualTo((true, version)));
    }
}
