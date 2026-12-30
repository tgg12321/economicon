// SPDX-License-Identifier: AGPL-3.0-only
// TEMPORARY: says where the bytes of the hosted runs come from. Removed again in the next commit.
#pragma warning disable
using Mercator.Render;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public partial class PerCellRecordTests
{
    [Test]
    [Order(1)]
    public void Diagnosis_WhereTheBytesAre()
    {
        using var renderer = NewRenderer();
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var halves = TwoHalves(renderer, target);
        CellRecord[] blue = [Plain(new Rgba(0, 0, 255, 255)), Plain(new Rgba(0, 0, 255, 255))];
        using var records = Carry(renderer, target, blue);
        DrawALitFrame(renderer, target, halves, records);
        renderer.WaitForSubmittedFrames();
        var log = new (long All, long Mine, long Packing, long Upload, int Threads, int Thread, bool Handed)[200];
        for (var frame = 0; frame < log.Length; frame++)
        {
            var all = GC.GetTotalAllocatedBytes(precise: true);
            var mine = GC.GetAllocatedBytesForCurrentThread();
            var packing = renderer.BytesPackingRecordsAllocated;
            var upload = renderer.BytesTheUploadThreadAllocated;
            var handed = false;
            if (frame >= 60 && !records.IsReplacing)
            {
                records.ReplaceOffTheFrame(blue);
                handed = true;
            }

            DrawALitFrame(renderer, target, halves, records);
            renderer.WaitForSubmittedFrames();
            log[frame] = (GC.GetTotalAllocatedBytes(precise: true) - all, GC.GetAllocatedBytesForCurrentThread() - mine,
                renderer.BytesPackingRecordsAllocated - packing, renderer.BytesTheUploadThreadAllocated - upload,
                ThreadPool.ThreadCount, records.ThreadThatPacked, handed);
        }

        CarryTheReplacement(renderer, target, halves, records);
        for (var frame = 0; frame < log.Length; frame++)
        {
            var l = log[frame];
            if (l.All != 0 || frame is 0 or 59 or 60 or 61 or 199)
            {
                TestContext.Out.WriteLine($"DIAG frame {frame}: everywhere {l.All}, this thread {l.Mine}, packing {l.Packing}, upload {l.Upload}, pool threads {l.Threads}, packed on {l.Thread}, handed over {l.Handed}");
            }
        }
    }
}
