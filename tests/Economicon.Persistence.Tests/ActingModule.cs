// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module whose one system does what the test handed it with the context it was run with, and which brings
/// a sim event type so the test can publish one: how a test asks for a snapshot from inside a running tick.
/// </summary>
internal sealed class ActingModule : IModule
{
    /// <summary>The ID of the module's system, which a refusal during its run names.</summary>
    internal const string ActingId = "b:acting";

    private readonly ContextSystem.Act _act;
    private readonly NamespacedId[] _writes;

    internal ActingModule(ContextSystem.Act act, params NamespacedId[] writes)
    {
        _act = act;
        _writes = writes;
    }

    public NamespacedId Id { get; } = new("b:actor");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The sim event type the module's system can publish, for the world built last.</summary>
    internal WorldEvent<long> Signal { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Signal = builder.AddEventType<long>(new NamespacedId("b:signal"));
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(ActingId), SystemPhase.Update, new ContextSystem(_act))
        {
            Writes = _writes,
        });
    }
}
