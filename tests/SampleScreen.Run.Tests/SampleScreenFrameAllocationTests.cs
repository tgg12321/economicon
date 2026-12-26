// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Content;
using Economicon.Core;
using Economicon.Samples;
using Economicon.Sim;
using Economicon.Testing;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What a warmed frame of the sample's screen allocates while its ten thousand rows are at their busiest: a
/// publication whose every row moved, taken into the view model, the table scrolled and sorted, a point
/// recorded in each of the chart's series, the whole screen laid out and written to a draw list, and the
/// thread that carries its glyphs to the GPU woken for the ones the frame could not draw. Nothing on that
/// path may allocate, because a collection is a hitch (goal.md, <i>a warmed frame allocates 0 bytes while
/// the table scrolls, sorts and takes changed rows</i>).
/// </summary>
/// <remarks>
/// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture, and the
/// screen is laid out at a reduced size, which is the size this goal measures at: the budgeted full-size run
/// is work/m5-acceptance's.
/// </remarks>
[TestFixture]
[NonParallelizable]
internal sealed class SampleScreenFrameAllocationTests
{
    /// <summary>The reduced size the frames are laid out at, which is half the screen's own size.</summary>
    private const int Width = 960;

    private const int Height = 540;

    private const string Table = "samplescreen:entries";

    /// <summary>
    /// Frames before the count starts: enough for every buffer on the path to have grown to the ten thousand
    /// rows and for each of the four columns to have been sorted by at least once, because the keys of a
    /// whole-number column and of a fixed-point one are read into the same array and it grows on first use.
    /// </summary>
    private const int WarmUpFrames = 16;

    private const int MeasuredFrames = 8;

    /// <summary>How many columns the layout file gives the table, which is one per field of a row.</summary>
    private const int Columns = 4;

    private PackSet _packs = null!;
    private FontLibrary _fonts = null!;
    private JsonLinesLog _log = null!;
    private ScreenView _view = null!;
    private UiDrawList _list = null!;
    private PublishedEntry[] _entries = null!;
    private PublishedLine[] _lines = null!;
    private PublishedRange[] _range = null!;
    private GlyphWorkThread _glyphWork = null!;
    private int _passes;

    [SetUp]
    public void OpenTheScreen()
    {
        _log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        _packs = SampleScreenRun.OpenPacks(modded: false, SampleScreenRun.BesideTheProgram);
        var (screens, themes, _) = SampleScreenRun.TheScreensOf(_packs);
        _fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleScreenRun.LargestFontBytes, _log.CreateLogger("engine:text"));
        var font = SampleScreenRun.TheFontOf(_packs, _fonts);
        _view = new ScreenView(
            screens,
            new NamespacedId(SampleScreenArguments.DefaultScreen),
            SampleScreenRun.TheFaceOf(_fonts, font),
            SampleScreenRun.PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(SampleScreenRun.ScreenTheme),
            () => Assert.Fail("The screen ordered a step from a test that wired none."));
        _entries = new PublishedEntry[SampleScreenModule.DefaultEntries];
        for (var row = 0; row < _entries.Length; row++)
        {
            _entries[row].Number = row;
            _entries[row].Group = row % SampleScreenModule.EntryGroups;
        }

        _lines = new PublishedLine[SampleScreenModule.DefaultLines];
        _range = new PublishedRange[1];
        _list = ADrawList();

        // The thread a run wakes for the glyphs its frame could not draw. It counts its passes rather than
        // rasterizing: what is measured here is the frame thread, and what the frame does for the glyphs is
        // wake this one and go on (design section 4.2).
        _glyphWork = new GlyphWorkThread(() => Interlocked.Increment(ref _passes));
    }

    [TearDown]
    public void CloseTheScreen()
    {
        _glyphWork.Dispose();
        _packs.Dispose();
        _log.Dispose();
    }

    /// <summary>
    /// The whole frame path at once, because that is what a run does every frame: a publication whose every
    /// row moved, a turn of the wheel, a sort by one column after another, a point in each of the chart's
    /// series, the layout and draw list the frame writes, and the glyph thread woken for what it could not
    /// draw.
    /// </summary>
    [Test]
    public void Frame_WhileTheTableScrollsSortsAndTakesChangedRows_AllocatesNothing()
    {
        // One frame before the rest, because the wheel and a header press go through the pointer and a tree
        // that has never been laid out has no pixels to report one at. Both are checked here rather than
        // inside the measured runs: a frame whose wheel and sort were refused would allocate nothing either.
        _view.ShowEntries(0, _entries);
        ShowTheSpread(0);
        _view.Draw(Width, Height, _list);
        Assert.That(_view.Tree.ScrollBy(Table, -1, 0), Is.EqualTo(InputRefusal.None), "the wheel reached it");
        Assert.That(_view.Tree.SortBy(Table, 0, 0), Is.EqualTo(InputRefusal.None), "and so did the header");

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            MoveEveryReading(frame);
            _view.ShowEntries(frame, _entries);
            ShowTheSpread(frame);
            _view.Show(frame, _lines);
            _view.Tree.ScrollBy(Table, -1, frame);
            _view.Tree.SortBy(Table, frame % Columns, frame);
            _view.Draw(Width, Height, _list);
            _glyphWork.Wake();
        });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_view.Tree.RowsLaidOut, Is.GreaterThan(0), "and the last frame laid rows out");
            Assert.That(
                TheChart().Report.PointsDrawn,
                Is.GreaterThan(0),
                "and drew the chart's series, so the zero is a zero over a frame that drew the chart");
            Assert.That(
                ThePassesTheGlyphThreadRan(),
                Is.GreaterThan(0),
                "and the glyph thread it woke really ran, so the zero is a zero over a frame that woke it");
        });
    }

    /// <summary>
    /// And the frame worked on the rows the table's box shows and no more, so the zero above is a zero over
    /// the work a real frame does and not over a frame that laid nothing out.
    /// </summary>
    [Test]
    public void RowsLaidOut_AFrameOfTheScreenAtTheReducedSize_IsFarFewerThanThePublicationsRows()
    {
        _view.ShowEntries(0, _entries);
        _view.Show(0, _lines);

        _view.Draw(Width, Height, _list);

        Assert.Multiple(() =>
        {
            Assert.That(_view.Tree.RowsLaidOut, Is.GreaterThan(0), "the frame laid rows out");
            Assert.That(_view.Tree.RowsLaidOut, Is.LessThan(MostRowsAReducedFrameLaysOut));
        });
    }

    // How many passes the glyph thread has run. A frame wakes it and never waits for it, so the count is
    // read once a pass has got as far as finishing rather than straight after the last frame.
    private int ThePassesTheGlyphThreadRan()
    {
        SpinWait.SpinUntil(() => Volatile.Read(ref _passes) > 0, TimeSpan.FromSeconds(10));
        return Volatile.Read(ref _passes);
    }

    /// <summary>
    /// The rows a frame at the reduced size can lay out: the screen's whole height at the table's row height,
    /// plus the part-row at each end, plus every line of the list beside it.
    /// </summary>
    private static int MostRowsAReducedFrameLaysOut => (Height / 56) + 2 + SampleScreenModule.DefaultLines;

    // A spread that moves every publication, which is what the simulation's own does: both of the chart's
    // series record a point of a tick of their own on every measured frame.
    private void ShowTheSpread(int frame)
    {
        _range[0].Highest = Fixed64.FromRaw(SampleScreenModule.DefaultLines + frame);
        _range[0].Lowest = Fixed64.FromRaw(frame);
        _view.ShowTheRange(frame, _range);
    }

    private LineChartWidget TheChart() =>
        _view.Tree.StateOf<LineChartWidget>(_view.Tree.WidgetOf("samplescreen:spread"));

    // Every row's reading and its share moved, which is what one tick of the sample's simulation does to all
    // ten thousand of them: the most a take can have to report.
    private void MoveEveryReading(int frame)
    {
        for (var row = 0; row < _entries.Length; row++)
        {
            var reading = Fixed64.FromRaw(_entries[row].Number + frame);
            _entries[row].Reading = reading;
            _entries[row].Share = reading;
        }
    }

    // Room for everything a frame at the reduced size writes, sized as generously as a test needs: the list
    // writes a quad and a run a row, the table a quad and a run a cell with a background quad a row, and
    // every other widget a few quads and one run of its own.
    private static UiDrawList ADrawList() =>
        new(new DrawQuad[1024],
            new DrawGlyphRun[1024],
            new LaidOutGlyph[1024 * TableWidget.CharactersPerCell],
            new DrawPolyline[4],
            new Vector2[4 * Width]);
}
