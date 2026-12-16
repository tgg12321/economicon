// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Session.Tests;

/// <summary>
/// A module whose one system throws the first time it runs on the tick it was given: a world that faults
/// where a session test wants it to and runs the same tick through once it has been restored.
/// </summary>
internal sealed class FaultingModule(long failsOnTick) : IModule
{
    /// <summary>What the system throws, so a test can read the message off the fault.</summary>
    internal const string Thrown = "This system cannot do its work.";

    /// <summary>The ID of the system that throws, which the fault names as where the tick broke.</summary>
    internal const string FailingSystem = "f:failing";

    public NamespacedId Id => new("f:faulting");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var ran = builder.AddTableStore(new NamespacedId("f:ran"), rowCount: 1, typeof(long));
        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(FailingSystem),
            SystemPhase.Update,
            new FailingOnce(ran, failsOnTick))
        {
            Writes = [new NamespacedId("f:ran")],
        });
    }

    // Only the first run of the given tick throws, so the tick a restore puts the world back on runs through
    // and a test can see a restored session carry on.
    private sealed class FailingOnce(TableStore ran, long failsOnTick) : ISystem
    {
        private bool _threw;

        public void Run(in SystemContext context)
        {
            if (context.Tick == failsOnTick && !_threw)
            {
                _threw = true;
                throw new InvalidOperationException(Thrown);
            }

            ran.Write<long>(0)[0] = context.Tick;
        }
    }
}
