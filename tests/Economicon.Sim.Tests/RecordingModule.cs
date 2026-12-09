// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module that writes its own ID into a shared list when it registers, so a test can read back the order
/// <see cref="WorldBuilder"/> called the modules in and how often it called each.
/// </summary>
internal sealed class RecordingModule : IModule
{
    private readonly List<NamespacedId> _registered;

    public RecordingModule(string id, List<NamespacedId> registered, params string[] dependsOn)
    {
        Id = new NamespacedId(id);
        _registered = registered;
        var dependencies = new NamespacedId[dependsOn.Length];
        for (var i = 0; i < dependsOn.Length; i++)
        {
            dependencies[i] = new NamespacedId(dependsOn[i]);
        }

        DependsOn = dependencies;
    }

    public NamespacedId Id { get; }

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; }

    /// <summary>How many times <see cref="Register"/> has run, so a test can show it ran exactly once.</summary>
    public int RegisterCalls { get; private set; }

    /// <summary>The ID the builder said was registering, read back by the test that checks it.</summary>
    public NamespacedId RegisteringModule { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        RegisterCalls++;
        RegisteringModule = builder.Module;
        _registered.Add(Id);
    }
}
