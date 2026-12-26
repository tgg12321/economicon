// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// How a parent tells an econ it starts to measure a whole suite in the process it was started in, however
/// many scenarios the suite holds, instead of one child per scenario (<see cref="EconLaunch.OfThisBuild"/>).
/// <c>econ bench --against &lt;commit&gt;</c> starts both builds' passes with it, so a comparison measures two
/// builds the same way (<see cref="BenchPass"/>).
/// </summary>
/// <remarks>
/// An environment variable and not an option of the verb, because the build being judged against may be of
/// any commit: one built before scenarios were measured in children of their own would refuse an option it
/// does not know and measure nothing at all, while a variable it never reads costs it nothing. That is what
/// keeps a comparison against an older commit working and both of its builds measured alike
/// (work/speed-test-isolation/questions.md, A2).
/// </remarks>
internal static class BenchInOneProcess
{
    /// <summary>The variable's name, which is what a parent sets and a child reads.</summary>
    internal const string Variable = "ECONOMICON_BENCH_IN_ONE_PROCESS";

    /// <summary>Whether this process was started by a parent that asked it to measure in one process.</summary>
    internal static bool Asked() =>
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable));
}
