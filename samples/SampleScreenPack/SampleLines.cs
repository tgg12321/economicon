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
            spawned.Set(_reading, SampleReading.At(0, number));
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
        stepped[0] = (stepped[0] + steps) % SampleReading.CycleTicks;
    }

    /// <summary>
    /// The highest and the lowest reading the lines hold on <paramref name="tick"/>, which is what the
    /// screen's chart follows: one point of each per publication, from the world's first publication on.
    /// </summary>
    /// <remarks>
    /// Worked out from the same rule the readings themselves are (<see cref="SampleReading"/>) rather than
    /// read back off the entities, because the lines spawned on the world's first tick are not in a query
    /// until that tick's structural changes are applied, which is after every system has run: a pass over
    /// the entities would report no spread at all on the one tick the first publication carries.
    /// </remarks>
    internal ReadingRange RangeOfReadings(long tick)
    {
        var steps = this.Steps;
        var highest = SampleReading.At(tick + steps, 0);
        var lowest = highest;
        for (var number = 1; number < _lines; number++)
        {
            var reading = SampleReading.At(tick + steps, number);
            highest = reading > highest ? reading : highest;
            lowest = reading < lowest ? reading : lowest;
        }

        return new ReadingRange(highest, lowest);
    }

    /// <summary>
    /// Moves every line's reading to where its own number and the steps ordered so far put it on this tick.
    /// A reading is a function of the tick, the steps and the line, not a running sum, so a view that joins
    /// the run late reads the same values as one that watched from the start (<see cref="SampleReading"/>).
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
                readings[row] = SampleReading.At(tick + steps, numbers[row]);
            }
        }
    }
}
