// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CsCheck;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// Packs players share are untrusted input (design section 8), so the reader must answer every possible byte
/// sequence with a tree or one content error - never another exception, never a walk off the end of its own
/// table, and never a case that does not finish. The engine owns this grammar, so the platform's JSON reader
/// stays here as the oracle it is checked against: the two must accept the same files, bar the three rules
/// where the engine is stricter on purpose.
/// </summary>
public class ContentReaderFuzzTests
{
    private const int Cases = 20_000;

    // Where the engine rejects a file the platform's reader accepts, on purpose. A repeated key would
    // otherwise silently lose a modder's value; the platform checks a string's bytes only when it transcodes
    // the value, which a reader keeping the text as bytes never does; and the depth limit is the engine's
    // own, counted on its own side of the comparison.
    private static readonly ContentErrorKind[] StricterOnPurpose =
    [
        ContentErrorKind.RepeatedKey,
        ContentErrorKind.InvalidUtf8,
        ContentErrorKind.UnpairedSurrogate,
        ContentErrorKind.NestingTooDeep,
    ];

    // The bytes JSON is actually written from, so a random draw reaches real structure far more often than
    // random noise does.
    private static readonly byte[] JsonAlphabet =
        Encoding.UTF8.GetBytes("{}[]\",:0123456789.eE+-truefalsn \t\n\r/*\\ué");

    private static readonly byte[] Valid = Encoding.UTF8.GetBytes(
        "{\n  // a comment\n  \"a\": 1, \"b\": [true, null, \"t\\u00e9xt\", -0.5e3],\n  /* block */\n  \"c\": { \"d\": {} },\n}\n");

    // A case on this machine takes tens of microseconds, so a second is some twenty thousand times what the
    // work costs and cannot be reached by a busy PC - only by a reader that has stopped making progress.
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(1);

    // The whole sample takes about a second; two minutes is the watchdog that turns a reader stuck inside one
    // case into a failed test rather than a test run that never ends.
    private static readonly TimeSpan WholeRun = TimeSpan.FromMinutes(2);

    private static int _casesRun;

    private static readonly Gen<byte[]> Inputs = Gen.OneOf(
        Gen.Byte.Array[0, 48],
        Gen.Byte.Array[1, 60].Select(DrawnFromTheJsonAlphabet),
        Gen.Int[0, Valid.Length].Select(length => Valid[..length]),
        Gen.Byte.Array[2, 8].Select(edits => ValidWith(edits)));

    [Test]
    [Category("Slow")]
    public void Read_AnyBytesAtAll_GivesATreeOrOneContentErrorAndAgreesWithThePlatform()
    {
        _casesRun = 0;

        var run = Task.Run(() => Check.Sample(Inputs, ReadAndCompare, iter: Cases, threads: 1));

        if (!run.Wait(WholeRun))
        {
            Assert.Fail($"the fuzz run did not finish in {WholeRun}; one case is not making progress");
        }

        run.GetAwaiter().GetResult();
        Assert.That(_casesRun, Is.AtLeast(Cases), "the fuzz target must drive the reader with every case asked for");
    }

    private static void ReadAndCompare(byte[] source)
    {
        _casesRun++;
        var started = Stopwatch.GetTimestamp();
        var read = ContentReader.Read("fuzz", "case.json", source);
        var took = Stopwatch.GetElapsedTime(started);

        Assert.That(took, Is.LessThan(PerCase), $"the reader took {took} on {Shown(source)}");
        if (read.Ok)
        {
            Assert.That(read.File, Is.Not.Null, Shown(source));
            WalkEveryValue(read.File!.Root);
        }
        else
        {
            Assert.That(read.Error!.Kind, Is.Not.EqualTo(ContentErrorKind.None), Shown(source));
            Assert.That(read.Error!.Stage, Is.EqualTo(ContentStage.Reading), Shown(source));
            Assert.That(read.Error!.Where.Line, Is.GreaterThan(0), Shown(source));
            Assert.That(read.Error!.Where.Column, Is.GreaterThan(0), Shown(source));
        }

        var platformReadIt = PlatformReadsIt(source);
        if (read.Ok == platformReadIt
            || (!read.Ok && platformReadIt && StricterOnPurpose.Contains(read.Error!.Kind)))
        {
            return;
        }

        Assert.Fail(
            $"the engine {(read.Ok ? "read" : "rejected (" + ContentError.NameOf(read.Error!.Kind) + ")")} "
            + $"what the platform {(platformReadIt ? "read" : "rejected")}: {Shown(source)}");
    }

    // Touches every value the way a binding stage would, so a table whose child runs or text slices are wrong
    // fails here rather than in whatever reads it next.
    private static void WalkEveryValue(ContentValue value)
    {
        Assert.That(value.Kind, Is.Not.EqualTo(ContentValueKind.None));
        Assert.That(value.Line, Is.GreaterThan(0));
        Assert.That(value.Column, Is.GreaterThan(0));
        Assert.That(value.Text, Is.Not.Null);
        for (var i = 0; i < value.ChildCount; i++)
        {
            WalkEveryValue(value.Child(i));
        }
    }

    private static bool PlatformReadsIt(byte[] source)
    {
        var body = source.AsSpan();
        if (body.StartsWith([(byte)0xEF, (byte)0xBB, (byte)0xBF]))
        {
            body = body[3..];
        }

        var options = new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            MaxDepth = ContentReader.MaxDepth,
        };
        try
        {
            var reader = new Utf8JsonReader(body, options);
            var any = false;
            while (reader.Read())
            {
                any = true;
            }

            // A file holding no value is a fault for the engine, and leaves the platform having read nothing.
            return any;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static byte[] DrawnFromTheJsonAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var i = 0; i < draws.Length; i++)
        {
            picked[i] = JsonAlphabet[draws[i] % JsonAlphabet.Length];
        }

        return picked;
    }

    // Each pair of drawn bytes is one edit: where in the valid file, and what to put there.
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
