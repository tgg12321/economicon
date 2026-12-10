// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using CsCheck;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// A pack players share is untrusted input (design section 8), so the whole def path - the file's bytes, its
/// JSON, the defs in it and every field of each - is run over def files nobody wrote on purpose. Whatever
/// comes in, the load either binds it or reports faults that each name a pack, a file and a line, in bounded
/// time, and never throws and never runs out of stack. A file past one of the limits is told which limit it
/// passed.
/// </summary>
[Category("Slow")]
public class DefSetFuzzTests
{
    // The goal asks for at least ten thousand def files.
    private const long FilesToTry = 10_000;

    // A limit is a boundary and not a search, so each of the four shapes is drawn a few dozen ways rather
    // than thousands: the shapes themselves are large, and one of each already reaches its rejection.
    private const long LimitsToTry = 400;

    // One case is a def file parsed and bound, which is well under a millisecond here. A second is three
    // orders of magnitude over that: it catches a load that stopped making progress. The file system is left
    // out of what is timed, so it catches that and not a PC whose disk is busy (progress.md, T11).
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(1);

    private const string CaseFile = "defs/case.json";

    // What follows the last character of a number or a truth value in a def file.
    private static readonly char[] WhatAValueEndsBefore = [',', '}', ']', '\n', '\r'];

    // The bytes a def file is actually written from, so a random draw reaches real structure far more often
    // than random noise does.
    private static readonly byte[] DefAlphabet =
        Encoding.UTF8.GetBytes("{}[]\",:0123456789.-truefalsn \t\n\r/*\\typeidcountrateenabledlabelneedsstepspartweightlimitsample:thing-");

    // A fuzz run whose generators had stopped producing files the load accepts would still pass every
    // assertion below, so the share that bound is asserted too: a tenth of the cases is far under the quarter
    // the well-formed and mutated generators are drawn at, and far over nothing.
    private const long LeastThatMustBind = FilesToTry / 10;

    // The fields a well-formed def writes, its nested record's two last: one of them is taken out of a file
    // to reach a required field left out, which replacing a few bytes reaches only by accident.
    private static readonly string[] FieldsADefWrites =
        ["count", "rate", "enabled", "label", "needs", "steps", "part", "weight", "limit"];

    // Generators that had stopped reaching a required field left out would still pass every assertion below,
    // so the share of cases that report one is asserted too: a twentieth of the cases is well under the tenth
    // the generator below leaves a field out at, and well over nothing. A field of a nested record is two of
    // the nine a file can lose, and it is the one a def's own fields cannot stand in for, because a record's
    // fields are judged against that record's own run (DefBinding.WasWritten), so it has a floor of its own.
    private const long LeastThatMustMissAField = FilesToTry / 20;

    private const long LeastThatMustMissANestedField = FilesToTry / 100;

    private static int _casesRun;

    private static int _casesBound;

    private static int _casesMissingAField;

    private static int _casesMissingANestedField;

    [Test]
    public void Of_AnyDefFileAtAll_BindsItOrReportsEveryFaultWithPackFileAndLine()
    {
        _casesRun = 0;
        _casesBound = 0;
        _casesMissingAField = 0;
        _casesMissingANestedField = 0;
        using var folder = TestFolder.Create();
        using var pack = OpenedOverACaseFile(folder, out var write);

        // Registered once: the registration is not what a case is timed on, and a registry is a load's
        // input and not part of it.
        var defTypes = Things.Registered();

        Check.Sample(
            Files(),
            bytes =>
            {
                write(bytes);
                var defs = Load(pack, defTypes, bytes);
                foreach (var fault in defs.Errors)
                {
                    Assert.Multiple(() =>
                    {
                        Assert.That(fault.Kind, Is.Not.EqualTo(ContentErrorKind.None), Shown(bytes));
                        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Binding), Shown(bytes));
                        Assert.That(fault.Where.Pack, Is.EqualTo("fuzz"), Shown(bytes));
                        Assert.That(fault.Where.Path, Is.EqualTo(CaseFile), Shown(bytes));
                        Assert.That(fault.Where.Line, Is.GreaterThan(0), Shown(bytes));
                        Assert.That(fault.Message, Is.Not.Empty, Shown(bytes));
                    });
                }

                Assert.That(defs.Ok, Is.EqualTo(defs.Errors.Length == 0), Shown(bytes));
                if (defs.Ok && defs.Defs.Length > 0)
                {
                    _casesBound++;
                }

                if (defs.Errors.Any(fault => fault.Kind == ContentErrorKind.MissingField))
                {
                    _casesMissingAField++;
                }

                // A field path with a dot in it is a field of a nested record and not of the def itself.
                if (defs.Errors.Any(IsANestedFieldLeftOut))
                {
                    _casesMissingANestedField++;
                }
            },
            writeLine: TestContext.Out.WriteLine,
            iter: FilesToTry,

            // One thread: the time one case took is the time it took and not the time it waited for the one
            // file every case writes, and a seed replays the run it came from.
            threads: 1);

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{_casesRun} cases: {_casesBound} bound, {_casesMissingAField} reported a required field left out"));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{_casesMissingANestedField} of those reported it of a nested record"));

        Assert.Multiple(() =>
        {
            Assert.That(_casesRun, Is.AtLeast(FilesToTry), "the fuzz target must drive the load with every case asked for");
            Assert.That(_casesBound, Is.AtLeast(LeastThatMustBind), "the generators must still produce def files the load binds");
            Assert.That(
                _casesMissingAField,
                Is.AtLeast(LeastThatMustMissAField),
                "the generators must still reach a required field left out");
            Assert.That(
                _casesMissingANestedField,
                Is.AtLeast(LeastThatMustMissANestedField),
                "the generators must still reach a required field left out of a nested record");
        });
    }

    [Test]
    public void Of_ADefFilePastALimit_ReportsThatLimitAndNamesIt()
    {
        using var folder = TestFolder.Create();
        using var pack = OpenedOverACaseFile(folder, out var write);

        // Registered once: the registration is not what a case is timed on, and a registry is a load's
        // input and not part of it.
        var defTypes = Things.Registered();

        Check.Sample(
            PastALimit(),
            beyond =>
            {
                var bytes = Encoding.UTF8.GetBytes(beyond.Text);
                write(bytes);

                var faults = Load(pack, defTypes, bytes).Errors;

                Assert.That(faults.Select(fault => fault.Kind), Is.EqualTo(new[] { beyond.Kind }), beyond.Shape);
                Assert.That(
                    faults[0].Message,
                    Does.Contain(beyond.Limit.ToString(CultureInfo.InvariantCulture)),
                    $"{beyond.Shape} must be told which limit it passed");
            },
            writeLine: TestContext.Out.WriteLine,
            iter: LimitsToTry,
            threads: 1);
    }

    [Test]
    public void WithinThePerCaseLimit_ALoadStillRunningWhenTheLimitHasPassed_FailsTheCase()
    {
        Assert.That(
            () => WithinThePerCaseLimit(StillRunningPastThePerCaseLimit, []),
            Throws.TypeOf<AssertionException>().With.Message.StartWith("the load took"));
    }

    /// <summary>
    /// One pack, opened once, whose one def file every case rewrites: the pack's file list does not change,
    /// and a def file's bytes are read when the defs are read, so no case pays for opening a pack again.
    /// </summary>
    private static PackSet OpenedOverACaseFile(TestFolder folder, out Action<byte[]> write)
    {
        folder.Write("fuzz/pack.json", """
            { "id": "fuzz", "version": "1.0.0", "gameVersions": "(,)", "dependencies": [] }
            """);
        folder.WriteBytes($"fuzz/{CaseFile}", []);
        write = bytes => folder.WriteBytes($"fuzz/{CaseFile}", bytes);

        var packs = PackSet.Open([folder.PathOf("fuzz")]);
        Assert.That(packs.Ok, Is.True, "the fuzz pack itself must be sound");
        return packs;
    }

    private static DefSet Load(PackSet packs, DefTypeRegistry defTypes, byte[] bytes)
    {
        _casesRun++;

        // The case file is read here and handed to the load, not read inside the timed region below:
        // opening and reading a file is the file system's work and not the load's, and on this PC with
        // another build running it took 1.44 s on a 719-byte file (progress.md, T11). The whole path - the
        // file written, read, parsed and bound - still runs for every case; only the timing leaves out the
        // part another process on the PC can stall.
        var caseFile = packs.Lookup.Find(CaseFile).File!.Value.Read();

        return WithinThePerCaseLimit(() => DefSet.Of(packs.Lookup, defTypes, _ => caseFile), bytes);
    }

    /// <summary>
    /// The per-case watchdog. Reading and binding one def file is well under a millisecond here, so a load
    /// still running <see cref="PerCase"/> later is one that stopped making progress. Thrown rather than
    /// asserted, so that
    /// <see cref="WithinThePerCaseLimit_ALoadStillRunningWhenTheLimitHasPassed_FailsTheCase"/> can hold it
    /// to firing.
    /// </summary>
    private static DefSet WithinThePerCaseLimit(Func<DefSet> load, byte[] bytes)
    {
        var started = Stopwatch.GetTimestamp();
        var defs = load();
        var took = Stopwatch.GetElapsedTime(started);

        return took < PerCase
            ? defs
            : throw new AssertionException($"the load took {took} on {Shown(bytes)}");
    }

    // A load that stopped making progress, as the watchdog sees one: still running once the limit has
    // passed. Spun on the clock rather than slept, because a sleep is banned (quality/BannedSymbols.txt)
    // and because a load that hangs is burning the CPU rather than waiting on anything.
    private static DefSet StillRunningPastThePerCaseLimit()
    {
        var started = Stopwatch.GetTimestamp();
        SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(started) > PerCase);
        return DefSet.Of(ContentLookup.Of([]), Things.Registered());
    }

    private static bool IsANestedFieldLeftOut(ContentError fault)
        => fault.Kind == ContentErrorKind.MissingField && fault.Ids[^1].Contains('.', StringComparison.Ordinal);

    private static Gen<byte[]> Files() => Gen.OneOf(
        WellFormed().Select(Encoding.UTF8.GetBytes),
        Mutated(),
        SomethingLeftOut(),
        Gen.Byte.Array[1, 200].Select(DrawnFromTheDefAlphabet),
        Gen.Byte.Array[0, 60]);

    /// <summary>A def file the load binds, with every field kind in it and its values drawn.</summary>
    private static Gen<string> WellFormed() =>
        Gen.Select(Gen.Int[1, 3], Gen.Long[-9, 9], Gen.Int[0, 4], Gen.Bool, Gen.Int[0, 6], (defs, count, steps, enabled, nested) =>
        {
            var written = new StringBuilder("[\n");
            for (var at = 1; at <= defs; at++)
            {
                written.Append(CultureInfo.InvariantCulture, $$"""
                      {
                        "type": "sample:thing",
                        "id": "sample:thing-{{at:000}}",
                        "count": {{count}},
                        "rate": 0.{{(count < 0 ? -count : count)}},
                        "enabled": {{(enabled ? "true" : "false")}},
                        "label": "a thing",
                        "needs": "sample:other",
                        "steps": [{{string.Join(", ", Enumerable.Range(1, steps))}}],
                        "part": { "weight": {{nested}}.5, "limit": {{nested}} }
                      }{{(at < defs ? "," : string.Empty)}}

                    """);
            }

            return written.Append(']').ToString();
        });

    // A well-formed file with a handful of its bytes replaced: the shape a modder's typo takes, and the one
    // most likely to be structure the reader half understands.
    private static Gen<byte[]> Mutated() =>
        Gen.Select(WellFormed(), Gen.Byte.Array[2, 16], (text, edits) =>
        {
            var mutated = Encoding.UTF8.GetBytes(text);
            for (var at = 0; at + 1 < edits.Length; at += 2)
            {
                mutated[edits[at] % mutated.Length] = DefAlphabet[edits[at + 1] % DefAlphabet.Length];
            }

            return mutated;
        });

    // A well-formed file with one field taken out of it, or with only that field's value taken out: the shape
    // an omission takes rather than a typo, and the one that reaches a required field left out - of a def or
    // of the nested record inside it, where a field's presence is judged against that record's own fields.
    private static Gen<byte[]> SomethingLeftOut() =>
        Gen.Select(WellFormed(), Gen.Int[0, FieldsADefWrites.Length - 1], Gen.Bool, (text, field, valueOnly) =>
            Encoding.UTF8.GetBytes(Without(text, FieldsADefWrites[field], valueOnly)));

    /// <summary>
    /// The text with the first field of this name taken out: only its value, which leaves a file the reader
    /// cannot parse, or the field and its value together with the comma beside it, which leaves the def or
    /// the record it was in one field short.
    /// </summary>
    private static string Without(string text, string field, bool valueOnly)
    {
        var name = text.IndexOf($"\"{field}\":", StringComparison.Ordinal);
        Assert.That(name, Is.GreaterThanOrEqualTo(0), $"a well-formed def must write '{field}' for it to be left out");

        var value = text.IndexOf(':', name) + 1;
        var ends = EndOfValue(text, value);
        if (valueOnly)
        {
            return text.Remove(value, ends - value);
        }

        var next = SkipSpace(text, ends);
        if (next < text.Length && text[next] == ',')
        {
            return text.Remove(name, next + 1 - name);
        }

        // The last field of its def or record, so the comma that separated it from the field before goes
        // with it instead; otherwise what is left ends on a comma and is a syntax error rather than a def
        // missing a field.
        var before = text.LastIndexOf(',', name);
        Assert.That(before, Is.GreaterThanOrEqualTo(0), $"a well-formed def must write a field before '{field}'");

        return text.Remove(before, ends - before);
    }

    // Where the value written at this point ends, by the shapes a well-formed def writes: a record, a list,
    // text, or a number or truth value up to whatever follows it.
    private static int EndOfValue(string text, int from)
    {
        var at = SkipSpace(text, from);
        var ends = text[at] switch
        {
            '{' => AfterTheMatchOf(text, at, '{', '}'),
            '[' => AfterTheMatchOf(text, at, '[', ']'),
            '"' => text.IndexOf('"', at + 1) + 1,
            _ => text.IndexOfAny(WhatAValueEndsBefore, at),
        };

        return ends > at ? ends : text.Length;
    }

    private static int AfterTheMatchOf(string text, int from, char opens, char closes)
    {
        var depth = 0;
        for (var at = from; at < text.Length; at++)
        {
            depth += text[at] == opens ? 1 : text[at] == closes ? -1 : 0;
            if (depth == 0)
            {
                return at + 1;
            }
        }

        return text.Length;
    }

    private static int SkipSpace(string text, int from)
    {
        var at = from;
        while (at < text.Length && char.IsWhiteSpace(text[at]))
        {
            at++;
        }

        return at;
    }

    /// <summary>The four limits a def file can pass, each as a file that passes it by a drawn amount.</summary>
    private static Gen<(string Shape, string Text, ContentErrorKind Kind, int Limit)> PastALimit() => Gen.OneOf(
        Gen.Int[1, 136].Select(over =>
            ("nesting", new string('[', ContentReader.MaxDepth + over) + new string(']', ContentReader.MaxDepth + over),
                ContentErrorKind.NestingTooDeep, ContentReader.MaxDepth)),
        Gen.Int[1, 64].Select(over =>
            ("a list", OneDef("\"steps\": [1, 2, 3]",
                    $"\"steps\": [{string.Join(", ", Enumerable.Repeat('1', DefSet.MaxListLength + over))}]"),
                ContentErrorKind.ListTooLong, DefSet.MaxListLength)),
        Gen.Int[1, 64].Select(over =>
            ("text", OneDef("\"a thing\"", $"\"{new string('x', DefSet.MaxTextBytes + over)}\""),
                ContentErrorKind.TextTooLong, DefSet.MaxTextBytes)),
        Gen.Int[1, 64].Select(over =>
            ("a digit string", OneDef("\"rate\": 0.1", $"\"rate\": 0.{new string('1', Core.NumberText.MaxDigits + over)}"),
                ContentErrorKind.MalformedNumber, Core.NumberText.MaxDigits)));

    private static string OneDef(string written, string instead) => $$"""
        [
          {
            "type": "sample:thing",
            "id": "sample:thing-001",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "a thing",
            "needs": "sample:other",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 }
          }
        ]
        """.Replace(written, instead, StringComparison.Ordinal);

    private static byte[] DrawnFromTheDefAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var at = 0; at < draws.Length; at++)
        {
            picked[at] = DefAlphabet[draws[at] % DefAlphabet.Length];
        }

        return picked;
    }

    private static string Shown(byte[] bytes)
    {
        var text = Convert.ToHexString(bytes);
        return text.Length <= 160 ? $"0x{text}" : $"0x{text[..160]}... ({bytes.Length} bytes)";
    }
}
