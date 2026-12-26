// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

[NonParallelizable]
public class EngineSuiteRegistrationTests
{
    [Test]
    public void Scenarios_HaveUniqueNamesAndMatchTheCompleteOrderedRegistrationList()
    {
        using var engine = new EngineSuite();
        var names = engine.Scenarios().Select(scenario => scenario.Name).ToArray();

        Assert.That(names, Is.Unique, "Each scenario must be registered exactly once in EngineSuite.Scenarios().");

        // Pin names rather than invoke private factories: variant helpers require callbacks and budgets,
        // so reflection would need factory-specific arguments. Only descriptions are built; no Start or
        // tick is called. Keep this independent of the per-scenario budget and behavior expectations.
        string[] expected =
        [
            "engine:diag-load",
            "engine:fixed-math",
            "engine:dmath",
            "engine:decimal-math-double",
            "engine:decimal-math-float",
            "engine:rng-draws",
            "engine:entity-ids",
            "engine:schedule-load",
            "engine:hash-load",
            "engine:field-image",
            "engine:serialize-load",
            "engine:pack-order",
            "engine:entity-load",
            "engine:content-read",
            "engine:rules-load",
            "engine:modifier-load",
            "engine:defs-lookup",
            "engine:content-load",
            "engine:patched-content-load",
            "engine:content-fingerprint",
            "engine:jobs-load-1-thread",
            "engine:jobs-load-8-threads",
            "engine:core-load",
            "engine:command-load",
            "engine:reload-under-load",
            "engine:core-load-in-session",
            "engine:core-load-run-report",
            "engine:core-load-served",
            "engine:core-load-replay",
            "engine:core-load-8-worlds-no-diagnostics",
            "engine:core-load-8-worlds-capture-off",
            "engine:core-load-8-worlds-capture-on",
            "engine:core-load-8-worlds-from-content",
            "engine:core-load-4-worlds",
            "engine:peers-load",
            "engine:sweep-load-solo",
            "engine:sweep-load",
            "engine:publish-load-no-view",
            "engine:publish-load",
            "engine:autosave-load",
            "engine:live-query",
            "engine:snapshot-query",
            "engine:watch-load-no-watch",
            "engine:watch-load",
            "engine:save-load", "engine:save-remap",
            "engine-render:sprites-load",
            "engine-render:art-load",
            "engine:core-load-debug-run",
            "engine:core-load-invariants",
            "engine:core-load-invariants-off",
            "engine:table-load",
            "engine:sound-frame",
            "engine:screen-open-under-load",
        "engine:snapshot-diff",
        ];

        Assert.That(names, Is.EqualTo(expected),
            "EngineSuite registration changed: check for scenarios dropped or reordered during a merge. "
            + "When intentionally adding a scenario, register its factory in Scenarios() and update this expected list.");
    }
}
