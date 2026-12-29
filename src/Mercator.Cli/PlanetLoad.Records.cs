// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Render;

namespace Mercator.Cli;

/// <summary>
/// The records the lit planet scene hands over: the surface they describe, where they are written, and the
/// two ways a frame gets a full set of them to the GPU.
/// </summary>
public sealed partial class PlanetLoad
{
    // Which cells are land and what colour each cell is, from the cell's own direction alone: three waves
    // across the sphere and three finer ones over them, which break the land into continents, coasts and
    // islands without the surface repeating. Nothing about the pattern is the game's; it is a shape to
    // measure the frame over and to look at.
    private void LayOutTheSurface()
    {
        for (var cell = 0; cell < _planet.Cells; cell++)
        {
            var at = _planet.CellCentres[cell];
            var ground = MathF.Sin((3f * at.X) + 1.3f)
                + MathF.Sin((2.7f * at.Y) - 0.6f)
                + MathF.Sin((2.2f * at.Z) + 2.1f)
                + (0.7f * MathF.Sin((6.1f * at.X) - (4.3f * at.Z) + 0.9f))
                + (0.5f * MathF.Sin((9.7f * at.Y) + (5.3f * at.X) - 2.4f))
                + (0.4f * MathF.Sin(17f * at.X * at.Y * at.Z));
            if (ground > 0f)
            {
                _rise[cell] = LandOverSea;

                // Greener the higher the ground stands, which gives the continents an inside and a coast.
                var green = (byte)(110 + (40 * MathF.Min(ground, 1f)));
                _colours[cell] = new Rgba(70, green, 60, 255);
            }
            else
            {
                _colours[cell] = new Rgba(14, 42, 96, 255);
            }
        }
    }

    // The records as they stand on a frame: every cell's colour, and its land raised by the swell, which
    // makes each replacement a set the GPU has not held before. The per-cell work of the whole scene, run on
    // the frame in one shape and on the scene's own thread in the other.
    private void WriteTheRecords(CellRecord[] into, long frame)
    {
        var swell = 1f + (Swell * MathF.Sin(frame % SwellFrames * (2f * float.Pi / SwellFrames)));
        for (var cell = 0; cell < into.Length; cell++)
        {
            into[cell] = new CellRecord(_colours[cell], _rise[cell] * swell, 0f);
        }
    }

    // The on-the-frame shape: the frame writes a record for every cell and the engine checks and packs every
    // one of them on this thread too, both timed apart so a captured hitch says which of the two it went on.
    private void FillAndReplaceOnThisFrame()
    {
        using (this.OpenZone(FillZone))
        {
            this.WriteTheRecords(_written, FramesRun);
        }

        using (this.OpenZone(ReplaceZone))
        {
            _records.Replace(_written);
        }

        _replacements++;
    }

    // The off-the-frame shape: the set the other thread has finished goes to the engine, and that thread is
    // set writing the next one into the array this frame just stopped using. The hand-over itself is a call
    // that counts the records and queues the work; nothing in it grows with the number of cells.
    private void HandTheWrittenRecordsOver()
    {
        (_written, _beingWritten) = (_beingWritten, _written);
        using (this.OpenZone(HandOverZone))
        {
            _records.ReplaceOffTheFrame(_written);
        }

        _replacements++;
        Volatile.Write(ref _writeForFrame, FramesRun);
        _prepare!.Wake();
    }

    // One pass of the thread that writes records. It writes into the array no frame and no packing is
    // reading: the frame swapped the two over before it woke this thread, and the engine has the set it was
    // handed, so the two never meet on one array.
    private void WriteTheNextRecords() =>
        this.WriteTheRecords(_beingWritten, Volatile.Read(ref _writeForFrame));
}
