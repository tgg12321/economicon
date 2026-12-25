// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;

namespace Economicon.Moments.Tests;

/// <summary>
/// The def type the report's pack is read against, registered here as a game's host registers it. It is the
/// host's and never the report surface's: this feature brings a pack, not code that reads one.
/// </summary>
internal sealed class ReportDefsModule : IModule
{
    public NamespacedId Id { get; } = new("economicon.moments:host");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
    }

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<InputBindingDef>(InputBindings.DefType, ReportDefs.Default);
    }
}
