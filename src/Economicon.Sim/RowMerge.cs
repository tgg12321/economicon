// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// How one batch of removals and spawns changes one archetype table whose rows stay in ascending entity ID
/// order: which runs of rows move and how far, worked out once per table and then applied to every column,
/// one block move per run (work/m1-entities/progress.md, T1, layout A). A run that does not move is not
/// touched. One per world, reused by every table, so a tick allocates nothing for it.
/// </summary>
internal sealed class RowMerge
{
    private RowRun[] _runs = [];
    private int _runCount;

    /// <summary>The runs of the plan made last, in row order.</summary>
    internal ReadOnlySpan<RowRun> Runs => _runs.AsSpan(0, _runCount);

    /// <summary>
    /// Plans the change to a table of <paramref name="rowCount"/> rows. Both lists are in ascending order.
    /// </summary>
    /// <param name="rowCount">The rows the table has now.</param>
    /// <param name="removedRows">The rows that go.</param>
    /// <param name="spawnRows">
    /// For each new row, the row it goes before as the table is now; on return, the row it lands on.
    /// </param>
    internal void Plan(int rowCount, ReadOnlySpan<int> removedRows, Span<int> spawnRows)
    {
        // Every removal and every spawn ends one run at most, and one more run reaches the table's end.
        var mostRuns = removedRows.Length + spawnRows.Length + 1;
        if (_runs.Length < mostRuns)
        {
            _runs = new RowRun[int.Max(mostRuns, checked(_runs.Length * 2))];
        }

        _runCount = 0;
        var from = 0;
        var shift = 0;
        var removal = 0;
        var spawn = 0;
        while (removal < removedRows.Length || spawn < spawnRows.Length)
        {
            // A new row that goes where a removed one was is placed first, so the two cancel and no row
            // after them moves: the usual case, a spawn on the slot a removal of the same tick freed.
            var spawnsNext = spawn < spawnRows.Length
                && (removal == removedRows.Length || spawnRows[spawn] <= removedRows[removal]);
            var until = spawnsNext ? spawnRows[spawn] : removedRows[removal];
            Run(from, until, shift);
            if (spawnsNext)
            {
                from = until;
                spawnRows[spawn++] = until + shift;
                shift++;
            }
            else
            {
                from = until + 1;
                removal++;
                shift--;
            }
        }

        Run(from, rowCount, shift);
    }

    /// <summary>Moves the rows of one column of the table as the plan says, within the column.</summary>
    internal void Move<T>(T[] column)
    {
        // A run that moves back lands on rows already moved or removed, so those go first to last. A stretch
        // of runs that move on is taken last to first, so no run lands on rows that are still to move.
        var run = 0;
        while (run < _runCount)
        {
            if (_runs[run].Shift < 0)
            {
                Move(column, _runs[run]);
                run++;
                continue;
            }

            var end = run;
            while (end < _runCount && _runs[end].Shift > 0)
            {
                end++;
            }

            for (var last = end - 1; last >= run; last--)
            {
                Move(column, _runs[last]);
            }

            run = end;
        }
    }

    private static void Move<T>(T[] column, RowRun run) =>
        column.AsSpan(run.From, run.Length).CopyTo(column.AsSpan(run.From + run.Shift, run.Length));

    private void Run(int from, int until, int shift)
    {
        if (until > from && shift != 0)
        {
            _runs[_runCount++] = new RowRun(from, until - from, shift);
        }
    }
}
