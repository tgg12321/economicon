// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// What a run's orders came to, slot by slot: how many were submitted to its session, how many its ticks
/// applied and how many its world's own checks refused, with the refused ones listed up to the limit the
/// run passes in and counted in full (<c>report.json</c>, docs/formats/report-file.md). It takes its room
/// once, so a run of a million orders costs it no more than a run of one, and a tick adds to it without
/// allocating (.claude/rules/performance.md).
/// </summary>
internal sealed class CommandTally
{
    /// <summary>
    /// How many refused orders a report holds in full unless the run asks for another number: a page a
    /// person or an agent can read, as the hitch limit is. Past it they are only counted
    /// (.claude/rules/visibility.md).
    /// </summary>
    public const int DefaultRejectedLimit = 64;

    private readonly long[] _submitted;
    private readonly long[] _applied;
    private readonly long[] _rejected;

    // How many orders of each slot are in the turn of the tick about to run: what that tick either applies
    // or refuses, which is how an applied order is counted without asking the world for it.
    private readonly long[] _inTheNextTurn;

    // How many orders of each slot the tick that has just run refused, which its applied count is the rest
    // of: filled and emptied inside one call, so neither walk of the refusals needs the other's.
    private readonly long[] _refusedThisTick;

    private readonly RejectedCommand[] _listed;
    private int _listedCount;

    public CommandTally(int slotCount, int rejectedLimit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slotCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(rejectedLimit);
        _submitted = new long[slotCount];
        _applied = new long[slotCount];
        _rejected = new long[slotCount];
        _inTheNextTurn = new long[slotCount];
        _refusedThisTick = new long[slotCount];
        _listed = new RejectedCommand[rejectedLimit];
    }

    /// <summary>How many player slots the run has.</summary>
    public int SlotCount => _submitted.Length;

    /// <summary>How many refused orders the report holds in full.</summary>
    public int RejectedLimit => _listed.Length;

    /// <summary>How many orders the run submitted, over every slot.</summary>
    public long Submitted { get; private set; }

    /// <summary>How many of them a tick applied.</summary>
    public long Applied { get; private set; }

    /// <summary>How many of them a tick refused.</summary>
    public long Rejected { get; private set; }

    /// <summary>The refused orders the report holds in full, in the order the ticks refused them.</summary>
    public ReadOnlySpan<RejectedCommand> Listed => _listed.AsSpan(0, _listedCount);

    /// <summary>What <paramref name="slot"/>'s orders came to.</summary>
    public SlotCommands Of(int slot) => new(slot, _submitted[slot], _applied[slot], _rejected[slot]);

    /// <summary>
    /// Notes that one order of <paramref name="slot"/> went to the session, which carries it in the turn of
    /// the tick that runs next.
    /// </summary>
    public void Submitting(int slot)
    {
        _submitted[slot]++;
        _inTheNextTurn[slot]++;
        Submitted++;
    }

    /// <summary>
    /// Takes the orders of the tick that has just run off <paramref name="world"/>: the ones it refused,
    /// with their type and reason, and the rest of its turn, which it applied.
    /// </summary>
    public void TickClosed(World world)
    {
        ArgumentNullException.ThrowIfNull(world);

        var refused = world.RejectedCommandCount;
        for (var i = 0; i < refused; i++)
        {
            var command = world.GetRejectedCommand(i);
            _refusedThisTick[command.PlayerSlot]++;
            if (_listedCount < _listed.Length)
            {
                _listed[_listedCount++] = command;
            }
        }

        for (var slot = 0; slot < _inTheNextTurn.Length; slot++)
        {
            // What the tick carried and did not refuse, it applied: the world's queue holds every command of
            // a tick until that tick runs, so none of this turn's orders is left for a later tick.
            var refusedOfTheSlot = _refusedThisTick[slot];
            var applied = _inTheNextTurn[slot] - refusedOfTheSlot;
            _rejected[slot] += refusedOfTheSlot;
            _applied[slot] += applied;
            Rejected += refusedOfTheSlot;
            Applied += applied;
            _inTheNextTurn[slot] = 0;
            _refusedThisTick[slot] = 0;
        }
    }
}
