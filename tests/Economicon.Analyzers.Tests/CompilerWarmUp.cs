// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Runs every rule over one throwaway source before any test does. The costs this pays are the compiler being
/// loaded and jitted rather than anything a rule does, and each is paid once per process: creating the first
/// compilation, reading the engine's metadata to find the tier stamp, starting the compiler's analyzer driver,
/// and binding a document's semantic model. Measured on the owner's PC they are about 450 ms, 190 ms, 520 ms
/// and 400 ms; every compilation after them is a few milliseconds. Paid here they belong to the harness, so no
/// test carries them and none of them can push a fast test over the gate's one-second limit on a cold or
/// loaded machine - which a rule's first run did on ubuntu-latest in CI run 48255320934 before this ran every
/// rule rather than one.
/// </summary>
[SetUpFixture]
public class CompilerWarmUp
{
    // Stamped and breaking every rule there is, so the warm-up walks the whole path a test walks: the stamp is
    // read, the analyzer driver starts, the semantic model binds and a diagnostic is reported by each rule.
    // It is written in the shapes the tests use - a struct with a conversion operator, a property, a local, a
    // cast, arithmetic, a switch expression, an await - because the compiler jits a binder for each kind of
    // construct the first time it meets one, and a kind left out of here is paid by whichever test meets it
    // first - a call, a method handed on as a delegate and a semantic model of its own among them.
    private const string BreaksEveryRule = """
        namespace WarmUp;

        internal readonly struct Rate
        {
            private readonly double _raw;

            internal Rate(double raw) => _raw = raw;

            internal double Raw { get; }

            public static explicit operator double(Rate value) => value._raw / 2.0;

            internal static async System.Threading.Tasks.Task Nothing() =>
                await System.Threading.Tasks.Task.Yield();

            internal string Show(string text) =>
                $"{_raw} {text.ToUpper()} {string.Compare(text, "a")}"
                + new System.Globalization.CultureInfo("de-DE").Name
                + System.StringComparison.CurrentCulture.ToString();

            internal long Walk(System.Collections.Generic.Dictionary<string, long> holdings)
            {
                long total = 0;
                foreach (var holding in holdings)
                {
                    total += holding.Value;
                }

                return total;
            }

            internal long Scale(long amount)
            {
                var rate = (double)this;
                System.Func<int> hash = "good".GetHashCode;

                return (long)(amount * rate) + (amount switch { 0 => 1L, _ => 2L })
                    + "good".GetHashCode() + hash();
            }
        }
        """;

    // Every rule this assembly ships. A new rule belongs here as well as in AnalyzerReleases.Unshipped.md:
    // one left out is a fast test over the gate's limit on the first machine slower than this one, which is
    // not a failure anyone can read. The list is written out rather than found by reflection because walking
    // an assembly's types is not safe under trimming, which these settings hold every project to.
    private static readonly DiagnosticAnalyzer[] EveryRule =
    [
        new FloatingPointInTierLAnalyzer(),
        new UnorderedEnumerationAnalyzer(),
        new AsyncInSimCodeAnalyzer(),
        new HashCodeInSimLogicAnalyzer(),
        new CultureDependentTextAnalyzer(),
        new MutableStaticStateAnalyzer(),
    ];

    [OneTimeSetUp]
    public void RunEveryRuleOnce()
    {
        foreach (var rule in EveryRule)
        {
            ReportedByRule.Over(rule, BreaksEveryRule, tier: "L");
        }
    }
}
