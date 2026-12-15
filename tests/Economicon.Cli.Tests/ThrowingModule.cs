// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose one system writes a line and then, on a tick of the test's choosing, throws, so
/// a test can see what a run does with an engine error and whether the failed tick's own log line reached
/// the file. Asked to throw from its rule instead, it states an invariant that throws on that tick and a
/// system that never does, which is how a test sees that a bug inside an invariant stays an engine error.
/// No engine file names it: a test hands it in through the catalog, as a mod's module is handed in.
/// </summary>
/// <param name="failsAt">The tick the module throws on.</param>
/// <param name="fromItsRule">
/// Whether the throw comes from the module's invariant rather than from its system.
/// </param>
/// <param name="message">What the thrown exception says.</param>
internal sealed class ThrowingModule(int failsAt, bool fromItsRule = false, string message = ThrowingModule.Said) : IModule
{
    public const string Named = "failmod:mod";

    public const string SystemId = "failmod:breaking";

    /// <summary>The ID of the module's rule, which throws instead of reporting when it is asked to.</summary>
    public const string RuleId = "failmod:breaking-rule";

    public const string Said = "the workshop caught fire";

    /// <summary>The template of the line the system writes before it decides whether to throw.</summary>
    public const string LineWritten = "Working tick {Tick}";

    public NamespacedId Id { get; } = new(Named);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddSystem(new SystemDeclaration(
            new NamespacedId(SystemId),
            SystemPhase.Update,
            new BreakingSystem(fromItsRule ? NoTick : failsAt, builder.Log.CreateLogger("failmod.breaking"), message)));
        if (fromItsRule)
        {
            builder.AddInvariant(new InvariantDeclaration(new NamespacedId(RuleId), new BreakingRule(failsAt, message)));
        }
    }

    // No tick of any run, so a module that throws from its rule has a system that never does.
    private const int NoTick = -1;

    // A bug inside an invariant: it throws rather than reporting the rule broken, which is an engine error
    // and not a failed check.
    private sealed class BreakingRule(int failsAt, string message) : IInvariant
    {
        public void Check(in InvariantContext context)
        {
            if (context.Tick == failsAt)
            {
                throw new InvalidOperationException(message);
            }
        }
    }

    private sealed class BreakingSystem(int failsAt, JsonLinesLogger logger, string message) : ISystem
    {
        // Once only: a world restored from before the failure runs the tick that broke again, and a test of
        // the restore needs that second run to finish as any tick does (ModFaultTests). A run that is not
        // restored stops at the first throw either way.
        private bool _broke;

        public void Run(in SystemContext context)
        {
            // Written before the throw, so the failed tick has a line of its own in the log and a test can
            // see whether the log was flushed when the run broke.
            logger.Write(LogLevel.Information, LineWritten, context.Tick);
            if (context.Tick == failsAt && !_broke)
            {
                _broke = true;
                throw new InvalidOperationException(message);
            }
        }
    }
}
