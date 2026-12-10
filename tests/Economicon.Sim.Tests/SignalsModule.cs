// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with one sim event type and whatever systems the test hands it: the smallest pack that publishes
/// or reads an event. It registers them through the calls a mod uses.
/// </summary>
/// <param name="id">The module's own ID.</param>
/// <param name="systems">The systems the test wants, given the event type as the world holds it.</param>
/// <param name="type">The ID of the event type.</param>
/// <param name="registers">
/// False for a module that only names the type another module registers, as a reader outside the publishing
/// pack does.
/// </param>
/// <param name="outbound">
/// True for a module that registers the type as one whose events the host also reads after each tick.
/// </param>
internal sealed class SignalsModule(
    string id,
    Func<WorldEvent<Signal>, SystemDeclaration[]> systems,
    string type = SignalsModule.Posted,
    bool registers = true,
    bool outbound = false) : IModule
{
    /// <summary>The ID of the event type the test modules publish and read.</summary>
    internal const string Posted = "a:posted";

    public NamespacedId Id { get; } = new(id);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; init; } = [];

    /// <summary>The event type as the world built last holds it.</summary>
    internal WorldEvent<Signal>? Made { get; private set; }

    public void Register(ModuleBuilder builder)
    {
        var posted = registers
            ? Registered(builder, new NamespacedId(type))
            : builder.GetEventType<Signal>(new NamespacedId(type));

        Made = posted;
        foreach (var system in systems(posted))
        {
            builder.AddSystem(system);
        }
    }

    private WorldEvent<Signal> Registered(ModuleBuilder builder, NamespacedId id) =>
        outbound ? builder.AddOutboundEventType<Signal>(id) : builder.AddEventType<Signal>(id);
}
