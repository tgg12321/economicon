// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The ticks of a run that went over its hitch budget, each with the profiler zones that were open in it:
/// why a tick was slow, in the report, instead of guessed (design section 9). A hitch is written on the
/// thread that ran the tick, which costs 2.2 % of the budget a tick has already passed to be a hitch at all,
/// and onto a file of its own as it is written, so nothing waits in memory for the end of the run
/// (progress.md, T5).
/// </summary>
internal sealed class HitchCapture : IDisposable
{
    private const long NanosecondsPerMicrosecond = 1_000;

    // What the writer may hold before it puts it on the stream, as RunReport holds itself to: the bytes a
    // file stream writes in one go, so the bytes waiting are the bound and the hitch that reached it,
    // however many hitches the run captures.
    private const int BytesBeforeAFlush = 4096;

    // A splice copies the hitches from their own file onto the report's stream through a buffer of this
    // size, once per run: the bytes it moves never depend on how many hitches there are.
    private const int BytesSplicedAtOnce = 4096;

    private readonly Stream _written;
    private readonly Utf8JsonWriter _writer;
    private readonly Profiler _profiler;
    private readonly long _budgetNanoseconds;

    // Zones each thread had closed when the last tick ended: the zones of a tick are the ones its threads
    // closed while it ran, and the profiler counts from the start of the run (Profiler.ZonesClosedOn).
    private readonly long[] _zonesClosedBefore;

    private bool _isClosed;

    /// <summary>
    /// Captures over <paramref name="profiler"/> onto <paramref name="written"/>, which the capture owns and
    /// which it reads back to splice the hitches into the report, so it must be readable and seekable.
    /// </summary>
    public HitchCapture(Stream written, Profiler profiler, int budgetMicroseconds, int limit)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(profiler);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budgetMicroseconds);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        _written = written;
        _writer = new Utf8JsonWriter(written);
        _profiler = profiler;
        BudgetMicroseconds = budgetMicroseconds;
        _budgetNanoseconds = budgetMicroseconds * NanosecondsPerMicrosecond;
        Limit = limit;
        _zonesClosedBefore = new long[profiler.ThreadCount];
    }

    /// <summary>The budget a tick had to pass to be a hitch, as the scenario or the verb set it.</summary>
    public int BudgetMicroseconds { get; }

    /// <summary>How many hitches the capture holds in full; past it a hitch is only counted.</summary>
    public int Limit { get; }

    /// <summary>Ticks that went over the budget, whether their zones were kept or only counted.</summary>
    public int Total { get; private set; }

    /// <summary>Ticks whose zones the capture holds in full: the limit at the most.</summary>
    public int Captured { get; private set; }

    /// <summary>
    /// The most bytes the writer has held at once, which is what shows a capture of ten thousand hitches
    /// holds no more than a capture of one.
    /// </summary>
    public long MostBytesBuffered { get; private set; }

    /// <summary>
    /// Takes the tick the run has just closed: a tick over the budget is written with its zones while the
    /// capture is under its limit and counted either way, and every tick moves the zone counts on, because
    /// the zones of the next tick are the ones closed after this one.
    /// </summary>
    /// <param name="tick">The tick that closed.</param>
    /// <param name="startedTimestamp">
    /// The time source's reading when the tick started: a zone's start is written as where in the tick it
    /// fell, so a reader sees the shape of the tick and not the age of the run.
    /// </param>
    /// <param name="nanoseconds">What the whole tick took.</param>
    public void TickClosed(long tick, long startedTimestamp, long nanoseconds)
    {
        if (nanoseconds > _budgetNanoseconds)
        {
            Total++;
            if (Captured < Limit)
            {
                WriteTheHitch(tick, startedTimestamp, nanoseconds);
                Captured++;
            }
        }

        for (var thread = 0; thread < _zonesClosedBefore.Length; thread++)
        {
            _zonesClosedBefore[thread] = _profiler.ZonesClosedOn(thread);
        }
    }

    /// <summary>
    /// Puts the hitches onto <paramref name="report"/> as the entries of a JSON array whose brackets the
    /// report has already written: the lines of the capture's own file, with the line feed between two of
    /// them turned into the comma an array wants. Nothing is read into memory but one fixed buffer, so a
    /// splice of ten thousand hitches costs the same as a splice of one.
    /// </summary>
    public void CopyTheHitchesOnto(Stream report)
    {
        ArgumentNullException.ThrowIfNull(report);

        Close();

        // Every line but the last ends in a line feed that becomes a comma; the last one's is the end of the
        // file and has nothing to separate.
        var bytesToCopy = _written.Length - 1;
        if (bytesToCopy <= 0)
        {
            return;
        }

        _written.Position = 0;
        var buffer = new byte[BytesSplicedAtOnce];
        while (bytesToCopy > 0)
        {
            var read = _written.Read(buffer, 0, (int)long.Min(bytesToCopy, buffer.Length));
            if (read == 0)
            {
                throw new InvalidOperationException("The hitches ended before the bytes they were written as.");
            }

            var copied = buffer.AsSpan(0, read);
            copied.Replace((byte)'\n', (byte)',');
            report.Write(copied);
            bytesToCopy -= read;
        }
    }

    public void Dispose()
    {
        Close();
        _writer.Dispose();
        _written.Dispose();
    }

    private void Close()
    {
        if (_isClosed)
        {
            return;
        }

        Flush();
        _isClosed = true;
    }

    private void WriteTheHitch(long tick, long startedTimestamp, long nanoseconds)
    {
        var frequency = _profiler.TimestampFrequency;
        _writer.WriteStartObject();
        _writer.WriteNumber("tick", tick);
        _writer.WriteNumber("durationNanoseconds", nanoseconds);
        _writer.WriteNumber("zonesLost", ZonesLost());
        _writer.WriteStartArray("zones");
        for (var thread = 0; thread < _zonesClosedBefore.Length; thread++)
        {
            var held = _profiler.RecordCountOn(thread);
            for (var record = held - HeldOfTheTickOn(thread); record < held; record++)
            {
                WriteTheZone(_profiler.GetRecordOn(thread, record), startedTimestamp, frequency);
            }
        }

        _writer.WriteEndArray();
        _writer.WriteEndObject();

        // One line per hitch, so the file parses on its own while the run is going and a splice has only to
        // turn each line feed into a comma. The writer is at the root again for the next one.
        Flush();
        _written.WriteByte((byte)'\n');
        _writer.Reset();
    }

    private void WriteTheZone(ZoneRecord zone, long startedTimestamp, long frequency)
    {
        _writer.WriteStartObject();
        _writer.WriteString("name", zone.Name);
        _writer.WriteNumber("thread", zone.ThreadNumber);
        _writer.WriteNumber(
            "startNanoseconds", ScenarioMeasurement.Nanoseconds(zone.Start - startedTimestamp, frequency));
        _writer.WriteNumber(
            "durationNanoseconds", ScenarioMeasurement.Nanoseconds(zone.Duration, frequency));
        _writer.WriteEndObject();
        if (_writer.BytesPending >= BytesBeforeAFlush)
        {
            Flush();
        }
    }

    // Zones the tick closed on a thread that the thread's ring no longer holds: a ring keeps its latest
    // records, so a tick of more zones than the ring's capacity lost the start of itself.
    private int ZonesLost()
    {
        var lost = 0L;
        for (var thread = 0; thread < _zonesClosedBefore.Length; thread++)
        {
            lost += ZonesOfTheTickOn(thread) - HeldOfTheTickOn(thread);
        }

        return (int)lost;
    }

    private long ZonesOfTheTickOn(int thread) => _profiler.ZonesClosedOn(thread) - _zonesClosedBefore[thread];

    private int HeldOfTheTickOn(int thread) =>
        (int)long.Min(ZonesOfTheTickOn(thread), _profiler.RecordCountOn(thread));

    private void Flush()
    {
        if (_writer.BytesPending > MostBytesBuffered)
        {
            MostBytesBuffered = _writer.BytesPending;
        }

        _writer.Flush();
    }
}
