// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module of two systems whose lines show which entity the world has on its log: the first writes one line
/// inside a scope for <see cref="Cart"/> and one after the scope has closed, the second writes one line
/// without opening a scope at all.
/// </summary>
internal sealed class EntityLoggingModule : IModule
{
    /// <summary>The entity the first system's first line is about.</summary>
    internal static readonly EntityId Cart = EntityId.Parse("3#5");

    /// <summary>The ID of the system that logs about the cart; the lower ID of the two, so it runs first.</summary>
    internal const string Herding = "a:herding";

    /// <summary>The ID of the system that runs after it and logs about nothing.</summary>
    internal const string Audit = "b:audit";

    public NamespacedId Id { get; } = new("a:entity-logging");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void Register(ModuleBuilder builder)
    {
        var logger = builder.Log.CreateLogger("sim.entity-logging");
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(Herding), SystemPhase.Update, new HerdingSystem(logger)));
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId(Audit), SystemPhase.Update, new AuditSystem(logger)));
    }

    private sealed class HerdingSystem(JsonLinesLogger logger) : ISystem
    {
        public void Run(in SystemContext context)
        {
            using (context.LogAbout(Cart))
            {
                logger.Write(LogLevel.Information, "herded");
            }

            logger.Write(LogLevel.Information, "done herding");
        }
    }

    private sealed class AuditSystem(JsonLinesLogger logger) : ISystem
    {
        public void Run(in SystemContext context) => logger.Write(LogLevel.Information, "audited");
    }
}
