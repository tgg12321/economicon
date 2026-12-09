// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.IO.Compression;
using System.Text;
using CsCheck;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// An archive a player shared is the least trustworthy input the engine reads (design section 8), so every
/// possible byte sequence must come back as a pack or as one content error - never another exception, never
/// a case that does not finish, and never a byte read past a limit.
/// </summary>
public class ZipPackFuzzTests
{
    private const int Cases = 10_000;
    private const string Pack = "fuzz";
    private const string Archive = "fuzz.zip";

    // The bytes an archive is really made of: the format's four signatures, entry names, and the field bytes
    // around them, so a random draw reaches a half-plausible archive far more often than noise does.
    private static readonly byte[] ArchiveAlphabet = Encoding.UTF8.GetBytes(
        "PK\u0001\u0002\u0003\u0004\u0005\u0006\u0007\b\0\0\0\0\u00ff\u00ff\u00ff\u00ffdefs/goods.jsonpack.json../\\:");

    private static readonly byte[] Valid = TestZip.OfText(
        ("pack.json", """{ "id": "fuzz", "version": "1.0.0", "gameVersions": "[1.0.0,2.0.0)" }"""),
        ("defs/goods.json", """{ "grain": { "price": 10 } }"""),
        ("art/icon.png", "not really a picture"));

    // Small limits, so a case that would unpack far too much is stopped in microseconds and the test can
    // say that no read ever went past one. The values themselves are what the unit tests cover.
    private static readonly ContentLimits Limits = new()
    {
        MaxFileBytes = 4096,
        MaxUnpackedBytes = 20_000,
        MaxEntries = 12,
        MaxCompressionRatio = 10,
        RatioCountsPastBytes = 512,
    };

    // A case on this machine takes under a millisecond, so a second is a thousand times the work. Unlike the
    // reader's and the manifest's fuzz targets, which time one call over bytes already in memory, a case here
    // opens and reads a file that was just written, so the time it takes is the file system's as much as the
    // reader's: on the hosted Windows runner two of 10,000 cases took 2.4 s and 8.3 s while the same seed
    // read every case in under a millisecond here (progress.md, T10). A case over the limit is therefore read
    // a second time and only a second slow read is a failure: a stall - a virus scanner reaching a new
    // archive, the runner's disk taken away - does not repeat on bytes already read, where a reader doing too
    // much work on them is slow every time.
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(1);

    // The whole sample takes about a minute on the owner's PC, nearly all of it in the file system: each
    // case writes an archive and opens it again, which measured 0.8 ms a case here against 0.06 ms for the
    // open alone. This is a watchdog against a reader that has stopped, not a budget - a build runner may
    // be several times slower - and the per-case limit above is what catches a case making no progress.
    private static readonly TimeSpan WholeRun = TimeSpan.FromMinutes(10);

    // Entry names and contents a real archive might hold, beside the ones only a hostile archive holds, so a
    // drawn archive is often one the reader opens and the checks on a pack it kept actually run.
    private static readonly string[] Names =
        ["defs/goods.json", "pack.json", "art/icon.png", "defs/", "../out.json", "/abs.json", "C:/d.json", "a\\b.json"];

    private static readonly string[] Contents = ["{}", "zeros", "long", "", "bomb"];

    private static int _casesRun;
    private static int _packsOpened;

    private static readonly Gen<byte[]> Inputs = Gen.OneOf(
        Gen.Byte.Array[0, 64],
        Gen.Byte.Array[1, 200].Select(DrawnFromTheArchiveAlphabet),
        Gen.Int[0, Valid.Length].Select(length => Valid[..length]),
        Gen.Byte.Array[2, 12].Select(ValidWith),
        Gen.UInt.Select(AssembledFromParts));

    [Test]
    [Category("Slow")]
    public void Open_AnyBytesAtAll_GivesAPackWithinTheLimitsOrOneContentError()
    {
        _casesRun = 0;
        _packsOpened = 0;
        using var holder = TestFolder.Create();

        var run = Task.Run(() => Check.Sample(Inputs, source => OpenAndRead(holder, source), iter: Cases, threads: 1));

        if (!run.Wait(WholeRun))
        {
            Assert.Fail($"the fuzz run did not finish in {WholeRun}; one case is not making progress");
        }

        run.GetAwaiter().GetResult();
        Assert.That(_casesRun, Is.AtLeast(Cases), "the fuzz target must drive the reader with every case asked for");
        TestContext.Out.WriteLine($"cases run {_casesRun}, packs opened {_packsOpened}");

        // A generator that stopped reaching a readable archive would leave every check on a pack the reader
        // kept untested while still passing.
        Assert.That(_packsOpened, Is.AtLeast(100), "the fuzz target must reach archives the reader opens");
    }

    private static void OpenAndRead(TestFolder holder, byte[] source)
    {
        _casesRun++;
        holder.WriteBytes(Archive, source);
        var started = Stopwatch.GetTimestamp();
        var opened = ZipPack.Open(Pack, holder.PathOf(Archive), Limits);
        using var pack = opened.Pack;
        if (pack is null)
        {
            // An archive-level fault names no file; one about an entry names that entry, whatever it was
            // called, which is the whole point of refusing it.
            CheckTheFault(opened.Error, opened.Error!.Where.Path, source);
        }
        else
        {
            _packsOpened++;
            CheckWhatItRead(pack, source);
        }

        var took = Stopwatch.GetElapsedTime(started);
        if (took >= PerCase)
        {
            // The same bytes once more, with nothing but the reader's own work in the timing: a machine that
            // stalled on the first read is not stalled on the second, so only a case slow both times is the
            // reader taking too long on it (PerCase).
            var again = ReadAgainForTheTime(holder);
            Assert.That(
                again,
                Is.LessThan(PerCase),
                $"reading an archive took {took} and then {again} on {Shown(source)}");
        }
    }

    // One more open and read of the archive already on disk, timed and otherwise thrown away: what the first
    // read of a slow case is read against. Every file is read, as the checks on a pack do, but what they then
    // assert about it is left out, so the second timing is the reader's work alone and a shade under the
    // first - which can only make a slow case pass, never fail.
    private static TimeSpan ReadAgainForTheTime(TestFolder holder)
    {
        var started = Stopwatch.GetTimestamp();
        var opened = ZipPack.Open(Pack, holder.PathOf(Archive), Limits);
        using var pack = opened.Pack;
        if (pack is not null)
        {
            foreach (var path in pack.Files)
            {
                _ = pack.Read(path);
            }
        }

        return Stopwatch.GetElapsedTime(started);
    }

    private static void CheckWhatItRead(ContentPack pack, byte[] source)
    {
        var shown = Shown(source);
        Assert.That(pack.Files, Has.Length.AtMost(Limits.MaxEntries), shown);
        var unpacked = 0L;
        foreach (var path in pack.Files)
        {
            Assert.That(PackPathLooksSound(path), Is.True, $"'{path}' in {shown}");
            var read = pack.Read(path);
            if (read.Ok)
            {
                unpacked += read.Bytes.Length;
                Assert.That(read.Bytes.Length, Is.AtMost(Limits.MaxFileBytes), $"'{path}' in {shown}");
            }
            else
            {
                CheckTheFault(read.Error, path, source);
            }

            Assert.That(unpacked, Is.AtMost(Limits.MaxUnpackedBytes), $"'{path}' in {shown}");
        }
    }

    private static void CheckTheFault(ContentError? error, string path, byte[] source)
    {
        var shown = Shown(source);
        Assert.That(error, Is.Not.Null, shown);
        Assert.That(error!.Kind, Is.Not.EqualTo(ContentErrorKind.None), shown);
        Assert.That(error.Stage, Is.EqualTo(ContentStage.Reading), shown);
        Assert.That(error.Where.Pack, Is.EqualTo(Pack), shown);
        Assert.That(error.Where.Path, Is.EqualTo(path), shown);
        Assert.That(error.Message, Is.Not.Empty, shown);
    }

    // What every path a pack lists must be: inside the pack, with forward slashes, and nothing a machine
    // could read two ways. The rule itself is internal, so the fuzz target states what it means here.
    private static bool PackPathLooksSound(string path) =>
        path.Length is > 0 and <= ContentLimits.MaxPathLength
        && !path.StartsWith('/')
        && !path.EndsWith('/')
        && !path.Contains('\\', StringComparison.Ordinal)
        && !path.Contains(':', StringComparison.Ordinal)
        && !path.Contains("//", StringComparison.Ordinal)
        && !path.Split('/').Any(segment => segment is "." or "..");

    // One draw picks how many entries the archive holds, what each is called, what it holds and whether it
    // is packed, so a case is a whole archive rather than noise.
    private static byte[] AssembledFromParts(uint draw)
    {
        var count = (int)(draw % 4) + 1;
        draw /= 4;
        var entries = new List<(string Name, byte[] Bytes, bool Packed)>(count);
        for (var i = 0; i < count; i++)
        {
            var name = Names[draw % (uint)Names.Length];
            draw /= (uint)Names.Length;
            var content = Contents[draw % (uint)Contents.Length];
            draw /= (uint)Contents.Length;
            var packed = draw % 2 == 0;
            draw /= 2;
            entries.Add((name, BytesOf(content), packed));
        }

        return Written(entries);
    }

    private static byte[] BytesOf(string content) => content switch
    {
        // A pack bomb and a file over the size limit, which only the limits counted while reading stop.
        "bomb" => new byte[256 * 1024],
        "zeros" => new byte[8192],
        "long" => Encoding.UTF8.GetBytes(new string('a', 5000)),
        _ => Encoding.UTF8.GetBytes(content),
    };

    private static byte[] Written(List<(string Name, byte[] Bytes, bool Packed)> entries)
    {
        var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                var level = entry.Packed ? CompressionLevel.Optimal : CompressionLevel.NoCompression;
                using var writing = archive.CreateEntry(entry.Name, level).Open();
                writing.Write(entry.Bytes);
            }
        }

        return buffer.ToArray();
    }

    private static byte[] DrawnFromTheArchiveAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var i = 0; i < draws.Length; i++)
        {
            picked[i] = ArchiveAlphabet[draws[i] % ArchiveAlphabet.Length];
        }

        return picked;
    }

    // Each pair of drawn bytes is one edit: where in the valid archive, and what to put there.
    private static byte[] ValidWith(byte[] edits)
    {
        var mutated = Valid[..];
        for (var i = 0; i + 1 < edits.Length; i += 2)
        {
            mutated[edits[i] % mutated.Length] = edits[i + 1];
        }

        return mutated;
    }

    private static string Shown(byte[] source)
    {
        var text = Convert.ToHexString(source);
        return text.Length <= 160 ? $"0x{text}" : $"0x{text[..160]}... ({source.Length} bytes)";
    }
}
