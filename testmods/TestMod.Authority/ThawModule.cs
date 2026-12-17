// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Authority;

/// <summary>
/// A module of the authority tier whose state is decimal: a grid of ice depths and a melt rate per glacier,
/// both registered through the public module API a mod has, and one system that melts them each tick. Work
/// of this kind is float-heavy by nature, so it holds on the machine that ran it and reaches the others as
/// snapshots (design section 5).
/// </summary>
public sealed class ThawModule : IModule
{
    /// <summary>The module's own ID, which a replay of its run records.</summary>
    public static readonly NamespacedId ModuleId = new("authority:thaw");

    /// <summary>The grid of ice depths, in metres, and the melt rate of one glacier, in metres a tick.</summary>
    public static readonly NamespacedId IceId = new("authority:ice");

    public static readonly NamespacedId MeltRateId = new("authority:melt-rate");

    /// <summary>The system that melts both.</summary>
    public static readonly NamespacedId MeltingId = new("authority:melting");

    /// <summary>How wide and how tall the ice grid is, so a field image of it shows a map.</summary>
    public const int GridWidth = 4;

    public const int GridHeight = 4;

    /// <summary>The one column the ice depths are in, and how many glaciers the module spawns.</summary>
    public const int IceColumn = 0;

    public const int Glaciers = 3;

    public NamespacedId Id => ModuleId;

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var ice = builder.AddTableStore(
            IceId, GridWidth * GridHeight, new GridShape(GridWidth, GridHeight), typeof(double));
        var meltRate = builder.AddComponent<float>(MeltRateId);
        var glacier = builder.AddArchetype(meltRate);
        builder.AddSystem(new SystemDeclaration(
            MeltingId, SystemPhase.Update, new MeltingSystem(ice, meltRate, glacier, builder.AddQuery(meltRate)))
        {
            Writes = [IceId, MeltRateId],
        });
    }
}
