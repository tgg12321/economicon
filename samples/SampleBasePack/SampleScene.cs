// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleBasePack;

/// <summary>
/// The entity side of the sample scene: a bounded ring of figures, each with a place in fixed point, the
/// figure's own number, and the colour it is tinted. It reaches the entities only through the public module
/// API, as a mod does; <see cref="SampleSceneModule"/> is what a host registers.
/// </summary>
internal sealed class SampleScene
{
    // One whole unit as Fixed64 holds it (Q32.32). Places are built from raw counts so a place is exact
    // arithmetic on integers and never a measurement that could differ between machines.
    private const long WholeRaw = 1L << 32;

    // How many ticks a figure takes to walk its span and come back to where it started. A power of two, so
    // a span divides into it exactly and a tick's step is a whole raw count with nothing rounded away.
    internal const long LapTicks = 64;

    // How wide and how deep the scene is, in whole units: the box every figure's place stays inside. The
    // east span is a tunable, so a panel over a run can widen or narrow the box while it walks; the north
    // one is a constant, one tunable being all the sample needs to prove the panel reaches a run's own.
    internal const int EastSpanWhole = 8;
    internal const int NorthSpanWhole = 4;

    // The narrowest and widest box a set may give the scene. One whole unit still holds every figure, and
    // the widest keeps the raw span well inside what a place is counted in.
    internal const int NarrowestEastSpan = 1;
    internal const int WidestEastSpan = 16;

    private readonly Component<Fixed64> _east;
    private readonly Component<Fixed64> _north;
    private readonly Component<long> _kind;
    private readonly Component<long> _tint;
    private readonly Archetype _figure;
    private readonly EntityQuery _every;
    private readonly Tunable<long> _eastSpan;

    private readonly int _figures;
    private readonly long _tints;

    /// <summary>
    /// Registers the scene's components, archetype and query with the world being built, and keeps what it
    /// is handed for that world: a module registers one scene per world it is built into.
    /// </summary>
    internal SampleScene(ModuleBuilder builder, int figures, long tints)
    {
        _east = builder.AddComponent<Fixed64>(SampleSceneModule.EastId);
        _north = builder.AddComponent<Fixed64>(SampleSceneModule.NorthId);
        _kind = builder.AddComponent<long>(SampleSceneModule.KindId);
        _tint = builder.AddComponent<long>(SampleSceneModule.TintId);
        _figure = builder.AddArchetype(_east, _north, _kind, _tint);
        _every = builder.AddQuery(_east, _north, _kind, _tint);
        _eastSpan = builder.AddTunable<long>(
            SampleSceneModule.EastSpan, NarrowestEastSpan, WidestEastSpan, EastSpanWhole);
        _figures = figures;
        _tints = tints;
    }

    /// <summary>How many colours the scene's figures cycle through, for the action that validates a step.</summary>
    internal long Tints => _tints;

    /// <summary>
    /// Fills the scene on the world's first tick, so the first publication already holds every figure. The
    /// world is bounded: nothing spawns or is removed after this, which is what keeps the row count fixed.
    /// </summary>
    internal void Fill(in SystemContext context)
    {
        if (context.Tick != 0)
        {
            return;
        }

        var eastSpan = (int)_eastSpan.Value;
        for (var kind = 0; kind < _figures; kind++)
        {
            var spawned = context.Spawn(_figure);
            spawned.Set(_east, PlaceOf(0, kind, eastSpan));
            spawned.Set(_north, PlaceOf(0, kind, NorthSpanWhole));
            spawned.Set(_kind, kind);
            spawned.Set(_tint, kind % _tints);
        }
    }

    /// <summary>
    /// Walks every figure to where its own number puts it on this tick. A place is a function of the tick
    /// and the figure, not a running sum, so a view that joins the run late draws the same picture as one
    /// that watched from the start.
    /// </summary>
    internal void Walk(long tick)
    {
        // Read once for the whole walk and not per row: every figure stands in the same box, so a store read
        // per row would pay for the same answer as many times as the scene holds figures.
        var eastSpan = (int)_eastSpan.Value;
        foreach (var table in _every)
        {
            var kinds = _kind.Read(table);
            var east = _east.Write(table);
            var north = _north.Write(table);
            for (var row = 0; row < kinds.Length; row++)
            {
                east[row] = PlaceOf(tick, kinds[row], eastSpan);
                north[row] = PlaceOf(tick, kinds[row], NorthSpanWhole);
            }
        }
    }

    /// <summary>Moves every figure <paramref name="step"/> colours along, wrapping at the last one.</summary>
    internal void Recolour(long step)
    {
        foreach (var table in _every)
        {
            var tints = _tint.Write(table);
            for (var row = 0; row < tints.Length; row++)
            {
                tints[row] = (tints[row] + step) % _tints;
            }
        }
    }

    // Where a figure stands along one axis: its own number sets where it starts, and the tick carries it one
    // lap step further, wrapping at the span. The tick is reduced modulo the lap before the multiply, so the
    // product stays small however long a world runs.
    private static Fixed64 PlaceOf(long tick, long kind, int spanWhole)
    {
        var span = spanWhole * WholeRaw;
        var started = kind % spanWhole * WholeRaw;
        return Fixed64.FromRaw((started + (tick % LapTicks * (span / LapTicks))) % span);
    }
}
