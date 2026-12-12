// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The columns a publication copies at publish-load's size, standing in for a table store's until a world
/// publishes one (work/m4-publication/plan.json, T3): a place of two <see cref="Fixed64"/> values and a
/// count, every row a different value so no measurement is of one value written over and over.
/// </summary>
internal sealed class LoadColumns
{
    private LoadColumns(Fixed64[] east, Fixed64[] north, long[] people)
    {
        East = east;
        North = north;
        People = people;
    }

    internal Fixed64[] East { get; }

    internal Fixed64[] North { get; }

    internal long[] People { get; }

    internal static LoadColumns Of(int rows)
    {
        var east = new Fixed64[rows];
        var north = new Fixed64[rows];
        var people = new long[rows];
        for (var row = 0; row < rows; row++)
        {
            // Values of every magnitude and both signs, each with a fraction, so the conversion rounds
            // rather than hitting whole numbers it holds exactly.
            east[row] = Fixed64.FromRaw(((long)row << 20) + row + 1);
            north[row] = Fixed64.FromRaw(-(((long)row << 21) + row + 3));
            people[row] = row;
        }

        return new LoadColumns(east, north, people);
    }
}
