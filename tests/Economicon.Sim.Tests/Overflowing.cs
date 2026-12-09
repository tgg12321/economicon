// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A system and an invariant in one, each of which overflows on the tick it was given and does nothing on
/// every other: what a test points at one source of overflow to see what the tick makes of it. The arithmetic
/// is the real thing in every case, so the message the failure carries is the one the engine's own helper
/// composed.
/// </summary>
internal sealed class Overflowing(OverflowSource source, long onTick = 0) : ISystem, IInvariant
{
    // Held rather than written as a constant: checked(long.MaxValue + 1) is a compile-time error, and the
    // point is the overflow a tick's arithmetic takes, not one the compiler catches.
    private long _held = long.MaxValue;

    public void Run(in SystemContext context)
    {
        if (context.Tick == onTick)
        {
            Overflow();
        }
    }

    public void Check(in InvariantContext context)
    {
        if (context.Tick == onTick)
        {
            Overflow();
        }
    }

    private void Overflow()
    {
        switch (source)
        {
            case OverflowSource.Fixed64Arithmetic:
                _held = (Fixed64.MaxValue * (Fixed64)2).Raw;
                break;
            case OverflowSource.MoneyHelper:
                _held = DMath.Add(_held, 1);
                break;
            case OverflowSource.CheckedLong:
                _held = checked(_held + 1);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(source), source, "No such source of overflow.");
        }
    }
}
