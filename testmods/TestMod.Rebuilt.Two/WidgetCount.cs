// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Rebuilt;

/// <summary>
/// The module of the mod that is built twice. Its ID and version are the same in both builds, so nothing a
/// manifest or a module declares tells the two apart: only the bytes the pack was loaded from do.
/// </summary>
public sealed class WidgetCount : IModule
{
    /// <inheritdoc/>
    public NamespacedId Id => new("testrebuilt:count");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>How many widgets this build counts, which is the one thing the second build changed.</summary>
    public int Counted { get; } = 2;

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
    }
}
