// SPDX-License-Identifier: AGPL-3.0-only

namespace Mercator.Host.Tests;

/// <summary>An encoder a test holds still or fills the disk of, and that keeps the numbers it was given.</summary>
internal sealed class HeldEncoder(RecordingPlan plan, long picturesTheDiskTakes = long.MaxValue) : VideoEncoder(plan)
{
    private readonly FileStream _file = new(plan.Path + ".part", FileMode.Create, FileAccess.Write, FileShare.Read);

    internal ManualResetEventSlim Free { get; } = new(initialState: true);

    internal List<long> Numbers { get; } = [];

    internal long End { get; private set; }

    internal override string Name => "a held encoder";

    internal override (long Written, long MayFollow) Bytes => (_file.Length, 0);

    internal override void Write(ReadOnlySpan<byte> rgba, long number)
    {
        Free.Wait();
        if (Numbers.Count == picturesTheDiskTakes)
        {
            throw new IOException("There is not enough space on the disk.");
        }

        Numbers.Add(number);
        _file.WriteByte(1);
    }

    internal override void Finish(long end) => End = end;

    public override void Dispose() => _file.Dispose();
}
