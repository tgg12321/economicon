// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Design section 5: simulation code is never <c>async</c>. Which thread resumes a continuation, and when,
/// is not the same on every machine, so a tick that awaits is a tick that can differ between PCs.
/// </summary>
public class AsyncInSimCodeAnalyzerTests
{
    private const string AnAsyncMethod = """
        using System.Threading.Tasks;

        namespace Scratch;

        public static class Ledger
        {
            public static async Task<long> Settle(long amount)
            {
                await Task.Yield();
                return amount;
            }
        }
        """;

    private const string TheSameWorkSynchronously = """
        namespace Scratch;

        public static class Ledger
        {
            public static long Settle(long amount) => amount;
        }
        """;

    [TestCase("L")]
    [TestCase("A")]
    public void Over_AnAsyncMethodInASimAssembly_IsReported(string tier)
    {
        var reported = ReportedByRule.IdsOver(new AsyncInSimCodeAnalyzer(), AnAsyncMethod, tier);

        Assert.That(reported.Single(), Is.EqualTo("ECON0103"));
    }

    [Test]
    public void Over_AnAsyncMethodInASimAssembly_NamesTheMethodTheTierAndWhatToDoInstead()
    {
        var reported = ReportedByRule.Over(new AsyncInSimCodeAnalyzer(), AnAsyncMethod, tier: "L");

        Assert.That(
            reported.Single().GetMessage(),
            Is.EqualTo(
                "'Settle' is declared async, which a tier L simulation assembly must not be: which thread "
                + "resumes a continuation, and when, is not the same on every machine. Do the work in the "
                + "tick, or hand it to a background job and apply its result at a tick boundary."));
    }

    [Test]
    public void Over_AnAsyncMethodInASimAssembly_PointsAtTheAsyncKeyword()
    {
        var reported = ReportedByRule.Over(new AsyncInSimCodeAnalyzer(), AnAsyncMethod, tier: "L");

        Assert.That(
            reported.Single().Location.SourceTree!.GetText().ToString(reported.Single().Location.SourceSpan),
            Is.EqualTo("async"));
    }

    [Test]
    public void Over_TheSameWorkWrittenSynchronously_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(
            new AsyncInSimCodeAnalyzer(), TheSameWorkSynchronously, tier: "L");

        Assert.That(reported, Is.Empty);
    }

    [Test]
    public void Over_AnAsyncMethodInAnAssemblyWithNoTier_IsNotReported()
    {
        var reported = ReportedByRule.IdsOver(new AsyncInSimCodeAnalyzer(), AnAsyncMethod, tier: null);

        Assert.That(reported, Is.Empty);
    }

    [TestCase("async System.Threading.Tasks.Task Pay() { await System.Threading.Tasks.Task.Yield(); }", "'Pay'")]
    [TestCase(
        "System.Action Pay() => async () => await System.Threading.Tasks.Task.Yield();", "a lambda")]
    [TestCase(
        "System.Action Pay() => async delegate { await System.Threading.Tasks.Task.Yield(); };",
        "an anonymous method")]
    public void Over_EveryPlaceAsyncCanBeWritten_IsReportedNamingIt(string member, string named)
    {
        var source = $$"""
            namespace Scratch;

            public class Ledger
            {
                public {{member}}
            }
            """;

        var reported = ReportedByRule.Over(new AsyncInSimCodeAnalyzer(), source, tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith($"{named} is declared async"));
    }

    [Test]
    public void Over_AnAsyncLocalFunction_IsReportedNamingIt()
    {
        const string source = """
            namespace Scratch;

            public static class Ledger
            {
                public static void Tick()
                {
                    async System.Threading.Tasks.Task Settle()
                    {
                        await System.Threading.Tasks.Task.Yield();
                    }

                    Settle().Wait();
                }
            }
            """;

        var reported = ReportedByRule.Over(new AsyncInSimCodeAnalyzer(), source, tier: "L");

        Assert.That(reported.Single().GetMessage(), Does.StartWith("'Settle' is declared async"));
    }
}
