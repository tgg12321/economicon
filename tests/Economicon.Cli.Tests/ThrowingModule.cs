// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli.Tests;

/// <summary>
/// A test-only module whose one system writes a line and then, on a tick of the test's choosing, throws, so
/// a test can see what a run does with an engine error and whether the failed tick's own log line reached
/// the file. No engine file names it: a test hands it in through the catalog, as a mod's module is handed in.
/// </summary>
internal sealed class ThrowingModule(int failsAt) : IModule
{
    public const string Named = "failmod:mod";

    public const string SystemId = "failmod:breaking";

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
            new BreakingSystem(failsAt, builder.Log.CreateLogger("failmod.breaking"))));
    }

    private sealed class BreakingSystem(int failsAt, JsonLinesLogger logger) : ISystem
    {
        public void Run(in SystemContext context)
        {
            // Written before the throw, so the failed tick has a line of its own in the log and a test can
            // see whether the log was flushed when the run broke.
            logger.Write(LogLevel.Information, LineWritten, context.Tick);
            if (context.Tick == failsAt)
            {
                throw new InvalidOperationException(Said);
            }
        }
    }
}
