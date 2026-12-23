// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What taking a copy of a list property's rows costs the heap every frame. The budget is 0 bytes a frame,
/// so once the buffer has grown to the size the list settled at, neither the copy nor working out which rows
/// moved may touch the heap.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class RowsOfAllocationTests
{
    private const int Rows = 10_000;

    [Test]
    public void Take_RowsOfASizeAlreadyHeld_AllocatesNothing()
    {
        var rows = new WarmthView().Readings;
        var taken = new Reading[Rows];
        rows.Take(taken);

        var allocated = Allocation.Measure(8, 64, run =>
        {
            taken[run % Rows].Degrees = Fixed64.FromRaw(run);
            rows.Take(taken);
        });

        Assert.That(allocated, Is.Zero);
    }
}
