// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>bind-load</c> scene: a world of entities on the simulation's own thread publishing a row each,
/// a view model the frame fills from that publication, and a table bound to it and laid out every frame
/// (work/m5-data-binding/goal.md, <c>Performance</c>). The frame does the binding work a game's would -
/// take the newest rows, compare them, lay out what changed and write the draw list - and reports what it
/// cost through the host's own frame report.
/// </summary>
internal sealed class BindLoad : IDisposable
{
    /// <summary>The size the shipped scene draws at (goal.md, <c>Performance</c>).</summary>
    internal const int SceneWidth = 2_560;

    /// <inheritdoc cref="SceneWidth"/>
    internal const int SceneHeight = 1_440;

    private const int Workers = 2;
    private const int RowHeight = 24;
    private const int ColumnWidth = 160;
    private const int PixelSize = 8;

    // The columns a row shows: the entity it is, and every value it carries.
    private const int Columns = BindLoadModule.ValuesPerEntity + 1;

    // Long enough that only a session that never gets there runs it out: 10 seconds ran out once on a slow
    // hosted Windows machine. Nothing is measured over this wait, so it is no budget.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(60);

    private readonly JsonLinesLog _log = new(Stream.Null, 0, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly BindLoadModule _module;
    private readonly BindLoadView _view;
    private readonly TableWidget _table;
    private readonly WidgetTree _tree;
    private readonly UiDrawList _list;
    private readonly int _rate;
    private readonly int _width;
    private readonly int _height;

    private GameHost _host = null!;
    // The GPU frame the last host frame completed, or -1 before the first one.
    private long _lastFrame = -1;
    private long _frames;
    private long _changes;
    private long _compared;
    private long _rebuilt;
    private long _framesWithNewRows;

    /// <summary>
    /// The scene at <paramref name="rows"/> entities, <paramref name="changedPerTick"/> of their rows changed
    /// a tick, with the simulation running at <paramref name="rate"/> ticks a second, drawn in a window
    /// <paramref name="width"/> by <paramref name="height"/> pixels.
    /// </summary>
    internal BindLoad(int rows, int changedPerTick, int rate, int width, int height)
    {
        _module = new BindLoadModule(rows, changedPerTick);
        _rate = rate;
        _width = width;
        _height = height;
        _view = new BindLoadView(PublicationHandover<BindLoadRow>.MinimumBufferCount, rows);
        Span<int> columnWidths = stackalloc int[Columns];
        columnWidths.Fill(ColumnWidth);
        _table = new TableWidget(
            new BoundValues<BindLoadView>(_view).Rows(nameof(BindLoadView.Values), _view.Rows),
            columnWidths,
            RowHeight,
            new FixedAdvanceFace(),
            PixelSize);
        _tree = new WidgetTree();
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Grow = 1 },
            _table,
            id: "bound-table");

        // The buffers are the caller's, sized once for the most a frame can write: one row background and one
        // box a cell, a glyph run a cell, and the most glyphs a cell's text can hold. One more row than the
        // window shows, for the part-row a scrolled view holds, and one spare.
        var rowSlots = (height / RowHeight) + 2;
        _list = new UiDrawList(
            new DrawQuad[rowSlots * (1 + Columns)],
            new DrawGlyphRun[rowSlots * Columns],
            new LaidOutGlyph[rowSlots * Columns * TableWidget.CharactersPerCell]);
    }

    /// <summary>
    /// The frames of the pass that found rows the simulation had published since the last one, which are the
    /// frames that did any binding work at all.
    /// </summary>
    internal long FramesWithNewRows => _framesWithNewRows;

    /// <summary>What a pass did, in one line, for whoever reads a report of it.</summary>
    internal string Produced => FormattableString.Invariant(
        $"{_frames} frames over {_module.Rows} rows by {Columns} columns, {_framesWithNewRows} of them with rows the simulation had just published, {_changes} changes applied, {_rebuilt} rows laid out again");

    /// <summary>
    /// Opens the host offscreen, starts the load's world on the simulation thread and binds the table to the
    /// view model the frame fills, leaving the session running at the scene's rate.
    /// </summary>
    /// <exception cref="TimeoutException">The session did not reach the scene's speed.</exception>
    internal void Start()
    {
        _host = new GameHost(
            _log,
            new RendererSettings(1, Workers, RendererSettings.DefaultUploadBytesPerFrame),
            _width,
            _height);
        _host.StartSimulation(Workers, 80, 1, jobs =>
        {
            var world = new WorldBuilder([_module])
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, 8),
                Jobs = jobs,
                ChunkSize = 16,
                MaximumLiveEntityIds = _module.Rows,
                StartingEntityRows = _module.Rows,
                StartingEntityCommands = _module.Rows,
                TimedTickCapacity = 1,
                HashTickCapacity = 64,
            }.Build();
            _host.OpenView(
                BindLoadModule.RowsId,
                _view.Handover,
                () => _view.Subscribe(world),
                () => world.Unsubscribe(BindLoadModule.RowsId),
                this.Draw);
            var session = OnePlayerSession.Over(world, null);
            return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
        });

        // The world's first tick spawns every entity, and the tick after it is the first to publish rows a
        // frame can bind: a frame before that would have nothing to compare.
        Until(() => _host.Tick > 1);
        _host.QueueSpeed(_rate);
        Until(() => _host.TryReadSpeed(out _, out _));
    }

    /// <summary>
    /// Runs one frame to GPU completion, binding the newest rows the simulation published and laying the
    /// table out over them.
    /// </summary>
    internal void Frame()
    {
        var render = _host.NextFrame(default);
        _host.WaitForFrame();
        _lastFrame = render.CompletedFrame;
        _frames++;
        _changes += _host.Report.BindingChanges;
        _compared += _host.Report.RowsCompared;
        _rebuilt += _host.Report.RowsRebuilt;
        if (_host.Report.RowsCompared > 0)
        {
            _framesWithNewRows++;
        }
    }

    /// <summary>What the pass got wrong, each in one line, or nothing when it held every requirement.</summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_view.Handover.ReaderWaits + _view.Handover.SimWaits != 0)
        {
            faults.Add("A frame or a tick waited for the other over the publication.");
        }

        if (_framesWithNewRows == 0 || _changes == 0 || _rebuilt == 0)
        {
            faults.Add("No frame of the pass bound rows the simulation had published.");
        }

        return faults;
    }

    /// <summary>
    /// What the pass bound, as one JSON object: the frames it ran, how many of them found rows the
    /// simulation had just published, what those frames compared, applied and laid out again, and the host's
    /// own report of the last of them (goal.md, <c>Visibility</c>).
    /// </summary>
    internal string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", _host.GpuBackend);
            json.WriteNumber("rows", _module.Rows);
            json.WriteNumber("columns", Columns);
            json.WriteNumber("changedPerTick", _module.ChangedPerTick);
            json.WriteNumber("requestedRate", _rate);
            json.WriteNumber("frames", _frames);
            json.WriteNumber("framesWithNewRows", _framesWithNewRows);
            json.WriteNumber("bindingChanges", _changes);
            json.WriteNumber("rowsCompared", _compared);
            json.WriteNumber("rowsRebuilt", _rebuilt);
            json.WriteNumber("publicationWaits", _view.Handover.ReaderWaits);
            json.WriteNumber("simWaits", _view.Handover.SimWaits);
            json.WriteNumber("lastFrame", _lastFrame);
            json.WritePropertyName("frame");
            json.WriteRawValue(_host.Report.ToJson());
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    public void Dispose()
    {
        _host?.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }

    private static void Until(Func<bool> done)
    {
        if (!SpinWait.SpinUntil(done, GiveUpAfter))
        {
            throw new TimeoutException(FormattableString.Invariant(
                $"The bind-load session failed to reach the requested state within {GiveUpAfter}."));
        }
    }

    // The frame's own binding work, on the frame thread: the rows the reader copied out of the publication
    // go into the bound list, the table lays out the rows of its window that changed, and the frame reports
    // what that cost through the host's frame report.
    private void Draw(ViewFrame frame, ViewLease<BindLoadRow> lease)
    {
        _view.Values.Take(lease.Rows);
        _tree.LayOut(_width, _height);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
        frame.ReportBinding(_view.Values.ChangesApplied, _view.Values.RowsCompared, _table.RowsRebuilt);
    }
}
