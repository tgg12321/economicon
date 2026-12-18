// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The suite's modifier scenario, <c>engine:modifier-load</c>, and the pass it runs. In a file of its own, as
/// the suite's other loads are: the suite's own file is at the length the build allows. Its size and budget
/// are written beside its load (<see cref="ModifierLoad"/>).
/// </summary>
public sealed partial class EngineSuite
{
    private ModifierLoad? _modifierLoad;

    /// <summary>
    /// The fold of every value the latest pass of <c>modifier-load</c> combined; zero until it has run. A
    /// tick's combining is the pass's whole work, so the fold says which ticks really ran: no value can be
    /// dropped while its result is read here.
    /// </summary>
    public ulong ModifierLoadAccumulated => _modifierLoad?.Accumulated ?? 0;

    // The scenario as the suite hands it over.
    private BenchmarkScenario ModifierLoadScenario() =>
        new($"{Name}:modifier-load", ModifierLoad.WarmUpTicks, ModifierLoad.MeasuredTicks, ModifierLoad.Budget,
            StartModifierLoad)
        {
            // The fold of the pass's combined values, in the 16 hex digits the other folds are written in:
            // the report then says which ticks really ran, and carries the one number a reader can compare
            // between two machines, or between a regular and a NativeAOT build, without running a test.
            Produced = () => FormattableString.Invariant($"0x{ModifierLoadAccumulated:X16}"),
        };

    // A pass of its own for every start, as the suite's other loads have. The start is where the machine's
    // pack is checked and written if it is missing, its modifiers are read and compiled and the pass's table
    // is drawn, so a tick combines and does nothing else.
    private Action<long> StartModifierLoad(TimeProvider time)
    {
        var load = new ModifierLoad();
        _modifierLoad = load;

        return load.RunTick;
    }
}
