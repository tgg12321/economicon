// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module that registers the def types it is handed and nothing else, so a test can build a
/// registry of def types no real module declares: registries are only built from modules.
/// </summary>
internal sealed class DefTypesOnlyModule(Action<DefTypeRegistry> registers) : IModule
{
    public NamespacedId Id { get; } = new("deftypes:only");

    public ModuleVersion Version { get; } = new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; } = [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes) => registers(defTypes);
}
