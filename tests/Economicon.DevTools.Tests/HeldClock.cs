// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.DevTools.Tests;

/// <summary>
/// A clock that moves only when a test moves it, so no tick runs on its own. <see cref="Settle"/> waits until
/// the simulation thread has read it again, which is what tells a test that the thread has seen the time that
/// passed.
/// </summary>
internal sealed class HeldClock : TimeProvider
{
    private long _now;
    private int _reads;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp()
    {
        var now = Volatile.Read(ref _now);
        Interlocked.Increment(ref _reads);
        return now;
    }

    internal void Add(TimeSpan passed) => Interlocked.Add(ref _now, passed.Ticks);

    internal void Settle()
    {
        var reads = Volatile.Read(ref _reads);
        Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref _reads) >= reads + 4, 60_000), Is.True);
    }
}
