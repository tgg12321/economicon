// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module whose state is decimal: one table store of a decimal column, written by a system of this
/// assembly, which is stamped with no tier. A world of it is single-machine because of what it holds and not
/// because of the tier of a system it runs, which is what a session-start test of the store check needs
/// (work/m2-tier-a-stores/goal.md, "The world knows it is single-machine").
/// </summary>
internal sealed class TideModule : IModule
{
    /// <summary>The one column of the tide store, and its one row.</summary>
    internal const int Column = 0;

    internal const int Rows = 1;

    internal static readonly NamespacedId HeightsId = new("play:tide-heights");
    internal static readonly NamespacedId RisingId = new("play:rising");

    public NamespacedId Id { get; } = new("play:tide");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var heights = builder.AddTableStore(HeightsId, Rows, typeof(double));
        builder.AddSystem(new SystemDeclaration(RisingId, SystemPhase.Update, new RisingSystem(heights))
        {
            Writes = [HeightsId],
        });
    }
}
