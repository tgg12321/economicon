// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Sim;

using NUnit.Framework;

using SampleBasePack;

namespace Mercator.HotReload.Tests;

/// <summary>
/// What a host has in use when it starts: the pack folders read through the loader an initial load uses,
/// which is also what a reload candidate is compared against.
/// </summary>
internal static class LoadedContent
{
    internal static (DefDatabase Defs, CompiledRules Rules) Of(params string[] folders)
    {
        IModule[] modules = [new SampleModule(), new EngineDefsModule()];
        using var packs = PackSet.Open([.. folders]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), WorldSettingsDef.Check);

        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors));
        return (load.Database!, load.Rules);
    }
}
