// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine's step that copies the tick's publications: each one a view has subscribed to, and nothing
/// else (design section 4.2). Every world whose modules registered a publication has it, and it runs after
/// every other system of <see cref="SystemPhase.Publish"/>, so what a frame takes is the tick as its last
/// system left it.
/// </summary>
internal sealed class PublishStep : ISystem
{
    /// <summary>The module the engine registers the publish step under.</summary>
    internal const string EngineModule = "engine:publications";

    private const string StepId = "engine:publish";

    private readonly WorldPublications _publications;

    private PublishStep(WorldPublications publications) => _publications = publications;

    /// <summary>
    /// The step as the schedule takes it, for a world whose systems are <paramref name="systems"/> so far.
    /// It declares no store: each publication's own declared reads are granted around its copy, and a
    /// publication writes nothing.
    /// </summary>
    internal static SystemRegistration For(
        WorldPublications publications, List<SystemRegistration> systems)
    {
        var after = new List<NamespacedId>();
        foreach (var system in systems)
        {
            if (system.Declaration.Phase == SystemPhase.Publish)
            {
                after.Add(system.Declaration.Id);
            }
        }

        var step = new SystemDeclaration(
            new NamespacedId(StepId), SystemPhase.Publish, new PublishStep(publications))
        {
            After = after,
        };
        return new SystemRegistration(step, new NamespacedId(EngineModule), isEngineStep: true);
    }

    public void Run(in SystemContext context)
    {
        foreach (var publication in _publications.All)
        {
            publication.Copy(context.Tick);
        }
    }
}
