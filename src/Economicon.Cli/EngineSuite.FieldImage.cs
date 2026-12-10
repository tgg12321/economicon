// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's picture scenario, <c>engine:field-image</c>, and the pass it runs. In a file of its own because
/// it is the one scenario of the suite that holds a file open across its pass and may allocate in a tick
/// (work/m2-field-images/goal.md, *Performance*).
/// </summary>
public sealed partial class EngineSuite
{
    private FieldImageLoad? _fieldImage;

    /// <summary>
    /// The bytes every tick of the latest pass of <c>field-image</c> wrote, one picture a tick; zero until it
    /// has run. A tick's whole work ends in those bytes, so the count says which ticks really ran: a pass
    /// that skipped a tick or ran one twice reaches another number.
    /// </summary>
    public long FieldImageBytesWritten => _fieldImage?.BytesWritten ?? 0;

    private BenchmarkScenario FieldImageScenario() =>
        new($"{Name}:field-image", FieldImageWarmUpTicks, FieldImageMeasuredTicks, FieldImageBudget,
            StartFieldImage)
        {
            BytesAllowedPerTick = FieldImageBytesAllowedPerTick,

            // The bytes the pass wrote, which is one picture a tick: the report then says which ticks really
            // ran, and a reader sees how large the picture this scenario makes is (work/m2-field-images/goal.md,
            // *Agents decide*, on whether a scenario reports extra numbers).
            Produced = () => FormattableString.Invariant($"{FieldImageBytesWritten} bytes"),
        };

    // A pass of its own for every start, as the suite's other scenarios have: the grid, the buffers and the
    // file are made here, so a tick draws and writes and nothing else. The pass before it is disposed,
    // because each holds a file open; the last pass goes on dispose. The tick takes no tick number - every tick draws the same
    // grid, which is the scenario's work - so the start wraps it once here rather than a tick paying for
    // anything.
    private Action<long> StartFieldImage(TimeProvider time)
    {
        var load = new FieldImageLoad();
        _fieldImage?.Dispose();
        _fieldImage = load;

        return _ => load.RunTick();
    }
}
