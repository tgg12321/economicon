// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// <c>econ rules samples</c>: the generated sample rules compiled and evaluated by the binary itself, so the
/// fingerprint the tests hold can be read off any build of <c>econ</c>, a NativeAOT one included.
/// </summary>
public class RulesCommandTests
{
    // Design section 9: 2 a usage error.
    private const int UsageError = 2;

    // Slow: 10,000 rules parsed, checked, compiled and evaluated is most of a second of a Debug build.
    [Test]
    [Category("Slow")]
    public void RulesSamplesJson_ExitsZero_AndWritesTheFingerprintTheTestsHoldAsOneJsonObject()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["rules", "samples", "--json"], output, error);

        // The whole line is compared, and it ends with a line feed on every platform: the NativeAOT job
        // compares this output byte for byte with the JIT build's, and looks in it for the fingerprint
        // RuleSamplesTests holds every row's bits to.
        var expected = FormattableString.Invariant(
            $$"""{"samples":10000,"rows":82800,"rowsThatFail":23676,"fingerprint":"0x{{RuleSamplesTests.RecordedFingerprint:X16}}"}""")
            + "\n";
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(expected));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [Test]
    [Category("Slow")]
    public void RulesSamples_WithoutJson_ExitsZero_AndWritesTextForAPerson()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["rules", "samples"], output, error);

        var expected = FormattableString.Invariant(
            $"10000 sample rules over 82800 rows, 23676 of them abandoned: fingerprint 0x{RuleSamplesTests.RecordedFingerprint:X16}")
            + output.NewLine;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.Zero);
            Assert.That(output.ToString(), Is.EqualTo(expected));
            Assert.That(error.ToString(), Is.Empty);
        });
    }

    [TestCase("rules")]
    [TestCase("rules", "nosuch")]
    [TestCase("rules", "samples", "--xml")]
    public void Rules_AnythingButSamples_IsAUsageErrorThatSaysWhatItTakes(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments, output, error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(
                error.ToString(),
                Is.EqualTo($"Usage: econ rules samples [--json]. Got: econ {string.Join(' ', arguments)}" + error.NewLine));
            Assert.That(output.ToString(), Is.Empty);
        });
    }
}
