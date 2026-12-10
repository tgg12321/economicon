// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The <c>hash-load</c> scenario: a tick that writes every row of a table store of 1,000,000 rows and 4
/// columns of 8 bytes, 32 MB, and hashes it, and asks for the hash of a second table store of the same size
/// that no tick writes. It is the cost a large store that changes every tick adds to that tick, beside a
/// large store that does not change and so costs nothing (design section 6). It reaches the stores only
/// through Economicon.Sim's public API, as a mod does. Public so the tests and the suite can run it, as
/// <see cref="DiagLoad"/> is.
/// </summary>
public sealed class HashLoad
{
    /// <summary>The rows one tick writes and hashes (work/m1-table-stores-hashing/goal.md, <c>Performance</c>).</summary>
    public const int RowsPerTick = 1_000_000;

    /// <summary>The 8-byte columns of every row.</summary>
    public const int Columns = 4;

    // Both made once here, because making 32 MB twice is setup and not a tick.
    private readonly TableStore _written;
    private readonly TableStore _unwritten;
    private readonly long _hashesOfTheUnwrittenStoreInSetup;

    /// <summary>The scenario's own tick: <see cref="RowsPerTick"/> rows.</summary>
    public HashLoad()
        : this(RowsPerTick)
    {
    }

    /// <summary>
    /// A tick that writes and hashes <paramref name="rows"/> rows, for a caller that wants the loop without
    /// the scenario's size: every row is written and hashed the same way at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A tick of no rows measures nothing.</exception>
    public HashLoad(int rows)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);

        _written = TableOf(new NamespacedId("engine:hash-load-written"), rows);
        _unwritten = TableOf(new NamespacedId("engine:hash-load-unwritten"), rows);

        // Its one hash is taken here, in setup, as a world takes every store's hash on its first hash tick:
        // from here on nothing writes it, so a tick that hashed it would be the skip not working.
        _ = _unwritten.Hash();
        _hashesOfTheUnwrittenStoreInSetup = _unwritten.HashCount;
    }

    /// <summary>
    /// The hash of the written store the latest tick took; zero until the first tick. Read after a pass to
    /// prove the pass ran: nothing in the tick can be dropped while its hash leaves the method.
    /// </summary>
    public ulong LastHash { get; private set; }

    /// <summary>
    /// The hash the latest tick was given for the store no tick writes; zero until the first tick.
    /// </summary>
    public ulong UnwrittenStoreHash { get; private set; }

    /// <summary>
    /// How many times the ticks so far made the store no tick writes hash itself. It is 0 however many ticks
    /// ran: a store nothing wrote since its last hash is not hashed again.
    /// </summary>
    public long UnwrittenStoreHashCount => _unwritten.HashCount - _hashesOfTheUnwrittenStoreInSetup;

    /// <summary>
    /// Writes tick <paramref name="tick"/>'s value to every row of the written store and leaves its hash in
    /// <see cref="LastHash"/>, and the hash of the store no tick writes in <see cref="UnwrittenStoreHash"/>.
    /// </summary>
    public void RunTick(long tick)
    {
        // The tick number is in every value, and a cell's own number too, so no two ticks of a pass and no
        // two columns hash the same bytes: a tick that was skipped, or hashed before it wrote, shows in the
        // hash.
        var rows = _written.RowCount;
        for (var column = 0; column < Columns; column++)
        {
            var values = _written.Write<long>(column);
            var firstCell = tick + ((long)column * rows);
            for (var row = 0; row < values.Length; row++)
            {
                values[row] = firstCell + row;
            }
        }

        LastHash = _written.Hash();
        UnwrittenStoreHash = _unwritten.Hash();
    }

    private static TableStore TableOf(NamespacedId id, int rows) =>
        new(id, rows, typeof(long), typeof(long), typeof(long), typeof(long));
}
