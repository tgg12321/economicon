// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Audio.Tests;

/// <summary>
/// The compressed sound format the engine reads, held to a committed file of the same audio as a committed
/// WAVE file (work/engine-audio/progress.md, T5), and to the message each damaged file is refused with.
/// </summary>
internal sealed class OggVorbisTests
{
    // Vorbis is lossy, so the decoded samples are near the WAVE file's rather than equal to them. The worst
    // sample of the committed pair is out by between 0.011 and 0.015, measured by tightening this until it
    // failed; twice that leaves room for a decoder whose floating point rounds differently on another
    // machine while still refusing a decode that is out by more than 3% of full scale
    // (work/engine-audio/progress.md, T5).
    private const float Tolerance = 0.03f;

    [Test]
    public void Read_OfAFileOfTheSameAudioAsAWave_GivesTheSameRateAndLength()
    {
        var wave = Wav.Read(Fixture.Open("chime.wav"));

        var read = OggVorbis.Read(Fixture.Open("chime.ogg"));

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Null);
            Assert.That(read.Sound.SampleRate, Is.EqualTo(wave.Sound.SampleRate));
            Assert.That(read.Sound.Frames, Is.EqualTo(wave.Sound.Frames));
        });
    }

    [Test]
    public void Read_OfAFileOfTheSameAudioAsAWave_GivesSamplesWithinTheTolerance()
    {
        var wave = Wav.Read(Fixture.Open("chime.wav")).Sound.Samples.ToArray();

        var read = OggVorbis.Read(Fixture.Open("chime.ogg")).Sound.Samples.ToArray();

        Assert.That(read, Is.EqualTo(wave).Within(Tolerance).AsCollection);
    }

    [Test]
    public void Read_OfAnEmptyFile_IsRefusedSayingItHoldsNoStream()
    {
        var read = OggVorbis.Read(new MemoryStream([]));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("no Ogg"));
        });
    }

    [Test]
    public void Read_OfBytesThatAreNotOgg_IsRefusedSayingSo()
    {
        var read = OggVorbis.Read(new MemoryStream([.. "RIFF----WAVEfmt "u8]));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("no Ogg"));
        });
    }

    [Test]
    public void Read_OfAFileCutShort_IsRefusedRatherThanGivingWhatItHad()
    {
        var whole = Fixture.Bytes("chime.ogg");

        var read = OggVorbis.Read(new MemoryStream(whole[..(whole.Length / 2)]));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("cut short or damaged"));
        });
    }

    [Test]
    public void Read_OfAFileWhoseAudioBytesWereGarbled_IsRefusedRatherThanGivingNoise()
    {
        var read = OggVorbis.Read(new MemoryStream(Garbled(Fixture.Bytes("chime.ogg"))));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("cut short or damaged"));
        });
    }

    [Test]
    public void Read_OfAFileWithMoreChannelsThanTheMixerHas_IsRefusedSayingHowMany()
    {
        var read = OggVorbis.Read(Fixture.Open("six-channel.ogg"));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("6 channels"));
        });
    }

    [Test]
    public void Read_OfATrackLongerThanASoundKeptWhole_IsRefusedSayingHowLongItSaysItIs()
    {
        // The committed minute-long track, which is sixty times what the committed sound is: a file says how
        // long it is in its last page, and nothing stops a pack from saying hours. Read whole it would have
        // the engine allocate them; a track this long is music and is read block by block instead.
        var read = OggVorbis.Read(Fixture.Open("tone-long.ogg"));

        Assert.Multiple(() =>
        {
            Assert.That(read.Sound.Samples.Length, Is.Zero);
            Assert.That(read.Refusal, Does.Contain("keeps a sound whole for"));
        });
    }

    [Test]
    public void Read_OfAFileThatOnlyEverOpened_ClosesTheStreamItWasGiven()
    {
        var file = Fixture.Open("chime.ogg");

        OggVorbis.Read(file);

        Assert.That(file.CanRead, Is.False);
    }

    [TestCase("six-channel.ogg", TestName = "Read_OfAFileItRefusesForItsChannels_ClosesTheStreamItWasGiven")]
    [TestCase("tone-long.ogg", TestName = "Read_OfAFileItRefusesForItsLength_ClosesTheStreamItWasGiven")]
    public void Read_OfAFileItRefuses_ClosesTheStreamItWasGiven(string file)
    {
        var stream = Fixture.Open(file);

        var read = OggVorbis.Read(stream);

        Assert.Multiple(() =>
        {
            Assert.That(read.Refusal, Is.Not.Null);
            Assert.That(stream.CanRead, Is.False, "a refused file left its handle open");
        });
    }

    // The committed file with the second half of every page's bytes overwritten, which leaves the Ogg pages
    // findable and their checksums wrong: the damage a copy that went wrong does, not a different format.
    private static byte[] Garbled(byte[] whole)
    {
        var garbled = whole.ToArray();
        for (var at = garbled.Length / 2; at < garbled.Length; at++)
        {
            garbled[at] = (byte)(garbled[at] ^ 0xFF);
        }

        return garbled;
    }
}
