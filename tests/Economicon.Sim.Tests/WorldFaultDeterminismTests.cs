// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The fault is not something a thread count can move: two worlds broken the same way name the same tick,
/// system, module and error, whether their systems split their work over one thread or eight, and whether the
/// failure came out of a system itself or out of one of the chunks it handed the scheduler.
/// </summary>
public class WorldFaultDeterminismTests
{
    // Late enough that a fault naming tick 0 is not the default of a field nobody set, and that the world's
    // parallel systems have filled their stores over several ticks first.
    private const long FailingTick = 3;

    // Sixteen chunks at the host's chunk size: several for each of eight threads, so a chunk of the failing
    // call really runs on a worker and not only on the thread that made it.
    private const int FieldRows = 256;

    // What both failing systems throw, which the fault must carry word for word whatever ran it.
    private const string Thrown = "This system cannot do its work.";
    private const string ThrownType = "System.InvalidOperationException";

    private static readonly NamespacedId Module = new("a:mod");
    private static readonly NamespacedId System = new("a:breaks");

    /// <summary>
    /// The bug this catches: a fault built from something the thread count moves - the system the world
    /// thought was running when the throw arrived, or a worker's exception handed on wrapped in another - so
    /// two machines running the same broken save are told different things about it and no report of a
    /// failure can be compared with another.
    /// </summary>
    [TestCase(1, false)]
    [TestCase(8, false)]
    [TestCase(1, true)]
    [TestCase(8, true)]
    public void Fault_OfTwoWorldsWhoseSystemThrewTheSameWay_NamesTheSameTickSourceModuleAndError(
        int threads, bool fromAChunk)
    {
        var onOneThread = TheFaultOf(threads: 1, fromAChunk);

        var first = TheFaultOf(threads, fromAChunk);
        var second = TheFaultOf(threads, fromAChunk);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Is.EqualTo(onOneThread));

            // The fields are the failing system's own, so two faults that were both of nothing, or both of
            // the step the engine blames when it cannot tell, would not pass the comparisons above.
            Assert.That(first, Is.EqualTo(new ReportedFault(FailingTick, System, Module, ThrownType, Thrown)));
        });
    }

    // What a world broken this way reports, read off the world after the tick that failed.
    private static ReportedFault TheFaultOf(int threads, bool fromAChunk)
    {
        using var host = new WorldHost(threads: threads);
        var breaks = fromAChunk ? new ThrowingChunks(FailingTick) : (ISystem)new ThrowingSystem(FailingTick);
        var world = host.Build(
            [
                new FieldsModule(FieldRows),
                new SystemsModule(Module.ToString(), [new SystemDeclaration(System, SystemPhase.Update, breaks)]),
            ]);
        for (var tick = 0L; tick < FailingTick; tick++)
        {
            world.Advance();
        }

        Assert.Throws<InvalidOperationException>(world.Advance);
        var fault = world.Fault;
        Assert.That(fault, Is.Not.Null, "the failed tick faults the world");

        return new ReportedFault(fault!.Tick, fault.Source, fault.Module, fault.ErrorType, fault.ErrorMessage);
    }

    // Everything the world says about how it broke, as a value two worlds' answers can be compared as.
    private sealed record ReportedFault(
        long Tick, NamespacedId Source, NamespacedId Module, string ErrorType, string ErrorMessage);

    /// <summary>
    /// A system whose work goes to the scheduler and throws in every chunk of the tick it was given. Which
    /// thread threw first is the pool's business and the chunks' order is not, so the exception the call
    /// hands on is the lowest-numbered chunk's (<c>ChunkCall</c>) and the fault must name this system.
    /// </summary>
    private sealed class ThrowingChunks(long onTick) : ISystem
    {
        private readonly BreakingChunks _chunks = new();

        public void Run(in SystemContext context)
        {
            if (context.Tick == onTick)
            {
                context.Jobs.Run(_chunks, FieldRows, context.ChunkSize);
            }
        }

        private sealed class BreakingChunks : ChunkJob
        {
            public override void RunChunk(in Chunk chunk) => throw new InvalidOperationException(Thrown);
        }
    }
}
