// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module of two systems that each write one line a tick through a logger of the world's own log, so a test
/// can read the tick and system the world set on the lines a tick wrote.
/// </summary>
internal sealed class LoggingModule : IModule
{
    /// <summary>The ID of the system that runs first; the lower ID of the two.</summary>
    internal const string First = "a:first";

    /// <summary>The ID of the system that runs second.</summary>
    internal const string Second = "a:second";

    /// <summary>The category both systems' lines carry.</summary>
    internal const string Category = "sim.logging";

    public NamespacedId Id { get; } = new("a:logging");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var logger = builder.Log.CreateLogger(Category);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(First), SystemPhase.Update, new LoggingSystem(logger)));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(Second), SystemPhase.Update, new LoggingSystem(logger)));
    }

    private sealed class LoggingSystem(JsonLinesLogger logger) : ISystem
    {
        public void Run(in SystemContext context) => logger.Write(LogLevel.Information, "ran");
    }
}
