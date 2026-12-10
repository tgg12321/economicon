// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An entity a system has asked its world to spawn (<see cref="SystemContext.Spawn"/>): what the system gives
/// the entity's components their starting values through. The entity has no <see cref="EntityId"/> and is in
/// no query until the world applies the tick's structural changes, so this cannot be kept past the system's
/// run.
/// </summary>
public readonly ref struct NewEntity
{
    private readonly EntityTables _tables;
    private readonly StagedSpawn _staged;

    internal NewEntity(EntityTables tables, StagedSpawn staged)
    {
        _tables = tables;
        _staged = staged;
    }

    /// <summary>
    /// Sets the value the entity starts with for <paramref name="component"/>. A component of its archetype
    /// that is given no value starts at zero.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The entity's archetype does not have <paramref name="component"/>, or the component was registered
    /// for another world.
    /// </exception>
    public void Set<T>(Component<T> component, in T value)
        where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(component);

        // Checked first: a table number means nothing in another world's columns.
        if (component.Tables != _tables)
        {
            throw new ArgumentException(
                $"An entity cannot be spawned with a value for component '{component.Id}': the component was "
                + "registered for another world than the one the entity is spawned in.",
                nameof(component));
        }

        component.Stage(_staged, in value);
    }
}
