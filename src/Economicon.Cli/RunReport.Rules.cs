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

    /// <summary>
    /// The rules that failed while the world ticked, in the order the run first met them: what went wrong,
    /// the system working it out, and the pack, file and line the compiler read it at, with how many rows it
    /// abandoned. A rule that fails again is one entry counting the rows between its first and latest tick,
    /// so a rule that fails on a whole store does not fill the file. The total is what the world holds and the
    /// limit is what it has room for; a failure it has no room for is counted as dropped each time it happens,
    /// so the total stays bounded however long the run.
    /// </summary>
    public void RuleFailures(WorldRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        _writer.WriteStartObject("ruleFailures");
        _writer.WriteNumber("total", rules.FailureCount);
        _writer.WriteNumber("limit", rules.FailureCapacity);
        _writer.WriteNumber("dropped", rules.FailuresDropped);
        _writer.WriteNumber("rows", rules.RowsAbandoned);
        _writer.WriteStartArray("failed");
        for (var index = 0; index < rules.FailureCount; index++)
        {
            var failure = rules.GetFailure(index);
            _writer.WriteStartObject();
            _writer.WriteNumber("firstTick", failure.FirstTick);
            _writer.WriteNumber("latestTick", failure.LatestTick);
            _writer.WriteString("system", failure.System.ToString());
            _writer.WriteString("kind", failure.Rule.Kind.ToString());
            _writer.WriteString("operation", failure.Rule.Operation);
            _writer.WriteString("pack", failure.Rule.Position.Pack);
            _writer.WriteString("file", failure.Rule.Position.File);
            _writer.WriteNumber("line", failure.Rule.Position.Line);
            _writer.WriteNumber("column", failure.Rule.Position.Column);
            _writer.WriteNumber("rows", failure.Rows);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }
}
