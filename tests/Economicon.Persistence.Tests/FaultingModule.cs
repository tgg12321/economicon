// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A module whose one system throws the first time it runs on the tick it was given, and writes the tick it
/// ran into its store otherwise: a world that faults where a test wants it to and runs on once it has been
/// restored to a tick before the failure.
/// </summary>
internal sealed class FaultingModule(long failsOnTick) : IModule
{
    /// <summary>What the system throws, so a test can read the message off the fault.</summary>
    internal const string Thrown = "This system cannot do its work.";

    internal static readonly NamespacedId RanId = new("f:ran");
    internal static readonly NamespacedId FailingId = new("f:failing");

    private bool _threw;

    public NamespacedId Id { get; } = new("f:faulting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var ran = builder.AddTableStore(RanId, rowCount: 1, typeof(long));
        builder.AddSystem(new SystemDeclaration(
            FailingId,
            SystemPhase.Update,
            new ContextSystem((in SystemContext context) =>
            {
                // Only the first run of that tick throws: the tick the restore puts the world back on runs
                // through, so the test can see a restored world carry on.
                if (context.Tick == failsOnTick && !_threw)
                {
                    _threw = true;
                    throw new InvalidOperationException(Thrown);
                }

                ran.Write<long>(0)[0] = context.Tick;
            }))
        {
            Writes = [RanId],
        });
    }
}
