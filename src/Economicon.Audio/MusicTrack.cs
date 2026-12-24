// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>
/// One music track open for playing: a file read forwards in blocks on a thread of its own, decoded and put
/// at the mixer's own rate into a ring of samples the frame thread reads without waiting for anything
/// (work/engine-audio/progress.md, T6). The track holds its ring and one block, however long the file is.
/// </summary>
/// <remarks>
/// One thread fills the ring and one thread empties it, and they share no lock: the frame thread never waits
/// on a file, a decoder or a lock (goal.md, *Performance*). Only one voice may read a track at a time.
/// </remarks>
internal sealed class MusicTrack : IDisposable
{
    /// <summary>
    /// How many blocks of the mixer's frames the ring holds, which is how far ahead the track is decoded.
    /// Eight blocks is 32,768 frames, 256 KB at the mixer's two channels and about 0.68 seconds of it: inside
    /// the 400 ms to 2 s the established engines keep ahead, and a whole number of the blocks the decoder
    /// reads (work/engine-audio/progress.md, T6).
    /// </summary>
    public const int BlocksAhead = 8;

    /// <summary>Frames of the mixer's own rate the ring holds at once.</summary>
    public const int RingFrames = BlocksAhead * ISoundBlocks.BlockFrames;

    private readonly ISoundBlocks _blocks;
    private readonly bool _loops;
    private readonly float[] _ring = new float[RingFrames * Mixer.Channels];
    private readonly float[] _source;
    private readonly float[] _previous = new float[Mixer.Channels];
    private readonly float[] _current = new float[Mixer.Channels];
    private readonly ManualResetEventSlim _space = new(initialState: true);
    private readonly Thread _decoding;

    // Frames of the file one output frame steps through: a file recorded at another rate than the mixer's is
    // read faster or slower, and the frame between two of its own is interpolated.
    private readonly double _step;

    // Written by the thread that decodes and read by the thread that mixes, and the other way about. Both
    // only ever grow, so the difference between them is what the ring holds and neither wraps in a run.
    private long _written;
    private long _read;

    // Set by the decoding thread after its last write, so a mixing thread that sees it also sees every frame
    // the track ever held.
    private volatile bool _decoded;

    private volatile bool _closed;

    // The decoding thread's own state: where it has got to in the block it last read, and whether it has
    // read the pair of frames the first output frame falls between.
    private int _sourceFrames;
    private int _sourceAt;
    private bool _primed;

    // How far between the pair of the file's frames the next output frame falls, from none of the way to
    // all of it.
    private double _fraction;

    private MusicTrack(NamespacedId id, ISoundBlocks blocks, bool loops)
    {
        Id = id;
        _blocks = blocks;
        _loops = loops;
        _step = blocks.SampleRate / (double)Mixer.SampleRate;
        _source = new float[ISoundBlocks.BlockFrames * Mixer.Channels];
        _decoding = new Thread(Decode)
        {
            IsBackground = true,
            Name = $"economicon-music-{id}",
        };
        _decoding.Start();
    }

    /// <summary>Which music of the content this track is, for a voice playing it to say what it plays.</summary>
    public NamespacedId Id { get; }

    /// <summary>Whether the track repeats until it is stopped, which its def asked for.</summary>
    public bool Loops => _loops;

    /// <summary>
    /// How many frames of the mixer's own rate are decoded and waiting. This is how far ahead of the mixer
    /// the decoder is, which is what says whether a track is about to run dry (.claude/rules/visibility.md).
    /// </summary>
    public int Ahead => (int)(Volatile.Read(ref _written) - _read);

    /// <summary>
    /// Why the file stopped being read early, or nothing at all when it did not: a pack's file can be
    /// taken away or its drive can go while a track is playing, and a read that fails on the decoding thread
    /// would otherwise take the process down with it. What was decoded plays out and the track then ends.
    /// </summary>
    public string? Fault { get; private set; }

    /// <summary>
    /// Whether the file is decoded to its last frame. What is still in the ring plays on after this; a
    /// looping track never reaches it.
    /// </summary>
    public bool Decoded => _decoded;

    /// <summary>
    /// Whether the track is played out: the file is decoded to its end and the ring holds nothing more. A
    /// looping track is never played out.
    /// </summary>
    public bool Ended => _decoded && _read == Volatile.Read(ref _written);

    /// <summary>
    /// Opens <paramref name="blocks"/> as a track of <paramref name="id"/> and starts decoding it ahead at
    /// once, so a voice that starts it later waits on nothing. Takes the reader over and closes it with
    /// itself.
    /// </summary>
    public static MusicTrack Of(NamespacedId id, ISoundBlocks blocks, bool loops)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(blocks.SampleRate, nameof(blocks));

        return new MusicTrack(id, blocks, loops);
    }

    /// <summary>
    /// The samples decoded and waiting, up to <paramref name="frames"/> of them, at
    /// <see cref="Mixer.Channels"/> samples each. Shorter than asked for, down to nothing, when the decoder
    /// has not kept up or the track has played out; the caller says which by <see cref="Ended"/>. The samples
    /// stay still until <see cref="Taken"/> says they have been read.
    /// </summary>
    public ReadOnlySpan<float> Ready(int frames)
    {
        var at = (int)(_read % RingFrames);
        var ready = (int)Math.Min(Volatile.Read(ref _written) - _read, frames);

        // Up to the end of the ring: what is left over wraps and comes back on the next call, so a caller
        // that wants more than this asks again.
        ready = Math.Min(ready, RingFrames - at);
        return _ring.AsSpan(at * Mixer.Channels, ready * Mixer.Channels);
    }

    /// <summary>
    /// Says that <paramref name="frames"/> of what <see cref="Ready"/> gave have been read, which frees that
    /// much of the ring for the decoder to fill again.
    /// </summary>
    public void Taken(int frames)
    {
        Volatile.Write(ref _read, _read + frames);
        _space.Set();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _closed = true;
        _space.Set();
        _decoding.Join();
        _space.Dispose();
        _blocks.Dispose();
    }

    // The decoding thread itself. The whole of the file reading, decoding and rate conversion happens here,
    // on this thread and no other; it fills the ring as fast as the frame thread empties it and sleeps the
    // rest of the time.
    private void Decode()
    {
        try
        {
            Reading();
        }
        catch (IOException cannotRead)
        {
            // The one thing a file read fails with that is not a bug here: the file or the drive it lies on
            // has gone. The track keeps what it decoded, plays it out and ends.
            Fault = cannotRead.Message;
        }

        // Written after the last of the samples, so a mixing thread that sees the track ended sees all of
        // them too.
        _decoded = true;
    }

    // Fills the ring until the track is played out or the track is closed.
    private void Reading()
    {
        while (!_closed)
        {
            var room = Room();
            if (room == 0)
            {
                _space.Reset();
                if (Room() == 0 && !_closed)
                {
                    _space.Wait();
                }

                continue;
            }

            if (!Fill(room))
            {
                return;
            }
        }
    }

    // Frames of the ring the decoder may write before it would overwrite what the mixer has not read, up to
    // the end of the ring: it writes where the samples lie, so a block that would wrap is written in two.
    private int Room()
    {
        var at = (int)(_written % RingFrames);
        var free = (int)(RingFrames - (_written - Volatile.Read(ref _read)));
        return Math.Min(free, RingFrames - at);
    }

    // Writes up to <paramref name="room"/> frames of the track at the mixer's rate into the ring, and
    // answers whether there is more of the track to come.
    private bool Fill(int room)
    {
        var at = (int)(_written % RingFrames);
        var written = 0;
        while (written < room)
        {
            if (!Primed())
            {
                break;
            }

            var frame = _ring.AsSpan(((at + written) * Mixer.Channels)..);
            for (var channel = 0; channel < Mixer.Channels; channel++)
            {
                frame[channel] = (float)(_previous[channel]
                    + ((_current[channel] - _previous[channel]) * _fraction));
            }

            written++;
            if (!Stepped())
            {
                break;
            }
        }

        Volatile.Write(ref _written, _written + written);
        return written == room;
    }

    // The pair of frames the next output frame falls between, read once at the start of the track.
    private bool Primed()
    {
        if (_primed)
        {
            return true;
        }

        if (!Pull(_previous))
        {
            return false;
        }

        if (!Pull(_current))
        {
            // A file of one single frame: that frame is the whole sound, held rather than interpolated
            // towards a frame that is not there.
            _previous.CopyTo(_current.AsSpan());
        }

        _primed = true;
        return true;
    }

    // Moves on by one output frame, taking as many of the file's own frames as that costs, and answers
    // whether the file still had them.
    private bool Stepped()
    {
        _fraction += _step;
        while (_fraction >= 1)
        {
            _current.CopyTo(_previous.AsSpan());
            if (!Pull(_current))
            {
                return false;
            }

            _fraction -= 1;
        }

        return true;
    }

    // The file's next frame, out of the block last read and reading another when that runs out. A looping
    // track starts the file again rather than ending, so the frame after the last is the first and the
    // waveform carries straight on over the seam.
    private bool Pull(Span<float> frame)
    {
        while (_sourceAt == _sourceFrames)
        {
            _sourceFrames = _blocks.Read(_source);
            _sourceAt = 0;
            if (_sourceFrames > 0)
            {
                continue;
            }

            if (!_loops)
            {
                return false;
            }

            _blocks.Restart();
            _sourceFrames = _blocks.Read(_source);

            // A file the reader gives nothing of twice running holds no frames at all; looping it for ever
            // would spin this thread without ever filling the ring.
            if (_sourceFrames == 0)
            {
                return false;
            }
        }

        _source.AsSpan(_sourceAt * Mixer.Channels, Mixer.Channels).CopyTo(frame);
        _sourceAt++;
        return true;
    }
}
