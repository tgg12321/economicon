// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The world one run of <c>autosave-load</c> ticks and the ticks it runs: <c>core-load</c>'s load beside the
/// large slow-changing grid, on a pool of the given size, with the warm-up and measured ticks the pass gives
/// it. A test runs the same shape at a smaller size by handing in smaller modules.
/// </summary>
/// <param name="Core">The load whose entities, systems and churn the ticks are.</param>
/// <param name="Grid">The large grid the snapshot copies and no tick writes.</param>
/// <param name="Threads">The worker threads the tick splits its work over.</param>
/// <param name="ChunkSize">The elements one chunk of that work holds.</param>
/// <param name="WarmUpTicks">Ticks run before the measured ones, autosaves in them too.</param>
/// <param name="MeasuredTicks">The ticks whose time and allocation the pass measures.</param>
public sealed record AutosaveLoadRun(
    CoreLoadModule Core,
    AutosaveLoadModule Grid,
    int Threads,
    int ChunkSize,
    int WarmUpTicks,
    int MeasuredTicks);
