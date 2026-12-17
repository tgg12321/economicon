// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

public sealed partial class ModuleBuilder
{
    /// <summary>
    /// Registers one of the module's sim event types under <paramref name="id"/> and hands it back as the
    /// world being built holds it: the module's systems and actions publish through what they get back, and
    /// any other module reaches the same type by its ID (<see cref="GetEventType"/>). Two modules
    /// registering one ID fail the world's load, naming the ID and both modules.
    /// </summary>
    /// <typeparam name="T">
    /// What one event carries: an unmanaged struct, so an event holds no reference into a world.
    /// </typeparam>
    /// <exception cref="ArgumentException">
    /// Another module registered <paramref name="id"/>, or named it with another payload type. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public WorldEvent<T> AddEventType<T>(NamespacedId id)
        where T : unmanaged =>
        _events.Of<T>(id, Module, registering: true);

    /// <summary>
    /// The same registration as <see cref="AddEventType{T}"/>, and the tick's events of the type are handed
    /// to the host as well: once <see cref="World.Advance"/> has returned, the host reads them from
    /// <see cref="WorldEvent{T}.OutboundLastTick"/> until the next Advance. They are what presentation, logs
    /// and metrics receive; the sim never reads back what the host did with them, and they are not world
    /// state, so no hash and no snapshot holds them.
    /// </summary>
    /// <typeparam name="T">
    /// What one event carries: an unmanaged struct, so an event holds no reference into a world.
    /// </typeparam>
    /// <exception cref="ArgumentException">
    /// Another module registered <paramref name="id"/>, or named it with another payload type. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public WorldEvent<T> AddOutboundEventType<T>(NamespacedId id)
        where T : unmanaged =>
        _events.Outbound<T>(id, Module);

    /// <summary>
    /// The sim event type another module registers under <paramref name="id"/>, as the world being built
    /// holds it: how a pack reads or publishes another pack's events knowing nothing but the type's ID and
    /// its payload. The modules may register in either order; a type no module registers fails the world's
    /// load, naming the type and this module.
    /// </summary>
    /// <typeparam name="T">What one event carries, the same type the registering module named.</typeparam>
    /// <exception cref="ArgumentException">
    /// The type is named with another payload than the one it was registered with. Thrown out of
    /// <see cref="IModule.Register"/>, it fails the load naming the module.
    /// </exception>
    public WorldEvent<T> GetEventType<T>(NamespacedId id)
        where T : unmanaged =>
        _events.Of<T>(id, Module, registering: false);
}
