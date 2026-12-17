// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

// Which of the scenarios handed in a pass measures: the suite's own, narrowed by --only.
internal static partial class BenchCommand
{
    private static List<BenchmarkScenario> ScenariosOfTheSuite(string suite, ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var ofTheSuite = new List<BenchmarkScenario>();
        foreach (var scenario in scenarios)
        {
            if (string.Equals(SuiteOf(scenario), suite, StringComparison.Ordinal))
            {
                ofTheSuite.Add(scenario);
            }
        }

        return ofTheSuite;
    }

    // Validate every name before reading the host or measuring: a typo must never turn into an empty pass.
    private static List<BenchmarkScenario>? SelectedScenarios(
        string[] only, List<BenchmarkScenario> ofTheSuite, TextWriter error)
    {
        if (only.Length == 0)
        {
            return ofTheSuite;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var scenario in ofTheSuite)
        {
            names.Add(scenario.Name);
        }

        foreach (var name in only)
        {
            if (!names.Contains(name))
            {
                var available = string.Join(", ", ofTheSuite.ConvertAll(scenario => scenario.Name));
                error.WriteLine($"Unknown scenario '{name}'. Scenarios: {available}");
                return null;
            }
        }

        // Preserve suite order and measure repeated selections once, so reports keep unique scenario names.
        var selected = new List<BenchmarkScenario>();
        var requested = new HashSet<string>(only, StringComparer.Ordinal);
        foreach (var scenario in ofTheSuite)
        {
            if (requested.Contains(scenario.Name))
            {
                selected.Add(scenario);
            }
        }

        return selected;
    }

    // A suite is a pack: the part of a scenario's pack:name before the colon, which BenchmarkScenario has
    // already checked is there.
    private static string SuiteOf(BenchmarkScenario scenario) => scenario.Name[..scenario.Name.IndexOf(':')];

    private static string SuiteNames(ReadOnlySpan<BenchmarkScenario> scenarios)
    {
        var suites = new List<string>();
        foreach (var scenario in scenarios)
        {
            var suite = SuiteOf(scenario);
            if (!suites.Contains(suite, StringComparer.Ordinal))
            {
                suites.Add(suite);
            }
        }

        return suites.Count == 0 ? "none" : string.Join(", ", suites);
    }
}
