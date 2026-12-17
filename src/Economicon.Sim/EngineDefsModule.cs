// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The module that brings the engine's own def types, so a game whose base pack gives the engine its own
/// numbers names this module beside its own. A def type reaches a load through a module and no other way
/// (<see cref="ModuleDefTypes"/>), the engine's included.
/// </summary>
public sealed class EngineDefsModule : IModule
{
    /// <summary>
    /// The def type a def file writes the engine's world settings under. A property and not a field because
    /// the simulation assembly holds no static state at all, not even a readonly one (the determinism rule).
    /// </summary>
    public static NamespacedId WorldSettingsType => new($"{PackManifest.ReservedId}:world-settings");

    /// <summary>The def type a def file gives a whole-number tunable its starting value under.</summary>
    public static NamespacedId TunableDefaultWholeType =>
        new($"{PackManifest.ReservedId}:tunable-default-whole");

    /// <summary>The def type a def file gives a Fixed64 tunable its starting value under.</summary>
    public static NamespacedId TunableDefaultFixedType =>
        new($"{PackManifest.ReservedId}:tunable-default-fixed");

    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{PackManifest.ReservedId}:defs");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The module brings def types and nothing else: what is in them is read while the world is built, so
    /// there is no store, system or command of its own.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<WorldSettingsDef>(WorldSettingsType, EngineDefs.Default);
        defTypes.Add<TunableDefaultWholeDef>(TunableDefaultWholeType, EngineDefs.Default);
        defTypes.Add<TunableDefaultFixedDef>(TunableDefaultFixedType, EngineDefs.Default);
    }
}
