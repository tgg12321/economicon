// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The module that brings <see cref="WorldSettingsDef"/>, so a game whose base pack gives the engine its own
/// numbers names this module beside its own. A def type reaches a load through a module and no other way
/// (<see cref="ModuleDefTypes"/>), the engine's included.
/// </summary>
public sealed class WorldSettingsModule : IModule
{
    /// <summary>
    /// The def type a def file writes the engine's world settings under. A property and not a field because
    /// the simulation assembly holds no static state at all, not even a readonly one (the determinism rule).
    /// </summary>
    public static NamespacedId DefType => new($"{PackManifest.ReservedId}:world-settings");

    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{PackManifest.ReservedId}:world-settings-defs");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The module brings a def type and nothing else: the settings in it are read while the world is built,
    /// before any module registers, so there is no store, system or command of its own.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<WorldSettingsDef>(DefType, EngineDefs.Default);
    }
}
