// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;

namespace Economicon.Cli;

/// <summary>
/// The packs a scenario names could not be loaded: one is not there, or one holds a fault. Thrown before the
/// world is built, so no world ever runs on content that did not load, and the faults are the ones
/// <c>econ content validate</c> reports, each naming its pack, its file and its line.
/// </summary>
/// <remarks>
/// It is an <see cref="InvalidOperationException"/> because that is what a host running a scenario already
/// catches for a scenario file it cannot run.
/// </remarks>
internal sealed class ScenarioContentException(string message, ImmutableArray<ContentError> faults)
    : InvalidOperationException(message)
{
    /// <summary>Every fault of the load, in the order the loading stages found them.</summary>
    public ImmutableArray<ContentError> Faults { get; } = faults;

    /// <summary>The refusal of the scenario at <paramref name="path"/>, whose packs hold these faults.</summary>
    public static ScenarioContentException Of(string path, ImmutableArray<ContentError> faults) =>
        new(
            FormattableString.Invariant(
                $"Cannot run '{path}': the packs it names hold {faults.Length} fault{(faults.Length == 1 ? "" : "s")}, so no world was built."),
            faults);
}
