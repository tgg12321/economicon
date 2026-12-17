// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The part of the report that says what the scenario asked to be checked and what the run was asked
/// to watch: every claim with the value it expected and the value the world held, and the watches with
/// what they saw. Both are written as the run finishes, in the order they were asked for.
/// </summary>
internal sealed partial class RunReport
{
    /// <summary>
    /// Every claim the scenario made, in the order it made them: what it was about, the tick it was about,
    /// the value it expected, the value the world held there and whether it held. A claim about a tick the
    /// run never reached holds no value at all.
    /// </summary>
    public void Assertions(ScenarioAssertions assertions)
    {
        ArgumentNullException.ThrowIfNull(assertions);

        _writer.WriteStartArray("assertions");
        foreach (var claim in assertions.All)
        {
            _writer.WriteStartObject();
            _writer.WriteString("select", claim.Query);
            _writer.WriteNumber("tick", claim.Tick);
            WriteTheValue("expected", claim.Kind, claim.Expected);
            if (claim.Judged)
            {
                WriteTheValue("actual", claim.Kind, claim.Actual);
            }
            else
            {
                _writer.WriteNull("actual");
            }

            _writer.WriteBoolean("pass", claim.Held);
            _writer.WriteEndObject();
            FlushWhenTheBufferIsFull();
        }

        _writer.WriteEndArray();
    }

    /// <summary>
    /// What the run was asked to watch and what the watches came to: the queries, how many changes they
    /// saw and how many of those reached the log. A run that watched nothing says so with null; every
    /// change itself is in <c>log.jsonl</c>, under the category <c>watch</c>.
    /// </summary>
    public void Watches(RunWatches? watches)
    {
        if (watches is null)
        {
            _writer.WriteNull("watches");
            FlushWhenTheBufferIsFull();
            return;
        }

        _writer.WriteStartObject("watches");
        _writer.WriteStartArray("set");
        foreach (var watched in watches.Set)
        {
            _writer.WriteStringValue(watched);
        }

        _writer.WriteEndArray();
        _writer.WriteNumber("changes", watches.Changes);
        _writer.WriteNumber("logged", watches.Logged);
        _writer.WriteEndObject();
        FlushWhenTheBufferIsFull();
    }

    // A value as its own kind writes it: a hash as the digits the trail writes, and anything else through
    // the engine's own printer, so the report says a value exactly as a state query does.
    private void WriteTheValue(string field, AssertedKind kind, long raw)
    {
        if (kind == AssertedKind.Hash)
        {
            ReportJson.Hash(_writer, field, unchecked((ulong)raw));
            return;
        }

        AssertedValue.Stored(kind, raw).WriteTo(_writer, field);
    }
}
