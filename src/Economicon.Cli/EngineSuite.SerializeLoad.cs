// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's serialization scenario, <c>engine:serialize-load</c>, and the pass it runs. In a file of its
/// own, as <c>content-read</c> and <c>rules-load</c> are: with <c>content-load</c> added the suite's own file
/// was past the length the build allows. Its size and budget stay with the other scenarios'
/// (<see cref="EngineSuite"/>, Budgets).
/// </summary>
public sealed partial class EngineSuite
{
    private SerializeLoad? _serializeLoad;

    /// <summary>
    /// How many records the latest pass of <c>serialize-load</c> read back as they were written; none until
    /// it has run. A tick throws on the first record that is not, so the count says which ticks really ran
    /// and that every read of every one of them was checked.
    /// </summary>
    public long SerializeLoadRecordsReadBack => _serializeLoad?.RecordsReadBack ?? 0;

    private BenchmarkScenario SerializeLoadScenario() =>
        new(
            $"{Name}:serialize-load", SerializeLoadWarmUpTicks, SerializeLoadMeasuredTicks, SerializeLoadBudget,
            StartSerializeLoad)
        {
            // The records the pass read back as they were written, a thousand a tick: the report then says
            // which ticks really ran (work/m2-binary-format/goal.md, *Agents decide*, on whether a scenario
            // reports extra numbers).
            Produced = () => FormattableString.Invariant($"{SerializeLoadRecordsReadBack}"),
        };

    // A pass of its own for every start, as the suite's other scenarios have: the records and the buffer a
    // pass writes into are made in its own start, and the count read after a pass is that pass's alone.
    private Action<long> StartSerializeLoad(TimeProvider time)
    {
        var load = new SerializeLoad();
        _serializeLoad = load;

        return load.RunTick;
    }
}
