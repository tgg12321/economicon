// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Authority;

/// <summary>
/// A module of the authority tier: one store of climate readings and one system that warms them each tick.
/// Work of this kind runs on one machine and reaches the others as snapshots, which is why a lockstep
/// session refuses a world that holds it.
/// </summary>
public sealed class ClimateModule : IModule
{
    /// <summary>The system a session's refusal names.</summary>
    public static readonly NamespacedId WarmingId = new("authority:warming");

    /// <summary>The store the readings live in.</summary>
    public static readonly NamespacedId ReadingsId = new("authority:readings");

    /// <summary>How many readings the store holds, and the one column they are in.</summary>
    public const int Readings = 4;

    public const int Column = 0;

    public NamespacedId Id { get; } = new("authority:climate");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var readings = builder.AddTableStore(ReadingsId, Readings, typeof(long));
        builder.AddSystem(new SystemDeclaration(WarmingId, SystemPhase.Update, new WarmingSystem(readings))
        {
            Writes = [ReadingsId],
        });
    }
}
