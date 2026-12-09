// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A world part that adds the one step a test hands it: how a test runs code of its own in the engine's own
/// phase, which a module's system may not take.
/// </summary>
internal sealed class StepPart(SystemDeclaration step) : IWorldPart
{
    public NamespacedId Id { get; } = new("test:step-part");

    public void Build(WorldPartBuilder builder) => builder.AddStep(step);
}
