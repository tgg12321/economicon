// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>The sections of <c>report.json</c> that say which rules the run's world is held to and which it broke.</summary>
internal sealed partial class RunReport
{
    /// <summary>
    /// The rules the run's world is held to: how often it checked them, how many checks ran, and every
    /// invariant with its ID and the module that registered it, in the world's check order. Listed whether
    /// any check ran or not, because what a world is held to is a fact about the world and not about the run.
    /// </summary>
    public void Invariants(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        _writer.WriteStartObject("invariants");
        _writer.WriteNumber("interval", world.CheckInterval);
        _writer.WriteNumber("checks", world.ChecksRun);
        _writer.WriteNumber("total", world.InvariantCount);
        _writer.WriteStartArray("registered");
        for (var order = 0; order < world.InvariantCount; order++)
        {
            var registered = world.GetInvariant(order);
            _writer.WriteStartObject();
            _writer.WriteString("invariant", registered.Id.ToString());
            _writer.WriteString("module", registered.Module.ToString());
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    /// <summary>
    /// The rules the run's world broke, in the check order of the check that found them: the rule, the part
    /// of the world it came out of, that part's module, the tick and what was said. A number a tick could
    /// not hold is here as the engine's own rule broken, with the system it came out of as its source.
    /// </summary>
    public void BrokenRules(IReadOnlyList<InvariantFailure> broken)
    {
        ArgumentNullException.ThrowIfNull(broken);

        _writer.WriteStartArray("brokenRules");
        foreach (var failure in broken)
        {
            _writer.WriteStartObject();
            _writer.WriteString("invariant", failure.Invariant.ToString());
            _writer.WriteString("source", failure.Source.ToString());
            _writer.WriteString("module", failure.Module.ToString());
            _writer.WriteNumber("tick", failure.Tick);
            _writer.WriteString("message", failure.Message);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }
}
