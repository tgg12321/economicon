// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The <c>hash-load</c> scenario in its first version: a tick that writes every cell of a table's worth of
/// 8-byte values - 1,000,000 rows of 4 columns, 32 MB - and takes the state hash of all of them. It is the
/// cost a large store that changes every tick adds to that tick (design section 6). It reaches the hash only
/// through Economicon.Sim's public API, as a mod does. Public so the tests and the suite can run it, as
/// <see cref="DiagLoad"/> is.
/// </summary>
public sealed class HashLoad
{
    /// <summary>The rows one tick writes and hashes (work/m1-table-stores-hashing/goal.md, <c>Performance</c>).</summary>
    public const int RowsPerTick = 1_000_000;

    /// <summary>The 8-byte columns of every row.</summary>
    public const int Columns = 4;

    // Every row's columns, made once here because making 32 MB is setup and not a tick. The table store that
    // holds one array per column replaces this single block (work/m1-table-stores-hashing/plan.json, T4).
    private readonly long[] _cells;

    /// <summary>The scenario's own tick: <see cref="RowsPerTick"/> rows.</summary>
    public HashLoad()
        : this(RowsPerTick)
    {
    }

    /// <summary>
    /// A tick that writes and hashes <paramref name="rows"/> rows, for a caller that wants the loop without
    /// the scenario's size: every cell is written and hashed the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no rows measures nothing.</exception>
    public HashLoad(int rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);

        _cells = new long[checked(rows * Columns)];
    }

    /// <summary>
    /// The hash the latest tick took; zero until the first tick. Read after a pass to prove the pass ran:
    /// nothing in the tick can be dropped while its hash leaves the method.
    /// </summary>
    public ulong LastHash { get; private set; }

    /// <summary>
    /// Writes tick <paramref name="tick"/>'s value to every cell and leaves the hash of them all in
    /// <see cref="LastHash"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        // The tick number is in every value, so no two ticks of a pass hash the same bytes and a tick that
        // was skipped, or hashed before it wrote, shows in the hash.
        var cells = _cells;
        for (var cell = 0; cell < cells.Length; cell++)
        {
            cells[cell] = tick + cell;
        }

        // The cells as the bytes they are in memory, with no copy: little-endian on every machine the engine
        // supports (progress.md, T1, the byte form's decision record).
        LastHash = StateHash.Of(MemoryMarshal.AsBytes(cells.AsSpan()));
    }
}
