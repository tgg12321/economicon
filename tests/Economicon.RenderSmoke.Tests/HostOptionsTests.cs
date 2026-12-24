// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.RenderSmoke.Tests;

[TestFixture]
public sealed class HostOptionsTests
{
    [Test]
    public void Parse_WithNothingAsked_LeavesControlOff()
    {
        var options = HostOptions.Parse([]);

        Assert.Multiple(() =>
        {
            Assert.That(options?.ControlFolder, Is.Null);
            Assert.That(options?.Visible, Is.False);
        });
    }

    [Test]
    public void Parse_WithAControlFolder_ServesFromIt()
    {
        var options = HostOptions.Parse(["--visible", "--control", "runs/host-check"]);

        Assert.Multiple(() =>
        {
            Assert.That(options?.ControlFolder, Is.EqualTo("runs/host-check"));
            Assert.That(options?.Visible, Is.True);
        });
    }

    [TestCase("--control")]
    [TestCase("--control", " ")]
    [TestCase("--report", "x.json")]
    [TestCase("--visible", "--nonsense")]
    public void Parse_WithALineItDoesNotOffer_GivesNothing(params string[] args) =>
        Assert.That(HostOptions.Parse(args), Is.Null);
}
