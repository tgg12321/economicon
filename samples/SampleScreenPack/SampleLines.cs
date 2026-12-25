// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreenPack;

/// <summary>
/// The entity side of the sample screen's data: a bounded set of lines, each with its own number and a
/// reading in fixed point that moves every tick. It reaches the entities only through the public module API,
/// as a mod does; <see cref="SampleScreenModule"/> is what a host registers.
/// </summary>
internal sealed class SampleLines
{
    // One whole unit as Fixed64 holds it (Q32.32). Readings are built from raw counts so a reading is exact
    // arithmetic on integers and never a measurement that could differ between machines.
    private const long WholeRaw = 1L << 32;

    // How many ticks a reading takes to run its range and come back to where it started. A power of two, so
    // the range divides into it exactly and a tick's step is a whole raw count with nothing rounded away.
    internal const long CycleTicks = 64;

    // The whole units a reading runs through: every published value stays inside this range.
    internal const int RangeWhole = 100;

    private readonly Component<long> _number;
    private readonly Component<Fixed64> _reading;
    private readonly TableStore _steps;
    private readonly Archetype _line;
    private readonly EntityQuery _every;
    private readonly int _lines;

    /// <summary>
    /// Registers the lines' components, archetype and query with the world being built, and keeps what it is
    /// handed for that world: a module registers one set of lines per world it is built into.
    /// </summary>
    internal SampleLines(ModuleBuilder builder, int lines)
    {
        _number = builder.AddComponent<long>(SampleScreenModule.NumberId);
        _reading = builder.AddComponent<Fixed64>(SampleScreenModule.ReadingId);
        _steps = builder.AddTableStore(SampleScreenModule.StepsId, rowCount: 1, typeof(long));
        _line = builder.AddArchetype(_number, _reading);
        _every = builder.AddQuery(_number, _reading);
        _lines = lines;
    }

    /// <summary>
    /// Fills the set on the world's first tick, so the first publication already holds every line. The world
    /// is bounded: nothing spawns or is removed after this, which is what keeps the row count fixed.
    /// </summary>
    internal void Fill(in SystemContext context)
    {
        if (context.Tick != 0)
        {
            return;
        }

        for (var number = 0; number < _lines; number++)
        {
            var spawned = context.Spawn(_line);
            spawned.Set(_number, number);
            spawned.Set(_reading, ReadingOf(0, number));
        }
    }

    /// <summary>
    /// How far the lines have been stepped on by the commands applied so far, which is the one piece of the
    /// sample's state a player can change. Kept inside one cycle, so however many steps a run is ordered the
    /// number stays small and no sum of them can overflow.
    /// </summary>
    internal long Steps => _steps.Read<long>(SampleScreenModule.StepsColumn)[0];

    /// <summary>
    /// Steps the lines on, which is what one command of the sample's one command type does: every reading
    /// moves as though the run were that many ticks further along.
    /// </summary>
    /// <param name="steps">How many steps, which the action accepted as inside the cycle.</param>
    internal void Step(long steps)
    {
        var stepped = _steps.Write<long>(SampleScreenModule.StepsColumn);
        stepped[0] = (stepped[0] + steps) % CycleTicks;
    }

    /// <summary>
    /// Moves every line's reading to where its own number and the steps ordered so far put it on this tick.
    /// A reading is a function of the tick, the steps and the line, not a running sum, so a view that joins
    /// the run late reads the same values as one that watched from the start.
    /// </summary>
    internal void Move(long tick)
    {
        var steps = this.Steps;
        foreach (var table in _every)
        {
            var numbers = _number.Read(table);
            var readings = _reading.Write(table);
            for (var row = 0; row < numbers.Length; row++)
            {
                readings[row] = ReadingOf(tick + steps, numbers[row]);
            }
        }
    }

    // What a line reads on a tick: its own number sets where it starts, and the tick carries it one step of
    // the cycle further, wrapping at the range. The tick is reduced modulo the cycle before the multiply, so
    // the product stays small however long a world runs.
    private static Fixed64 ReadingOf(long tick, long number)
    {
        var range = RangeWhole * WholeRaw;
        var started = number % RangeWhole * WholeRaw;
        return Fixed64.FromRaw((started + (tick % CycleTicks * (range / CycleTicks))) % range);
    }
}
