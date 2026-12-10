// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// The <c>field-image</c> scenario: a tick that draws one 2,048 x 2,048 grid of whole numbers as a picture
/// and writes it to a file. It reaches the rasterizer and the encoder only through Economicon.Core's public
/// API, as a mod does. Public so the tests and the suite can run it, as <see cref="DiagLoad"/> is.
/// </summary>
/// <remarks>
/// The grid, the rasterizer's pixel buffer, the encoder's row buffer and the file are all made once, at
/// setup: a tick draws and writes and nothing else. Making a picture is a tool path between ticks of a world
/// and never part of one, which is why its cost is measured a whole image at a time.
/// </remarks>
public sealed class FieldImageLoad : IDisposable
{
    /// <summary>
    /// The side of the scenario's grid: 2,048 cells, the size the budget was measured at
    /// (work/m2-field-images/goal.md, <c>Performance</c>).
    /// </summary>
    public const int SideCells = 2_048;

    // A 64 KiB buffer, the size the encoder cuts its pixel-data chunks into, so its small writes (the
    // signature, the header and IEND) reach the operating system beside the pixel data they belong to rather
    // than on their own.
    private const int FileBufferBytes = 64 * 1024;

    private readonly FieldRasterizer _rasterizer = new();
    private readonly PngEncoder _encoder = new();
    private readonly long[] _values;
    private readonly int _width;
    private readonly int _height;
    private readonly FileStream _file;

    /// <summary>The scenario's own grid: <see cref="SideCells"/> by <see cref="SideCells"/>.</summary>
    public FieldImageLoad()
        : this(SideCells, SideCells)
    {
    }

    /// <summary>
    /// A grid of <paramref name="width"/> by <paramref name="height"/> cells, for a caller that wants the
    /// tick without the scenario's size: the values span the whole range and the work is the same at any size.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A dimension is below 1, or the grid holds more cells than <see cref="PngEncoder.MaxPixels"/>.
    /// </exception>
    public FieldImageLoad(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var cells = (long)width * height;
        if (cells > PngEncoder.MaxPixels)
        {
            throw new ArgumentOutOfRangeException(
                nameof(width),
                cells,
                $"A grid of {width} by {height} holds {cells} cells; a field image holds at most "
                + $"{PngEncoder.MaxPixels}.");
        }

        _width = width;
        _height = height;
        _values = SpanningTheWholeRange((int)cells);

        // The scenario's own scratch file, opened once here and rewound before every tick, so a tick pays for
        // writing a picture and not for opening a file (which allocates, and so could not meet the bench's
        // rule at all). It is deleted on dispose: the suite holds what a pass made only until the pass is over.
        _file = new FileStream(
            Path.Combine(Path.GetTempPath(), $"economicon-field-image-{Guid.NewGuid():N}.png"),
            FileMode.Create,
            FileAccess.Write,
            FileShare.Read,
            FileBufferBytes);
    }

    /// <summary>The file the ticks write their picture to.</summary>
    public string FilePath => _file.Name;

    /// <summary>
    /// The grid every tick draws: whole numbers rising in even steps from <see cref="long.MinValue"/> to
    /// <see cref="long.MaxValue"/>, so every stop of the ramp is reached and the picture compresses as a real
    /// field's would.
    /// </summary>
    public ReadOnlySpan<long> Values => _values;

    /// <summary>
    /// The bytes every tick so far has written, which is one picture a tick; zero until the first tick. Read
    /// after a pass to prove the pass ran: a pass that skipped a tick, or ran one twice, reaches another
    /// number, and the file itself holds one picture however many ticks wrote it.
    /// </summary>
    public long BytesWritten { get; private set; }

    /// <summary>Draws the grid and writes it over the picture the tick before left.</summary>
    public void RunTick()
    {
        // Rewound rather than truncated: every tick draws the same grid, so every picture is the same length
        // and the file holds exactly one of them at the end of a pass.
        _file.Position = 0;

        var image = _rasterizer.Render(_width, _height, _values);
        _encoder.Write(_file, _width, _height, image.Pixels);

        // The buffer is handed over inside the tick: a tick that left a part-written picture in it would
        // charge the tick after it for the rest.
        _file.Flush();
        BytesWritten += _file.Position;
    }

    public void Dispose()
    {
        var path = _file.Name;
        _file.Dispose();
        File.Delete(path);
    }

    // Even steps from one end of the range to the other, walked in unsigned arithmetic because the distance
    // between the ends is wider than a long: the first cell is the lowest value there is and the last the
    // highest, so the rasterizer's range is the whole range and every stop of the ramp gets about as many
    // cells as every other.
    private static long[] SpanningTheWholeRange(int cells)
    {
        var values = new long[cells];
        var step = cells == 1 ? 0 : ulong.MaxValue / (ulong)(cells - 1);
        for (var cell = 0; cell < cells; cell++)
        {
            values[cell] = unchecked((long)((ulong)long.MinValue + ((ulong)cell * step)));
        }

        // The step is the distance divided down, so the last cell falls a little short of the top; the
        // highest value is set outright so the range the picture is drawn over is exactly the type's.
        values[cells - 1] = long.MaxValue;

        return values;
    }
}
