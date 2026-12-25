// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class LineTests
{
    private const int TargetWidth = 96;
    private const int TargetHeight = 80;
    private const int SegmentsPerFrame = 256;

    // The width every picture here is drawn at, in logical units, and the three display scales it is drawn
    // through. A scale is an exact ratio (UiScale): the interface turns logical units into pixels before the
    // renderer sees them, so what reaches a line is already pixels, and these are the three the goal names.
    private const int LogicalWidth = 4;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppAndTheTarget()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    SpritesPerFrame: 16,
                    RendererSettings.DefaultUploadBytesPerFrame)
                {
                    LineSegmentsPerFrame = SegmentsPerFrame,
                },
                _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];

            // The frames that carry the renderer's own texel to the GPU, so the rectangles the ordering test
            // draws are not skipped for being unready.
            Uploads.Finish(_renderer, _target, _renderer.RectangleTexel);
        }
        catch
        {
            DisposeTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTargetAndTheApp()
    {
        try
        {
            try
            {
                _target?.Dispose();
            }
            finally
            {
                try
                {
                    _renderer?.Dispose();
                }
                finally
                {
                    _log?.Dispose();
                }
            }
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static Rgba Background => new(0, 0, 0, 255);

    private static Rgba Ink => new(255, 0, 0, 255);

    // A flat line is as tall as its width and reaches half a width past each end, at every display scale.
    [TestCase(1, 1, 6, 8, 28, 4)]
    [TestCase(3, 2, 9, 12, 42, 6)]
    [TestCase(2, 1, 12, 16, 56, 8)]
    public void DrawLine_AFlatLine_FillsExactlyTheBlockItsWidthCovers(
        int numerator, int denominator, int left, int top, int width, int height)
    {
        Draw(frame => frame.DrawLine(
            RenderPass.Ui,
            [Scaled(8, 10, numerator, denominator), Scaled(32, 10, numerator, denominator)],
            Pixels(LogicalWidth, numerator, denominator),
            Ink));

        AssertOnlyThisBlockIsInked(new PixelBlock(left, top, width, height));
    }

    // An upright line is as wide as its width: the same rule turned a quarter, which a form built out of
    // upright columns of pixels could not draw.
    [TestCase(1, 1, 18, 6, 4, 28)]
    [TestCase(3, 2, 27, 9, 6, 42)]
    [TestCase(2, 1, 36, 12, 8, 56)]
    public void DrawLine_AnUprightLine_FillsExactlyTheBlockItsWidthCovers(
        int numerator, int denominator, int left, int top, int width, int height)
    {
        Draw(frame => frame.DrawLine(
            RenderPass.Ui,
            [Scaled(20, 8, numerator, denominator), Scaled(20, 32, numerator, denominator)],
            Pixels(LogicalWidth, numerator, denominator),
            Ink));

        AssertOnlyThisBlockIsInked(new PixelBlock(left, top, width, height));
    }

    // A slope leaves no gap along either axis: every pixel column it spans holds ink, and so does every row,
    // whether the slope is shallow or steep, at every display scale. A column form draws the shallow cases as
    // steps and cannot draw the steep ones at all.
    [TestCase(1, 1, 8, 8, 80, 20)]
    [TestCase(1, 1, 8, 8, 80, 64)]
    [TestCase(1, 1, 8, 8, 24, 64)]
    [TestCase(1, 1, 80, 8, 8, 64)]
    [TestCase(3, 2, 8, 8, 56, 16)]
    [TestCase(3, 2, 8, 8, 16, 44)]
    [TestCase(2, 1, 8, 8, 44, 16)]
    [TestCase(2, 1, 8, 8, 16, 36)]
    public void DrawLine_ASlope_InksEveryColumnAndEveryRowBetweenItsEnds(
        int numerator, int denominator, int fromX, int fromY, int toX, int toY)
    {
        var from = Scaled(fromX, fromY, numerator, denominator);
        var to = Scaled(toX, toY, numerator, denominator);
        var width = Pixels(LogicalWidth, numerator, denominator);

        Draw(frame => frame.DrawLine(RenderPass.Ui, [from, to], width, Ink));

        Assert.Multiple(() =>
        {
            Assert.That(ColumnsWithNoInk(ColumnsBetween(from, to)), Is.Empty, "columns with no ink");
            Assert.That(RowsWithNoInk(RowsBetween(from, to)), Is.Empty, "rows with no ink");
            Assert.That(InkOutside(BoxAround(from, to, width)), Is.Zero, "ink outside the line's own box");
        });
    }

    // Two segments that meet cover the circle of the line's width around the point they meet at, so no gap
    // opens at the join whatever the angle between them. The circle is measured a pixel in, because a pixel
    // whose centre lies on its edge may fall either way.
    [TestCase(0, 10)]
    [TestCase(0, 30)]
    [TestCase(0, 90)]
    [TestCase(0, 150)]
    [TestCase(0, 179)]
    [TestCase(37, 10)]
    [TestCase(37, 90)]
    [TestCase(37, 179)]
    [TestCase(-64, 45)]
    [TestCase(123, 135)]
    public void DrawLine_TwoSegmentsMeetingAtAnyAngle_LeaveNoGapAtTheJoin(int firstDegrees, int turnDegrees)
    {
        const int Width = 8;
        var join = new Vector2(48, 40);
        var first = Away(join, firstDegrees, 24);
        var second = Away(join, firstDegrees + turnDegrees, 24);

        Draw(frame => frame.DrawLine(RenderPass.Ui, [first, join, second], Width, Ink));

        Assert.That(
            PixelsWithNoInkWithin(join, (Width / 2f) - 1),
            Is.Empty,
            "pixels of the join's own circle with no ink");
    }

    // A line is ordered with the pass's sprites by its key: the rectangle above it covers it, the rectangle
    // below it does not.
    [Test]
    public void DrawLine_WithAKeyBetweenTwoRectangles_ComesOutBetweenThem()
    {
        var under = new Rgba(0, 0, 255, 255);
        var over = new Rgba(0, 255, 0, 255);

        Draw(frame =>
        {
            frame.DrawRectangle(RenderPass.Ui, new Vector2(8, 8), new Vector2(40, 24), under, sortKey: 1);
            frame.DrawLine(RenderPass.Ui, [new Vector2(8, 20), new Vector2(72, 20)], width: 4, Ink, sortKey: 2);
            frame.DrawRectangle(RenderPass.Ui, new Vector2(8, 8), new Vector2(16, 24), over, sortKey: 3);
        });

        Assert.Multiple(() =>
        {
            // Under the high rectangle, which is over the line.
            Assert.That(InkedAt(16, 20), Is.False, "the line under the rectangle above it");
            Assert.That(ColourAt(16, 20), Is.EqualTo(over), "the colour where the rectangle above it covers it");

            // Over the low rectangle, which the line covers.
            Assert.That(InkedAt(40, 20), Is.True, "the line over the rectangle below it");

            // The low rectangle still shows where the line does not reach.
            Assert.That(ColourAt(40, 12), Is.EqualTo(under), "the rectangle below it, away from the line");
        });
    }

    // A line is ordered whole: lines given back to front, of different lengths, with one between them the clip
    // leaves nothing of, each keep every segment of their own and come out by their keys. A line gathered
    // from another's segments, or a segment short, leaves one of these pixels wrong.
    [Test]
    public void DrawLine_LinesOfDifferentLengthsGivenBackToFront_EachComeOutWholeByTheirKeys()
    {
        var under = new Rgba(0, 0, 255, 255);

        var report = Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(Vector2.Zero, new Vector2(TargetWidth, TargetHeight)));
            frame.DrawLine(
                RenderPass.Ui,
                [new Vector2(8, 40), new Vector2(40, 40), new Vector2(40, 64), new Vector2(72, 64)],
                width: 4,
                Ink,
                sortKey: 3);
            frame.DrawLine(RenderPass.Ui, [new Vector2(-40, 8), new Vector2(-20, 8)], width: 4, Ink, sortKey: 2);
            frame.DrawLine(
                RenderPass.Ui,
                [new Vector2(24, 8), new Vector2(24, 72), new Vector2(88, 72)],
                width: 4,
                under,
                sortKey: 1);
        });

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(5), "line segments drawn");
            Assert.That(report.LineDrawCalls, Is.EqualTo(1), "line draw calls");
            Assert.That(ColourAt(24, 40), Is.EqualTo(Ink), "where the lines cross, the higher key");
            Assert.That(ColourAt(12, 40), Is.EqualTo(Ink), "the higher line's first segment");
            Assert.That(ColourAt(40, 52), Is.EqualTo(Ink), "the higher line's second segment");
            Assert.That(ColourAt(64, 64), Is.EqualTo(Ink), "the higher line's last segment");
            Assert.That(ColourAt(24, 16), Is.EqualTo(under), "the lower line's first segment");
            Assert.That(ColourAt(80, 72), Is.EqualTo(under), "the lower line's last segment");
        });
    }

    // The clip cuts the line itself, not whole segments: a line that leaves the clip on one side changes no
    // pixel outside it, and still draws the part inside.
    [TestCase(-40, 0, TestName = "DrawLine_LeavingTheClipOnTheLeft_ChangesNoPixelOutsideIt")]
    [TestCase(40, 0, TestName = "DrawLine_LeavingTheClipOnTheRight_ChangesNoPixelOutsideIt")]
    [TestCase(0, -40, TestName = "DrawLine_LeavingTheClipAboveIt_ChangesNoPixelOutsideIt")]
    [TestCase(0, 40, TestName = "DrawLine_LeavingTheClipBelowIt_ChangesNoPixelOutsideIt")]
    public void DrawLine_LeavingTheClipOnOneSide_ChangesNoPixelOutsideIt(int awayX, int awayY)
    {
        var clip = new PixelBlock(24, 20, 32, 28);
        var middle = new Vector2(clip.Left + (clip.Width / 2), clip.Top + (clip.Height / 2));

        var report = Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(
                new Vector2(clip.Left, clip.Top), new Vector2(clip.Width, clip.Height)));
            frame.DrawLine(
                RenderPass.Ui, [middle, middle + new Vector2(awayX, awayY)], width: 6, Ink);
        });

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(1), "line segments drawn");
            Assert.That(InkOutside(clip), Is.Zero, "ink outside the clip");
            Assert.That(InkInside(clip), Is.GreaterThan(0), "ink inside the clip");
        });
    }

    // A line crossing the clip on all four sides at once: it fills the clip and nothing beyond it.
    [Test]
    public void DrawLine_CrossingTheClipOnEverySide_ChangesNoPixelOutsideIt()
    {
        var clip = new PixelBlock(24, 20, 32, 28);

        Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(
                new Vector2(clip.Left, clip.Top), new Vector2(clip.Width, clip.Height)));
            frame.DrawLine(
                RenderPass.Ui,
                [
                    new Vector2(-20, 34),
                    new Vector2(TargetWidth + 20, 34),
                    new Vector2(40, -20),
                    new Vector2(40, TargetHeight + 20),
                ],
                width: 6,
                Ink);
        });

        Assert.That(InkOutside(clip), Is.Zero, "ink outside the clip");
    }

    // A segment the clip leaves nothing of costs the GPU nothing and is not counted as drawn, so the counts
    // say what was really drawn.
    [Test]
    public void DrawLine_WithASegmentWhollyOutsideTheClip_DrawsOnlyTheRest()
    {
        var report = Draw(frame =>
        {
            frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(24, 20), new Vector2(32, 28)));
            frame.DrawLine(
                RenderPass.Ui,
                [new Vector2(0, 0), new Vector2(8, 4), new Vector2(32, 30), new Vector2(48, 36)],
                width: 4,
                Ink);
        });

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(2), "line segments drawn");
            Assert.That(report.LineDrawCalls, Is.EqualTo(1), "line draw calls");
        });
    }

    [Test]
    public void DrawLine_ThroughThreePoints_DrawsTwoSegmentsInOneDrawCall()
    {
        var report = Draw(frame =>
            frame.DrawLine(
                RenderPass.Ui,
                [new Vector2(8, 8), new Vector2(24, 8), new Vector2(24, 24)],
                width: 2,
                Ink));

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(2), "line segments drawn");
            Assert.That(report.LineBatches, Is.EqualTo(1), "line batches");
            Assert.That(report.LineDrawCalls, Is.EqualTo(1), "line draw calls");
            Assert.That(report.Passes[(int)RenderPass.Ui].LineSegmentsDrawn, Is.EqualTo(2), "the Ui pass's own count");
        });
    }

    // Many lines under many clips are still one draw call: the clip travels in each segment's record rather
    // than as a scissor, which would end a batch wherever the clip changed (progress.md, T3).
    [Test]
    public void DrawLine_OnceUnderEachOfManyClips_IsStillOneDrawCall()
    {
        const int Plots = 16;

        var report = Draw(frame =>
        {
            for (var plot = 0; plot < Plots; plot++)
            {
                frame.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(plot * 4, 0), new Vector2(4, TargetHeight)));
                frame.DrawLine(
                    RenderPass.Ui,
                    [new Vector2(plot * 4, 8), new Vector2((plot * 4) + 4, 40), new Vector2(plot * 4, 72)],
                    width: 2,
                    Ink);
            }
        });

        Assert.Multiple(() =>
        {
            Assert.That(report.LineSegmentsDrawn, Is.EqualTo(Plots * 2), "line segments drawn");
            Assert.That(report.LineDrawCalls, Is.EqualTo(1), "line draw calls");
        });
    }

    // The frame path allocates nothing while every series moves: the segment records go into buffers made
    // once with the renderer, and the points come from the caller's own array (goal.md, Performance).
    [Test]
    public void DrawLine_FrameAfterFrameWithEverySeriesMoving_AllocatesNothing()
    {
        // As few frames as the other frame loops in this project, for the same reason: a frame is slow where
        // the GPU is software, and only the very first frame was ever seen to allocate.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        const int Series = 16;
        const int PointsPerSeries = 9;
        var points = new Vector2[PointsPerSeries];

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            _renderer.BeginFrame(_target, Background, clears: 1);
            _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
            for (var series = 0; series < Series; series++)
            {
                _renderer.ClipTo(RenderPass.Ui, new ClipRect(new Vector2(8, 8), new Vector2(80, 64)));
                FillTheSeries(points, series, frame);
                _renderer.DrawLine(RenderPass.Ui, points, width: 2, Ink, sortKey: series);
            }

            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        });

        Assert.That(allocated, Is.Zero);
    }

    // One series of a moving chart: each point a column further right, the whole series a pixel further down
    // every frame, so no frame draws the frame before's segments.
    private static void FillTheSeries(Vector2[] points, int series, int frame)
    {
        for (var point = 0; point < points.Length; point++)
        {
            points[point] = new Vector2(
                8 + (point * 9), 8 + ((series + frame + (point * 7)) % 60));
        }
    }

    [Test]
    public void DrawLine_ThroughOnePoint_IsRefused()
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
            Assert.That(
                () => _renderer.DrawLine(RenderPass.Ui, [new Vector2(8, 8)], width: 2, Ink),
                Throws.ArgumentException);
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void DrawLine_AtAWidthThatIsNotAMeasure_IsRefused(float width)
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
            Assert.That(
                () => _renderer.DrawLine(RenderPass.Ui, [new Vector2(8, 8), new Vector2(16, 8)], width, Ink),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawLine_ThroughAPointThatIsNotAPlace_IsRefused()
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
            Assert.That(
                () => _renderer.DrawLine(
                    RenderPass.Ui, [new Vector2(8, 8), new Vector2(float.NaN, 8)], width: 2, Ink),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawLine_IntoThePassThatDrawsNothing_IsRefused()
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            Assert.That(
                () => _renderer.DrawLine(
                    RenderPass.Shadows, [new Vector2(8, 8), new Vector2(16, 8)], width: 2, Ink),
                Throws.InstanceOf<ArgumentOutOfRangeException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawLine_WithNoFrameRunning_IsRefused() =>
        Assert.That(
            () => _renderer.DrawLine(RenderPass.Ui, [new Vector2(8, 8), new Vector2(16, 8)], width: 2, Ink),
            Throws.InvalidOperationException);

    [Test]
    public void DrawLine_IntoAPassGivenNoCamera_IsRefused()
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            Assert.That(
                () => _renderer.DrawLine(
                    RenderPass.Overlays, [new Vector2(8, 8), new Vector2(16, 8)], width: 2, Ink),
                Throws.InvalidOperationException);
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawLine_PastTheFramesOwnLimit_IsRefused()
    {
        var points = new Vector2[SegmentsPerFrame + 2];
        for (var point = 0; point < points.Length; point++)
        {
            points[point] = new Vector2(8 + (point % 2), 8 + (point % 3));
        }

        _renderer.BeginFrame(_target, Background, clears: 1);
        try
        {
            _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
            Assert.That(
                () => _renderer.DrawLine(RenderPass.Ui, points, width: 2, Ink),
                Throws.InvalidOperationException);
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // A caller that catches the refusal and draws on gets none of the line rather than the part that fitted.
    [Test]
    public void DrawLine_PastTheFramesOwnLimit_LeavesTheLineOutWholeAndDrawsTheNext()
    {
        var tooMany = new Vector2[SegmentsPerFrame + 2];
        for (var point = 0; point < tooMany.Length; point++)
        {
            tooMany[point] = new Vector2(40 + (point % 2), 40 + (point % 3));
        }

        Draw(frame =>
        {
            Assert.That(
                () => frame.DrawLine(RenderPass.Ui, tooMany, width: 2, Ink), Throws.InvalidOperationException);
            frame.DrawLine(RenderPass.Ui, [new Vector2(8, 10), new Vector2(32, 10)], LogicalWidth, Ink);
        });

        AssertOnlyThisBlockIsInked(new PixelBlock(6, 8, 28, 4));
    }

    // The points a line is drawn through and the width it is drawn at, as the interface would hand them over
    // at that display scale: logical units multiplied by the scale's exact ratio.
    private static Vector2 Scaled(int x, int y, int numerator, int denominator) =>
        new(Pixels(x, numerator, denominator), Pixels(y, numerator, denominator));

    private static int Pixels(int logical, int numerator, int denominator) => logical * numerator / denominator;

    private static Vector2 Away(Vector2 from, int degrees, float distance)
    {
        var radians = degrees * MathF.PI / 180f;
        return from + (new Vector2(MathF.Cos(radians), MathF.Sin(radians)) * distance);
    }

    private FrameReport Draw(Action<IRenderer> drawing)
    {
        _renderer.BeginFrame(_target, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        drawing(_renderer);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return report;
    }

    private bool InkedAt(int x, int y) => ColourAt(x, y) == Ink;

    private Rgba ColourAt(int x, int y)
    {
        var pixel = _pixels.AsSpan(((y * TargetWidth) + x) * OffscreenTarget.BytesPerPixel);
        return new Rgba(pixel[0], pixel[1], pixel[2], pixel[3]);
    }

    private void AssertOnlyThisBlockIsInked(PixelBlock block) =>
        Assert.Multiple(() =>
        {
            Assert.That(
                Tests.Pixels.CountOtherThan(_pixels, TargetWidth, block, Ink),
                Is.Zero,
                "pixels of the block that are not the line's colour");
            Assert.That(InkOutside(block), Is.Zero, "pixels outside the block that are not the background");
        });

    // How many pixels outside the block are not the background, which is how a test says that nothing was
    // drawn beyond where it should have been.
    private int InkOutside(PixelBlock block)
    {
        var outside = 0;
        for (var y = 0; y < TargetHeight; y++)
        {
            for (var x = 0; x < TargetWidth; x++)
            {
                var inTheBlock = x >= block.Left && x < block.Left + block.Width
                    && y >= block.Top && y < block.Top + block.Height;
                outside += !inTheBlock && ColourAt(x, y) != Background ? 1 : 0;
            }
        }

        return outside;
    }

    private int InkInside(PixelBlock block) =>
        (block.Width * block.Height) - Tests.Pixels.CountOtherThan(_pixels, TargetWidth, block, Background);

    private List<int> ColumnsWithNoInk((int First, int Last) columns)
    {
        var empty = new List<int>();
        for (var x = columns.First; x <= columns.Last; x++)
        {
            if (!ColumnHasInk(x))
            {
                empty.Add(x);
            }
        }

        return empty;
    }

    private List<int> RowsWithNoInk((int First, int Last) rows)
    {
        var empty = new List<int>();
        for (var y = rows.First; y <= rows.Last; y++)
        {
            if (!RowHasInk(y))
            {
                empty.Add(y);
            }
        }

        return empty;
    }

    private bool ColumnHasInk(int x)
    {
        for (var y = 0; y < TargetHeight; y++)
        {
            if (InkedAt(x, y))
            {
                return true;
            }
        }

        return false;
    }

    private bool RowHasInk(int y)
    {
        for (var x = 0; x < TargetWidth; x++)
        {
            if (InkedAt(x, y))
            {
                return true;
            }
        }

        return false;
    }

    // The pixels whose centres lie that far inside a circle and hold no ink: empty means the circle is filled.
    private List<(int X, int Y)> PixelsWithNoInkWithin(Vector2 middle, float radius)
    {
        var missing = new List<(int X, int Y)>();
        for (var y = 0; y < TargetHeight; y++)
        {
            for (var x = 0; x < TargetWidth; x++)
            {
                var centre = new Vector2(x + 0.5f, y + 0.5f);
                if (Vector2.Distance(centre, middle) <= radius && !InkedAt(x, y))
                {
                    missing.Add((x, y));
                }
            }
        }

        return missing;
    }

    // The pixel columns and rows a segment's own ends span, which every one of them must hold ink in.
    private static (int First, int Last) ColumnsBetween(Vector2 from, Vector2 to) =>
        ((int)MathF.Ceiling(MathF.Min(from.X, to.X)), (int)MathF.Floor(MathF.Max(from.X, to.X)) - 1);

    private static (int First, int Last) RowsBetween(Vector2 from, Vector2 to) =>
        ((int)MathF.Ceiling(MathF.Min(from.Y, to.Y)), (int)MathF.Floor(MathF.Max(from.Y, to.Y)) - 1);

    // Everything the line can reach, rounded out to whole pixels: the quad a segment is drawn as reaches half
    // a width along its own direction and half a width across it, so the corner furthest out in either axis is
    // half a width times the two together.
    private static PixelBlock BoxAround(Vector2 from, Vector2 to, float width)
    {
        var run = to - from;
        var span = run.Length();
        var reach = width / 2f * (MathF.Abs(run.X) + MathF.Abs(run.Y)) / span;
        var left = (int)MathF.Floor(MathF.Min(from.X, to.X) - reach);
        var top = (int)MathF.Floor(MathF.Min(from.Y, to.Y) - reach);
        var right = (int)MathF.Ceiling(MathF.Max(from.X, to.X) + reach);
        var bottom = (int)MathF.Ceiling(MathF.Max(from.Y, to.Y) + reach);
        return new PixelBlock(left, top, right - left, bottom - top);
    }
}
