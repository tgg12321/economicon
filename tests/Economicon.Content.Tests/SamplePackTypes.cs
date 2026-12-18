// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// The def types the sample base pack's files are written against: the pack's own, and the engine's
/// world-settings type, which its files hold too since the engine's numbers for a world became a def
/// (work/m3-world-content/progress.md, T4). A game arranges it the same way, naming the engine's module
/// beside its own.
/// </summary>
internal static class SamplePackTypes
{
    internal static void Register(DefTypeRegistry registry)
    {
        BasePack.Register(registry);
        new EngineDefsModule().RegisterDefTypes(registry);
    }

    /// <summary>
    /// The rule values those same modules register, which a rule in the pack's files - or in a mod over it -
    /// may name. A load checks every rule against this, so content naming one of them loads without fault.
    /// </summary>
    internal static RuleValueCatalogue Values() =>
        ModuleRuleValues.Of(new SampleModule(), new EngineDefsModule());
}
