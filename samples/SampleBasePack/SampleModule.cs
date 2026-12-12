// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace SampleBasePack;

/// <summary>
/// The sample base pack's module: how the first content pack declares its def types, through the same call a
/// mod's module uses (design section 4.6).
/// </summary>
public sealed class SampleModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new("sample:base");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The pack is content and nothing else: it brings def types, so it adds no store, system or command to a
    /// world.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes) => BasePack.Register(defTypes);
}
