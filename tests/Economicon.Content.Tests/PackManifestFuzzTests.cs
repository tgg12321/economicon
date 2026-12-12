// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using CsCheck;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A manifest is the first file of an untrusted pack the engine reads (design section 8), so every possible
/// byte sequence must come back as a manifest or as one content error - never another exception, and never a
/// case that does not finish. A manifest that is read must also be sound all through: its ID, its version,
/// its range and every range a dependency of it carries are the ones their own checks accept, and every
/// field it kept names a line in the file.
/// </summary>
public class PackManifestFuzzTests
{
    private const int Cases = 10_000;
    private const string Pack = "fuzz";

    // The bytes a manifest is actually written from, including its field names, so a random draw reaches a
    // half-plausible manifest far more often than random noise does.
    private static readonly byte[] ManifestAlphabet = Encoding.UTF8.GetBytes(
        "{}[]\",:0123456789.-_()idversiongameVersionsdependenciescarriesCodetruefalsenull \n/*\\é");

    private static readonly byte[] Valid = Encoding.UTF8.GetBytes(
        """
        {
          "id": "tradegame",
          "version": "1.4.2",
          "gameVersions": "[1.0.0,2.0.0)",
          "dependencies": ["base", { "id": "other.pack", "versions": "[1.0.0,2.0.0)" }],
          "carriesCode": false,
        }
        """);

    // A case on this machine takes tens of microseconds, so a second is some twenty thousand times the work
    // and cannot be reached by a busy PC - only by a reader that has stopped making progress.
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(1);

    // The whole sample takes about a second; two minutes turns a reader stuck inside one case into a failed
    // test rather than a test run that never ends.
    private static readonly TimeSpan WholeRun = TimeSpan.FromMinutes(2);

    // Field values a manifest might really hold, sound ones beside the edges of each rule, so a drawn
    // manifest is often one the reader accepts and the checks on a manifest it kept actually run.
    private static readonly string[] Ids =
        [
            "tradegame", "a", "x.y-z_0", "base", "mod.one",
            "engine", "Bad", "", "with space", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
        ];

    private static readonly string[] Versions =
        ["1.4.2", "0.0.0", "999999999.0.0", "1.0.0", "2.10.30", "1.2", "01.0.0", "", "1.2.3-beta"];

    private static readonly string[] Ranges =
        ["[1.0.0,2.0.0)", "(,)", "[1.2.3]", "[1.2.0,)", "(,2.0.0]", "1.0.0", "[2.0.0,1.0.0]", ""];

    // Both forms of an entry, sound ones beside the edges of every rule a dependency entry has: the ID-only
    // form every pack written before ranges existed uses, and the object form that carries one.
    private static readonly string[] DependencyLists =
        [
            "[]", """["base"]""", """["base", "other.pack"]""", """["Bad"]""", "[1]", """ "base" """,
            """[{ "id": "base", "versions": "[1.0.0,2.0.0)" }]""",
            """[{ "id": "base", "versions": "(,)" }, { "id": "other.pack", "versions": "[1.2.3]" }]""",
            """["base", { "id": "other.pack", "versions": "[1.2.0,)" }]""",
            """[{ "id": "base" }]""",
            """[{ "id": "base", "versions": "1.0.0" }]""",
            """[{ "id": "base", "versions": "(1.0.0,1.0.1)" }]""",
            """[{ "id": "base", "versions": "" }]""",
            """[{ "id": "base", "versions": 7 }]""",
            """[{ "id": "Bad One", "versions": "(,)" }]""",
            """[{ "id": 7, "versions": "(,)" }]""",
            """[{ "versions": "(,)" }]""",
            """[{ "id": "base", "optional": true }]""",
            """[{ "id": "base", "id": "other.pack" }]""",
            "[{}]", "[null]", "[[]]",
        ];

    private static readonly string[] Codes = ["true", "false", """ "yes" """, "null"];

    private static int _casesRun;
    private static int _casesRead;

    private static readonly Gen<byte[]> Inputs = Gen.OneOf(
        Gen.Byte.Array[0, 48],
        Gen.Byte.Array[1, 90].Select(DrawnFromTheManifestAlphabet),
        Gen.Int[0, Valid.Length].Select(length => Valid[..length]),
        Gen.Byte.Array[2, 10].Select(edits => ValidWith(edits)),
        Gen.UInt.Select(AssembledFromParts));

    [Test]
    [Category("Slow")]
    public void Read_AnyBytesAtAll_GivesASoundManifestOrOneContentError()
    {
        _casesRun = 0;
        _casesRead = 0;

        var run = Task.Run(() => Check.Sample(Inputs, ReadAndCheck, iter: Cases, threads: 1));

        if (!run.Wait(WholeRun))
        {
            Assert.Fail($"the fuzz run did not finish in {WholeRun}; one case is not making progress");
        }

        run.GetAwaiter().GetResult();
        Assert.That(_casesRun, Is.AtLeast(Cases), "the fuzz target must drive the reader with every case asked for");
        TestContext.Out.WriteLine($"cases run {_casesRun}, manifests read {_casesRead}");

        // A generator that stopped reaching a readable manifest would leave every check on a manifest the
        // reader kept untested while still passing. Measured at some 350 of 10,000 cases on this machine.
        Assert.That(_casesRead, Is.AtLeast(100), "the fuzz target must reach manifests the reader accepts");
    }

    private static void ReadAndCheck(byte[] source)
    {
        _casesRun++;
        var started = Stopwatch.GetTimestamp();
        var read = PackManifest.Read(Pack, source);
        var took = Stopwatch.GetElapsedTime(started);

        Assert.That(took, Is.LessThan(PerCase), $"reading a manifest took {took} on {Shown(source)}");
        if (read.Ok)
        {
            _casesRead++;
            CheckItIsSound(read.Manifest!, source);
        }
        else
        {
            Assert.That(read.Error!.Kind, Is.Not.EqualTo(ContentErrorKind.None), Shown(source));
            Assert.That(read.Error!.Stage, Is.EqualTo(ContentStage.Reading), Shown(source));
            Assert.That(read.Error!.Where.Pack, Is.EqualTo(Pack), Shown(source));
            Assert.That(read.Error!.Where.Path, Is.EqualTo(PackManifest.FileName), Shown(source));
            Assert.That(read.Error!.Where.Line, Is.GreaterThan(0), Shown(source));
        }
    }

    private static void CheckItIsSound(PackManifest manifest, byte[] source)
    {
        var shown = Shown(source);
        Assert.That(NamespacedId.ReasonItIsNotAPackId(manifest.Id), Is.Null, shown);
        Assert.That(manifest.Id, Is.Not.EqualTo(PackManifest.ReservedId), shown);
        Assert.That(PackVersion.TryRead(manifest.Version.ToString(), out _), Is.True, shown);
        Assert.That(PackVersionRange.TryRead(manifest.GameVersions.ToString(), out _), Is.True, shown);
        Assert.That(manifest.Where.Line, Is.GreaterThan(0), shown);
        Assert.That(manifest.IdWhere.Line, Is.GreaterThan(0), shown);
        Assert.That(manifest.GameVersionsWhere.Line, Is.GreaterThan(0), shown);
        foreach (var dependency in manifest.Dependencies)
        {
            Assert.That(NamespacedId.ReasonItIsNotAPackId(dependency.Id), Is.Null, shown);
            Assert.That(dependency.Where.Line, Is.GreaterThan(0), shown);
            if (dependency.Versions is not { } versions)
            {
                continue;
            }

            Assert.That(PackVersionRange.TryRead(versions.ToString(), out _), Is.True, shown);
            Assert.That(dependency.VersionsWhere.Line, Is.GreaterThan(0), shown);
        }
    }

    // One draw picks which fields are written and which value each holds, so a case is a whole manifest
    // rather than noise: each field goes on its own line, which is what the line a field keeps is read from.
    private static byte[] AssembledFromParts(uint draw)
    {
        // The three required fields are always written, so a drawn manifest reaches the rules on their
        // values rather than stopping at a field that is not there - which the unit tests already cover.
        var present = ((draw % 4) << 3) | 7u;
        draw /= 4;
        var fields = new List<string>(5);
        Take(ref draw, Ids, present, 1, "id", quoted: true, fields);
        Take(ref draw, Versions, present, 2, "version", quoted: true, fields);
        Take(ref draw, Ranges, present, 4, "gameVersions", quoted: true, fields);
        Take(ref draw, DependencyLists, present, 8, "dependencies", quoted: false, fields);
        Take(ref draw, Codes, present, 16, "carriesCode", quoted: false, fields);
        return Encoding.UTF8.GetBytes("{\n  " + string.Join(",\n  ", fields) + "\n}\n");
    }

    private static void Take(
        ref uint draw, string[] pool, uint present, uint bit, string field, bool quoted, List<string> fields)
    {
        var value = pool[draw % (uint)pool.Length];
        draw /= (uint)pool.Length;
        if ((present & bit) != 0)
        {
            fields.Add(quoted ? $"\"{field}\": \"{value}\"" : $"\"{field}\": {value}");
        }
    }

    private static byte[] DrawnFromTheManifestAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var i = 0; i < draws.Length; i++)
        {
            picked[i] = ManifestAlphabet[draws[i] % ManifestAlphabet.Length];
        }

        return picked;
    }

    // Each pair of drawn bytes is one edit: where in the valid manifest, and what to put there.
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
