// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Analyzers.Tests;

/// <summary>
/// Runs one rule over one throwaway source before any test does. Three costs in this suite are paid once per
/// process and are the compiler being loaded and jitted rather than anything a rule does: creating the first
/// compilation, reading the engine's metadata to find the tier stamp, and starting the compiler's analyzer
/// driver. Measured on the owner's PC they are about 450 ms, 190 ms and 520 ms; every compilation after them
/// is a few milliseconds. Paid here they belong to the harness, so no test carries them and none of them can
/// push a fast test over the gate's one-second limit on a cold or loaded machine.
/// </summary>
[SetUpFixture]
public class CompilerWarmUp
{
    // Stamped and breaking a rule, so the warm-up walks the whole path a test walks: the stamp is read, the
    // analyzer driver starts and a diagnostic is reported.
    private const string OneAsyncMethod = """
        namespace WarmUp;

        internal static class Empty
        {
            internal static async System.Threading.Tasks.Task Nothing() =>
                await System.Threading.Tasks.Task.Yield();
        }
        """;

    [OneTimeSetUp]
    public void RunOneRuleOnce() =>
        ReportedByRule.Over(new AsyncInSimCodeAnalyzer(), OneAsyncMethod, tier: "L");
}
