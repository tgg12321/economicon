// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The module the <c>engine:content-read</c> loads get their four def types from, so the pack those
/// measurements read is read through the one path a game's and a mod's content takes
/// (<see cref="ModuleDefTypes.Of"/>). Public so the benchmark program, which links this code, can name it.
/// </summary>
public sealed class ContentReadModule : IModule
{
    /// <inheritdoc />
    public NamespacedId Id { get; } = new($"{ContentReadPack.PackId}:defs");

    /// <inheritdoc />
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The module brings def types and nothing else: no load of it builds a world.</summary>
    public void Register(ModuleBuilder builder)
    {
    }

    /// <inheritdoc />
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<ContentReadThing>(ContentReadPack.TypeId(0), ContentReadDefs.Default);
        defTypes.Add<ContentReadGroup>(ContentReadPack.TypeId(1), ContentReadDefs.Default);
        defTypes.Add<ContentReadPart>(ContentReadPack.TypeId(2), ContentReadDefs.Default);
        defTypes.Add<ContentReadSpan>(ContentReadPack.TypeId(3), ContentReadDefs.Default);
    }
}
