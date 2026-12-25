// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace TestMod.Throws;

/// <summary>
/// A module whose system throws on every tick, which is what a mod with a bug in its own simulation code
/// looks like to a run: the world loads, the first tick fails, and the error comes out of the mod's own
/// assembly. Not declared to the loader - the pack this mod stands for brings one module that cannot be made
/// at all (<see cref="TillThatWillNotOpen"/>) - so whoever wants this one builds a world with it by hand.
/// </summary>
public sealed class TillThatJams : IModule
{
    /// <summary>The ID of the system that throws.</summary>
    public static NamespacedId Jamming { get; } = new("testthrows:jamming");

    /// <inheritdoc/>
    public NamespacedId Id => new("testthrows:jamming-till");

    /// <inheritdoc/>
    public ModuleVersion Version => new(1, 0, 0);

    /// <inheritdoc/>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>What this module adds to a crash report when it is asked for its own lines.</summary>
    public const string WhatTheTillSays = "the drawer would not close";

    /// <inheritdoc/>
    public void WriteCrashReportLines(TextWriter lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        lines.Write(WhatTheTillSays);
    }

    /// <inheritdoc/>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.AddSystem(new SystemDeclaration(Jamming, SystemPhase.Update, new JammingTill()));
    }
}
