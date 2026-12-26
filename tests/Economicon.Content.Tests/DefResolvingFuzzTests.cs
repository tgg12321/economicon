// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using CsCheck;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Content.Tests;

/// <summary>
/// A pack set a player assembles is untrusted input (design section 8), and what every pack did to the defs
/// of the packs before it and what every def inherits is the part of a load no single file decides: the
/// parent graph and the operations are run over pack sets nobody wrote on purpose. Whatever comes in, the
/// load either resolves it or reports faults that each name a pack, a file and a line, in bounded time, and
/// never throws, never runs out of stack and gives the same result twice. A chain past the depth limit is
/// told the number.
/// </summary>
/// <remarks>
/// <see cref="DefSetFuzzTests"/> fuzzes one def file - its bytes, its JSON and each def's own fields. This
/// one fuzzes the stage above that: three packs in a load order a host cannot change, each writing defs,
/// parents and operations about the same handful of def IDs.
/// </remarks>
[Category("Slow")]
public class DefResolvingFuzzTests
{
    // The goal asks for at least ten thousand generated pack sets.
    private const long SetsToTry = 10_000;

    // The sample packs are one pack set and not a space to search, so their mutations are drawn a couple of
    // thousand ways: every draw garbles a committed file that loads with no fault at all, which is the one
    // shape a generator cannot reach - real content with one thing wrong with it.
    private const long MutationsToTry = 2_000;

    // A limit is a boundary and not a search, so a chain past it is drawn a couple of hundred ways rather
    // than thousands: the shapes are long, and one of each already reaches the rejection.
    private const long ChainsToTry = 200;

    private const string CaseFile = "defs/case.json";

    private const string Thing = "sample:thing";

    private const string Group = "sample:group";

    /// <summary>What <see cref="Whole"/> leaves out when it is to leave out nothing.</summary>
    private const int Nothing = -1;

    // Generators that had stopped reaching the stage this file is about would still pass every assertion
    // below, so the share of cases that get there is asserted too. A quarter of the cases is well under
    // what the well-formed draws alone reach and well over nothing.
    private const long LeastThatMustResolve = SetsToTry / 4;

    // Each fault kind this goal added, with a floor far under what the draws reach and far over nothing: a
    // generator that stopped writing parents, or operations about a def nothing declares, would otherwise
    // leave the whole stage unfuzzed and say nothing about it. Measured at 420, 154, 1,078 and 112 of
    // 10,000, and the rarest of the four is what the floor is set well under: the draws are random, so a
    // floor just below a count seen once is a flake waiting to happen.
    private const long LeastPerKind = SetsToTry / 200;

    /// <summary>
    /// What one case may take. A pack set of a dozen entries is read, bound and resolved in well under a
    /// millisecond here, so a load still running two seconds later is one that stopped making progress
    /// rather than one the PC was busy for - and the file system is left out of what is timed, so a disk
    /// another process has busy cannot fail a case either. Twice <see cref="DefSetFuzzTests"/>'s, because a
    /// case here is three files and two loads of them rather than one file and one load.
    /// </summary>
    private static readonly TimeSpan PerCase = TimeSpan.FromSeconds(2);

    /// <summary>
    /// A base pack, a mod that depends on it and a mod that depends on that one: three packs in a load
    /// order no host's own order can change, so an operation of the second acts on what the first left.
    /// </summary>
    private static readonly string[] ThePacks = ["base", "mod", "mod-2"];

    /// <summary>
    /// The handful of def IDs every pack of a case writes about, so three packs of four entries each meet on
    /// the same defs often enough to reach a replacement, a patch of a patch and a parent of a parent. One
    /// of them is of the other def type, so a parent drawn to it is a parent of another type; the last is
    /// declared by no entry the generator writes, so an operation drawn about it is one on a def that is
    /// not there.
    /// </summary>
    private static readonly (string Id, string Type, bool Declarable)[] TheIds =
    [
        ("sample:thing-0", Thing, true),
        ("sample:thing-1", Thing, true),
        ("sample:thing-2", Thing, true),
        ("sample:thing-3", Thing, true),
        ("sample:group-0", Group, true),
        ("sample:thing-gone", Thing, false),
    ];

    /// <summary>Every field a whole def of the first sample def type writes, one of them a nested record.</summary>
    private static readonly string[] ThingFields =
    [
        "\"count\": 7",
        "\"rate\": 0.5",
        "\"enabled\": true",
        "\"label\": \"a thing\"",
        "\"needs\": \"sample:thing-1\"",
        "\"steps\": [1, 2]",
        "\"measure\": { \"weight\": 1.5, \"limit\": 3 }",
    ];

    /// <summary>Every field a whole def of the second sample def type writes, all of them lists.</summary>
    private static readonly string[] GroupFields =
    [
        "\"members\": [\"sample:thing-1\"]",
        "\"measures\": [{ \"weight\": 1.5, \"limit\": 3 }]",
        "\"labels\": [\"a group\"]",
        "\"flags\": [true]",
        "\"rates\": [0.25]",
    ];

    /// <summary>
    /// What a patch body or a child's own fields write: some of a def's fields and not all of them, with a
    /// field of the nested record on its own so a merge of two records really does meet one.
    /// </summary>
    private static readonly string[] SomeThingFields =
    [
        "\"count\": 42",
        "\"rate\": 2.5",
        "\"measure\": { \"limit\": 9 }",
        "\"label\": \"written over\", \"note\": \"a note\"",
        "\"steps\": [7]",
        "\"measure\": { \"weight\": 0.25 }",
        "\"enabled\": false",
        "\"needs\": \"sample:thing-2\"",
    ];

    private static readonly string[] SomeGroupFields =
    [
        "\"labels\": [\"written over\"]",
        "\"flags\": [false, true]",
        "\"rates\": [1.5]",
        "\"measures\": [{ \"weight\": 0.5, \"limit\": 1 }]",
        "\"members\": []",
    ];

    /// <summary>The fault kinds this goal's stage reports, which the generated sets have to keep reaching.</summary>
    private static readonly ContentErrorKind[] TheKindsThisGoalAdded =
    [
        ContentErrorKind.MissingParent,
        ContentErrorKind.ParentCycle,
        ContentErrorKind.OperationOnMissingDef,
        ContentErrorKind.DefIdAlreadyDeclared,
    ];

    // The bytes a def file of this shape is written from, so a random draw reaches real structure far more
    // often than random noise does.
    private static readonly byte[] DefAlphabet = Encoding.UTF8.GetBytes(
        "{}[]\",:0123456789.-truefalsn \t\n\r/*\\typeidparentaddreplacepatchremovecountrate"
        + "enabledlabelneedsstepsmeasureweightlimitnotesample:thing-group-");

    private static readonly Dictionary<ContentErrorKind, int> CasesReporting = [];

    private static int _casesRun;

    private static int _casesResolved;

    /// <summary>
    /// The sample base pack and every sample pack that brings no code of its own and modifies none that does,
    /// since such a mod has nothing to load over here. They are found on disk beside the
    /// tests rather than listed here: a pack of files alone is a modder's pack as far as this test is
    /// concerned, so it names none of them and a sample pack added later is fuzzed the day it is written.
    /// </summary>
    private static string[] TheSamplePacks()
    {
        var sources = new List<string> { BasePack.Folder };
        var beside = Path.Combine(AppContext.BaseDirectory, "samplepacks");
        foreach (var folder in Directory.EnumerateDirectories(beside).Order(StringComparer.Ordinal))
        {
            var pack = Path.Combine(folder, "pack");
            if (IsAPackOfFilesAlone(pack))
            {
                sources.Add(pack);
            }
        }

        var ids = sources.Select(source => ManifestOf(source)?.Id).ToHashSet(StringComparer.Ordinal);
        sources.RemoveAll(source => ManifestOf(source) is { } manifest
            && manifest.Dependencies.Any(dependency => !ids.Contains(dependency.Id)));

        Assert.That(sources, Has.Count.GreaterThan(1), $"no sample pack of files alone was copied to '{beside}'");
        return [.. sources];
    }

    /// <summary>
    /// Whether the folder is a pack of files alone, which is a pack this test may garble a file of. A pack
    /// whose manifest names assemblies is laid out by a build: what is committed names files it does not hold
    /// until that build has run, so it is no loadable pack as it stands
    /// (<c>CommittedPackTests.IsNotLaidOutByABuild</c>) and garbling a def file of it would measure the fault
    /// the missing assembly already is. A folder with no manifest in it holds no pack either: a pack
    /// committed without one is a fault the content tool reports and this file does not. Reading the bytes
    /// alone is what makes the question answerable here, because it cannot fault on the files a pack is
    /// missing.
    /// </summary>
    private static bool IsAPackOfFilesAlone(string pack)
    {
        var manifest = Path.Combine(pack, PackManifest.FileName);
        return File.Exists(manifest)
            && PackManifest.Read(pack, File.ReadAllBytes(manifest)) is not { Manifest.Assemblies.Length: > 0 };
    }

    private static PackManifest? ManifestOf(string pack) =>
        PackManifest.Read(pack, File.ReadAllBytes(Path.Combine(pack, PackManifest.FileName))).Manifest;

    [Test]
    public void Of_AnyPackSetAtAll_ResolvesItOrReportsEveryFaultWithPackFileAndLine()
    {
        _casesRun = 0;
        _casesResolved = 0;
        CasesReporting.Clear();
        using var folder = TestFolder.Create();
        using var packs = OpenedOverACaseFilePerPack(folder);

        // Registered once: a registry is a load's input and not part of it.
        var defTypes = BothSampleTypes();

        Check.Sample(
            Sets(),
            files =>
            {
                var shown = Shown(files);
                var (first, again) = LoadedTwice(folder, packs, defTypes, files, shown);
                Holds(first, again, shown, ThePacks);

                if (first.Ok && first.Defs.Length > 0)
                {
                    _casesResolved++;
                }

                foreach (var kind in Kinds(first))
                {
                    CasesReporting[kind] = CasesReporting.GetValueOrDefault(kind) + 1;
                }
            },
            writeLine: TestContext.Out.WriteLine,
            iter: SetsToTry,

            // One thread: the time one case took is the time it took and not the time it waited for the
            // three files every case writes, and a seed replays the run it came from.
            threads: 1);

        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"{_casesRun} cases, {_casesResolved} resolved with defs left"));
        foreach (var kind in TheKindsThisGoalAdded)
        {
            TestContext.Out.WriteLine(FormattableString.Invariant(
                $"{CasesReporting.GetValueOrDefault(kind)} reported {ContentError.NameOf(kind)}"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(
                _casesRun,
                Is.AtLeast(SetsToTry),
                "the fuzz target must drive the load with every case asked for");
            Assert.That(
                _casesResolved,
                Is.AtLeast(LeastThatMustResolve),
                "the generators must still produce pack sets the load resolves");
            foreach (var kind in TheKindsThisGoalAdded)
            {
                Assert.That(
                    CasesReporting.GetValueOrDefault(kind),
                    Is.AtLeast(LeastPerKind),
                    $"the generators must still reach {ContentError.NameOf(kind)}");
            }
        });
    }

    /// <summary>
    /// The committed sample packs with a byte run of one of their def files garbled: real content, loaded
    /// the way a game loads it, with one thing wrong with it. Nothing is written to disk, so no case can
    /// touch the files the sample packs ship.
    /// </summary>
    [Test]
    public void Of_TheSamplePacksWithAFileGarbled_LoadsThemOrReportsEveryFaultWithPackFileAndLine()
    {
        var defTypes = new DefTypeRegistry();
        SamplePackTypes.Register(defTypes);
        using var packs = PackSet.Open([.. TheSamplePacks()]);
        Assert.That(packs.Errors, Is.Empty, Faults(packs.Errors));

        var defFiles = TheDefFilesOf(packs);
        var asCommitted = new byte[defFiles.Length][];
        for (var at = 0; at < defFiles.Length; at++)
        {
            asCommitted[at] = defFiles[at].Read().Bytes.ToArray();
        }

        var thePacks = ThePacksOf(packs);
        var faulted = 0;
        var cases = 0;
        Check.Sample(
            Gen.Select(Gen.Int[0, defFiles.Length - 1], Gen.Byte.Array[2, 24], (file, edits) => (File: file, Edits: edits)),
            drawn =>
            {
                cases++;
                var shown = FormattableString.Invariant(
                    $"{defFiles[drawn.File].Pack.Pack}/{defFiles[drawn.File].Path}, {drawn.Edits.Length / 2} bytes replaced");
                var read = HandedIn(defFiles, Garbled(asCommitted, drawn.File, drawn.Edits));
                var (first, again) = LoadedTwice(packs, defTypes, read, shown);
                Holds(first, again, shown, thePacks);
                if (!first.Ok)
                {
                    faulted++;
                }
            },
            writeLine: TestContext.Out.WriteLine,
            iter: MutationsToTry,
            threads: 1);

        TestContext.Out.WriteLine(FormattableString.Invariant($"{cases} mutations, {faulted} reported a fault"));

        // Most of a committed def file is comments, whitespace and text, and a byte replaced in any of them
        // leaves a pack set that still loads - which is a case worth running too, since the load has to
        // resolve it. So this is a floor and not an equality: measured at 610 of 2,000, a quarter is far
        // under what the draws reach and far over nothing, and a generator that had stopped garbling
        // anything that matters would otherwise pass without loading a single faulty pack set.
        Assert.That(faulted, Is.AtLeast(MutationsToTry / 4), "garbling a def file must reach a fault");
    }

    [Test]
    public void Of_AParentChainLongerThanADefMayInheritThrough_SaysSoNamingTheLimitAndNothingElse()
    {
        using var folder = TestFolder.Create();
        using var packs = OpenedOverACaseFilePerPack(folder);
        var defTypes = BothSampleTypes();

        Check.Sample(
            Gen.Select(Gen.Int[0, 80], Gen.Bool, (over, spread) => (Over: over, Spread: spread)),
            drawn =>
            {
                // A def may have MaxDepth defs above it, so the shortest chain past the limit is one def
                // longer than that: the root, the MaxDepth the root allows, and the one too many.
                var defs = DefParents.MaxDepth + 2 + drawn.Over;
                var shown = FormattableString.Invariant(
                    $"a chain of {defs} {(drawn.Spread ? "over three packs" : "in one pack")}");
                var (first, again) = LoadedTwice(folder, packs, defTypes, AChainOf(defs, drawn.Spread), shown);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        first.Errors.Select(fault => fault.Kind),
                        Is.EqualTo(new[] { ContentErrorKind.ParentChainTooLong }),
                        shown);
                    Assert.That(
                        first.Errors[0].Message,
                        Does.Contain(DefParents.MaxDepth.ToString(CultureInfo.InvariantCulture)),
                        $"{shown} must be told which limit it passed");

                    // The def one deeper than the limit is the one told, and every def above it resolves.
                    Assert.That(first.Errors[0].Ids, Does.Contain(IdAt(DefParents.MaxDepth + 1)), shown);
                    Assert.That(first.Defs, Has.Length.EqualTo(DefParents.MaxDepth + 1), shown);
                    Assert.That(Shape(again), Is.EqualTo(Shape(first)), shown);
                });
            },
            writeLine: TestContext.Out.WriteLine,
            iter: ChainsToTry,
            threads: 1);
    }

    [Test]
    public void WithinThePerCaseLimit_ALoadStillRunningWhenTheLimitHasPassed_FailsTheCase()
    {
        Assert.That(
            () => WithinThePerCaseLimit(StillRunningPastThePerCaseLimit, "a load that hangs"),
            Throws.TypeOf<AssertionException>().With.Message.StartWith("the load took"));
    }

    /// <summary>
    /// What every case of a generated pack set holds: one def file per pack, as that pack's own bytes. The
    /// sound shapes are drawn twice as often as each of the others, because a fuzz run that only ever
    /// reached faults would say nothing about the stage's own work - the merging, the provenance and the
    /// binding of a resolved def - which only a pack set that resolves exercises.
    /// </summary>
    private static Gen<byte[][]> Sets() => Gen.OneOf(Sound(), Sound(), WellFormed(), Mutated(), Noise());

    /// <summary>
    /// A pack set every pack of which acts on what the packs before it left: a chain of defs in the base
    /// pack, and each mod patching, replacing, removing or leaving alone each def that is still there, with
    /// a def of its own among them. Nothing here is a fault, so what is drawn is the parent graph and the
    /// operations and not what is wrong with them.
    /// </summary>
    private static Gen<byte[][]> Sound() =>
        Gen.Select(Gen.Int[1, 4], Gen.Bool.Array[4, 4], Gen.Int[0, 4].Array[8, 8], Gen.Int[0, 9].Array[12, 12], SoundSetOf);

    /// <summary>
    /// The base pack's chain and then each mod's operations over the defs that are still standing, with a
    /// remove passed over where another standing def inherits from the def it would take away: that is the
    /// one operation of the four whose soundness depends on the rest of the set.
    /// </summary>
    private static byte[][] SoundSetOf(int defs, bool[] chained, int[] actions, int[] fields)
    {
        var standing = new List<(string Id, string? Parent)>(defs);
        var written = new StringBuilder[ThePacks.Length];
        written[0] = new StringBuilder("[");
        for (var def = 0; def < defs; def++)
        {
            var parent = def > 0 && chained[def] ? IdAt(def - 1) : null;
            Entry(written[0], Declared(
                Thing, IdAt(def), parent, parent is null ? Whole(Thing, Nothing) : Some(Thing, fields[def])));
            standing.Add((IdAt(def), parent));
        }

        for (var pack = 1; pack < ThePacks.Length; pack++)
        {
            written[pack] = new StringBuilder("[");
            OneModsOperations(written[pack], standing, actions, fields, pack);
        }

        var files = new byte[ThePacks.Length][];
        for (var pack = 0; pack < files.Length; pack++)
        {
            files[pack] = Encoding.UTF8.GetBytes(written[pack].Append("\n]").ToString());
        }

        return files;
    }

    private static void OneModsOperations(
        StringBuilder written, List<(string Id, string? Parent)> standing, int[] actions, int[] fields, int pack)
    {
        var mine = $"sample:thing-of-{ThePacks[pack]}";
        for (var at = standing.Count - 1; at >= 0; at--)
        {
            var (id, parent) = standing[at];
            switch (actions[((pack - 1) * 4) + (at % 4)])
            {
                case 1:
                    Entry(written, Operation(Thing, id, "patch", Some(Thing, fields[((pack * 4) + at) % fields.Length])));
                    break;
                case 2:
                    // A replace brings the def whole and says nothing about what it inherits, so what it
                    // leaves is a def of its own fields alone.
                    Entry(written, Operation(Thing, id, "replace", Whole(Thing, Nothing)));
                    standing[at] = (id, null);
                    break;
                case 3 when !standing.Exists(def => string.Equals(def.Parent, id, StringComparison.Ordinal)):
                    Entry(written, Operation(Thing, id, "remove", string.Empty));
                    standing.RemoveAt(at);
                    break;
                default:
                    break;
            }
        }

        // A def of the mod's own, so a set where every one of the base pack's defs was taken away still has
        // something in it.
        Entry(written, Declared(Thing, mine, null, Whole(Thing, Nothing)));
        standing.Add((mine, null));
    }

    private static void Entry(StringBuilder written, string entry) =>
        written.Append(written.Length > 1 ? ",\n" : "\n").Append(entry);

    /// <summary>
    /// Three packs of up to four entries each, every entry about one of a handful of def IDs: a def, a def
    /// that names a parent, or one of the four operations on it.
    /// </summary>
    private static Gen<byte[][]> WellFormed() =>
        Gen.Select(OnePacksEntries(), OnePacksEntries(), OnePacksEntries(), (one, two, three) =>
            new[] { Encoding.UTF8.GetBytes(one), Encoding.UTF8.GetBytes(two), Encoding.UTF8.GetBytes(three) });

    private static Gen<string> OnePacksEntries() =>
        Gen.Select(
            Gen.Int[0, TheIds.Length - 1].Array[0, 4],
            Gen.Int[0, 9].Array[4, 4],
            Gen.Int[0, TheIds.Length - 1].Array[4, 4],
            Gen.Int[0, 9].Array[4, 4],
            FileOf);

    // A well-formed pack set with a handful of one file's bytes replaced: the shape a modder's typo takes,
    // and the one most likely to be structure the loader half understands.
    private static Gen<byte[][]> Mutated() =>
        Gen.Select(WellFormed(), Gen.Int[0, 2], Gen.Byte.Array[2, 16], Garbled);

    // Three files of bytes drawn from the alphabet a def file is written from, and empty files among them:
    // whatever a pack holds where a def file should be, every pack of the set is still read.
    private static Gen<byte[][]> Noise() =>
        Gen.Select(OneNoisyFile(), OneNoisyFile(), OneNoisyFile(), (one, two, three) => new[] { one, two, three });

    private static Gen<byte[]> OneNoisyFile() =>
        Gen.OneOf(Gen.Byte.Array[0, 120].Select(DrawnFromTheDefAlphabet), Gen.Byte.Array[0, 20]);

    /// <summary>
    /// One pack's def file: an entry per def ID drawn, with an ID its pack has already mentioned passed
    /// over, because one pack mentioning one ID twice is the binding stage's own fault and would stop every
    /// case that drew one before it reached the stage this file is about.
    /// </summary>
    private static string FileOf(int[] about, int[] does, int[] parents, int[] fields)
    {
        var written = new StringBuilder("[");
        var mentioned = new List<int>(about.Length);
        for (var at = 0; at < about.Length; at++)
        {
            if (mentioned.Contains(about[at]))
            {
                continue;
            }

            mentioned.Add(about[at]);
            written.Append(mentioned.Count > 1 ? ",\n" : "\n")
                .Append(EntryOf(about[at], does[at], parents[at], fields[at]));
        }

        return written.Append("\n]").ToString();
    }

    /// <summary>
    /// One entry: a def that writes every field of its type, a def that names a parent and writes some of
    /// them, or one of the four operations. An entry about the one ID no entry declares is always an
    /// operation that needs its def to be there already.
    /// </summary>
    private static string EntryOf(int about, int does, int parent, int fields)
    {
        var (id, type, declarable) = TheIds[about];
        return (declarable ? does : 6 + (does % 4)) switch
        {
            // A def the file holds whole, and one that calls itself the other def type while keeping its
            // ID: the fields are the named type's, so what another pack calls the same def is the resolving
            // stage's to judge and not the binding stage's.
            0 or 1 => Declared(type, id, null, Whole(type, Nothing)),
            2 => Declared(TheOtherTypeThan(type), id, null, Whole(TheOtherTypeThan(type), Nothing)),

            // A def a field short, which the binding stage judges when it names no parent and the resolving
            // stage judges on its resolved form when it does.
            3 => Declared(type, id, null, Whole(type, fields % 5)),
            4 or 5 => Declared(type, id, TheIds[parent].Id, Some(type, fields)),
            6 => Operation(type, id, "add", Whole(type, Nothing)),
            7 => Operation(type, id, "replace", Whole(type, Nothing)),
            8 => Operation(type, id, "patch", Some(type, fields)),
            _ => Operation(type, id, "remove", string.Empty),
        };
    }

    private static string Declared(string type, string id, string? parent, string fields) => $$"""
          {
            "type": "{{type}}",
            "id": "{{id}}",{{(parent is null ? string.Empty : $"\n    \"parent\": \"{parent}\",")}}
            {{fields}}
          }
        """;

    private static string Operation(string type, string id, string operation, string fields) => $$"""
          {
            "type": "{{type}}",
            "id": "{{id}}",
            "{{operation}}": { {{fields}} }
          }
        """;

    /// <summary>Every field of a def of this type, with the one at <paramref name="without"/> left out.</summary>
    private static string Whole(string type, int without)
    {
        var fields = string.Equals(type, Group, StringComparison.Ordinal) ? GroupFields : ThingFields;
        var written = new StringBuilder();
        for (var at = 0; at < fields.Length; at++)
        {
            if (at != without)
            {
                written.Append(written.Length > 0 ? ",\n    " : string.Empty).Append(fields[at]);
            }
        }

        return written.ToString();
    }

    /// <summary>Some of the fields of a def of this type, as a child's own fields or a patch body writes them.</summary>
    private static string Some(string type, int fields)
    {
        var some = string.Equals(type, Group, StringComparison.Ordinal) ? SomeGroupFields : SomeThingFields;
        return some[fields % some.Length];
    }

    private static string TheOtherTypeThan(string type) =>
        string.Equals(type, Group, StringComparison.Ordinal) ? Thing : Group;

    /// <summary>
    /// A chain of defs, each naming the one before it as its parent, written into one pack or spread over
    /// the three so that a chain no single pack holds is bounded the same way.
    /// </summary>
    private static byte[][] AChainOf(int defs, bool spread)
    {
        var written = new StringBuilder[ThePacks.Length];
        for (var pack = 0; pack < written.Length; pack++)
        {
            written[pack] = new StringBuilder("[");
        }

        for (var def = 0; def < defs; def++)
        {
            var writing = written[spread ? def % ThePacks.Length : 0];
            writing.Append(writing.Length > 1 ? ",\n" : "\n").Append(
                def == 0
                    ? Declared(Thing, IdAt(0), null, Whole(Thing, Nothing))
                    : Declared(Thing, IdAt(def), IdAt(def - 1), Some(Thing, def)));
        }

        var files = new byte[ThePacks.Length][];
        for (var pack = 0; pack < files.Length; pack++)
        {
            files[pack] = Encoding.UTF8.GetBytes(written[pack].Append("\n]").ToString());
        }

        return files;
    }

    private static string IdAt(int def) =>
        string.Create(CultureInfo.InvariantCulture, $"sample:thing-{def:D5}");

    /// <summary>A registry of both sample def types, registered the way a game or a mod registers one.</summary>
    private static DefTypeRegistry BothSampleTypes()
    {
        var registry = new DefTypeRegistry();
        SamplePackTypes.Register(registry);
        return registry;
    }

    /// <summary>
    /// One pack per name, each with the one def file every case rewrites, and each depending on the one
    /// before it so the load order is the order they are written here whatever order a host hands them in.
    /// </summary>
    private static PackSet OpenedOverACaseFilePerPack(TestFolder folder)
    {
        var paths = new string[ThePacks.Length];
        for (var at = 0; at < ThePacks.Length; at++)
        {
            paths[at] = TestPacks.PackAt(
                folder, ThePacks[at], at == 0 ? null : ThePacks[at - 1], (CaseFile, "[]"));
        }

        var packs = PackSet.Open([.. paths]);
        Assert.That(packs.Errors, Is.Empty, Faults(packs.Errors));
        return packs;
    }

    /// <summary>
    /// One case of a generated pack set: every pack's def file written, read back through its pack, and the
    /// load run twice over the same bytes. The files are read before the clock starts, because opening and
    /// reading a file is the file system's work and not the load's (progress.md, T11 of m3-defs-binding).
    /// </summary>
    private static (DefSet First, DefSet Again) LoadedTwice(
        TestFolder folder, PackSet packs, DefTypeRegistry defTypes, byte[][] files, string shown)
    {
        for (var at = 0; at < ThePacks.Length; at++)
        {
            folder.WriteBytes($"{ThePacks[at]}/{CaseFile}", files[at]);
        }

        var read = new Dictionary<string, PackFileResult>(StringComparer.Ordinal);
        foreach (var file in TheDefFilesOf(packs))
        {
            read[file.Pack.Pack] = file.Read();
        }

        return LoadedTwice(packs, defTypes, file => read[file.Pack.Pack], shown);
    }

    private static (DefSet First, DefSet Again) LoadedTwice(
        PackSet packs, DefTypeRegistry defTypes, Func<PackFile, PackFileResult> read, string shown)
    {
        _casesRun++;
        var first = WithinThePerCaseLimit(() => DefSet.Of(packs.Lookup, defTypes, read), shown);

        // The same bytes loaded a second time: a load whose result depended on a dictionary's own order, on
        // a static left over from the case before, or on anything but its input would differ here.
        return (first, DefSet.Of(packs.Lookup, defTypes, read));
    }

    /// <summary>
    /// What holds of every load of every pack set: every fault names a pack of the set, a def file and a
    /// line, every bound def's every field names one too, nothing is both faulty and ok, and the same bytes
    /// give the same result twice.
    /// </summary>
    private static void Holds(DefSet defs, DefSet again, string shown, string[] packs)
    {
        foreach (var fault in defs.Errors)
        {
            Assert.Multiple(() =>
            {
                Assert.That(fault.Kind, Is.Not.EqualTo(ContentErrorKind.None), shown);
                Assert.That(
                    fault.Stage,
                    Is.EqualTo(ContentStage.Binding).Or.EqualTo(ContentStage.Resolving),
                    shown);
                Assert.That(packs, Does.Contain(fault.Where.Pack), shown);
                Assert.That(fault.Where.Path, Does.StartWith(DefSet.Folder), shown);
                Assert.That(fault.Where.Line, Is.GreaterThan(0), shown);
                Assert.That(fault.Where.Column, Is.GreaterThan(0), shown);
                Assert.That(fault.Message, Is.Not.Empty, shown);
            });
        }

        foreach (var def in defs.Defs)
        {
            Assert.Multiple(() =>
            {
                Assert.That(packs, Does.Contain(def.Where.Pack), shown);
                foreach (var field in def.Fields)
                {
                    Assert.That(packs, Does.Contain(field.Where.Pack), $"{shown}: {field.Path}");
                    Assert.That(field.Where.Line, Is.GreaterThan(0), $"{shown}: {field.Path}");
                }
            });
        }

        Assert.That(defs.Ok, Is.EqualTo(defs.Errors.Length == 0), shown);
        Assert.That(Shape(again), Is.EqualTo(Shape(defs)), $"the same pack set twice: {shown}");
    }

    /// <summary>
    /// The whole result as text - every def with its place, its bound record and the place of each of its
    /// fields, and every fault with everything it reports - so two loads of one pack set are compared on
    /// all of it and not only on how many faults came out.
    /// </summary>
    private static string Shape(DefSet defs)
    {
        var text = new StringBuilder();
        foreach (var def in defs.Defs)
        {
            text.Append(CultureInfo.InvariantCulture, $"{def.TypeId} {def.Id} {def.Where} {def.Value}\n");
            foreach (var field in def.Fields)
            {
                text.Append(CultureInfo.InvariantCulture, $"  {field.Path} {field.Where}\n");
            }
        }

        foreach (var fault in defs.Errors)
        {
            text.Append(
                CultureInfo.InvariantCulture,
                $"! {ContentError.NameOf(fault.Stage)} {ContentError.NameOf(fault.Kind)} {fault.Where} ")
                .Append(
                    CultureInfo.InvariantCulture,
                    $"{fault.Message} [{string.Join(", ", fault.Ids)}] {fault.Also}\n");
        }

        return text.ToString();
    }

    /// <summary>Each fault kind one load reported, once apiece.</summary>
    private static ContentErrorKind[] Kinds(DefSet defs)
    {
        var kinds = new List<ContentErrorKind>();
        foreach (var fault in defs.Errors)
        {
            if (!kinds.Contains(fault.Kind))
            {
                kinds.Add(fault.Kind);
            }
        }

        return [.. kinds];
    }

    private static PackFile[] TheDefFilesOf(PackSet packs)
    {
        var found = new List<PackFile>();
        foreach (var file in packs.Lookup.Files)
        {
            if (file.Path.StartsWith(DefSet.Folder, StringComparison.Ordinal)
                && file.Path.EndsWith(".json", StringComparison.Ordinal))
            {
                found.Add(file);
            }
        }

        return [.. found];
    }

    private static string[] ThePacksOf(PackSet packs)
    {
        var names = new List<string>();
        foreach (var file in packs.Lookup.Files)
        {
            if (!names.Contains(file.Pack.Pack))
            {
                names.Add(file.Pack.Pack);
            }
        }

        return [.. names];
    }

    /// <summary>Every def file's bytes as they are to be handed to the load, in the order they are listed.</summary>
    private static Func<PackFile, PackFileResult> HandedIn(PackFile[] files, byte[][] bytes)
    {
        var read = new Dictionary<(string Pack, string Path), PackFileResult>();
        for (var at = 0; at < files.Length; at++)
        {
            read[(files[at].Pack.Pack, files[at].Path)] = new PackFileResult(bytes[at], null);
        }

        return file => read[(file.Pack.Pack, file.Path)];
    }

    /// <summary>
    /// The same files with a handful of one file's bytes replaced by bytes a def file is written from. The
    /// files are copied first: a generated value is drawn once and shrunk from, so a case that changed one
    /// would change what every case after it is drawn from.
    /// </summary>
    private static byte[][] Garbled(byte[][] files, int which, byte[] edits)
    {
        var copied = new byte[files.Length][];
        for (var at = 0; at < files.Length; at++)
        {
            copied[at] = [.. files[at]];
        }

        var garbled = copied[which % copied.Length];
        for (var at = 0; at + 1 < edits.Length && garbled.Length > 0; at += 2)
        {
            garbled[edits[at] % garbled.Length] = DefAlphabet[edits[at + 1] % DefAlphabet.Length];
        }

        return copied;
    }

    private static byte[] DrawnFromTheDefAlphabet(byte[] draws)
    {
        var picked = new byte[draws.Length];
        for (var at = 0; at < draws.Length; at++)
        {
            picked[at] = DefAlphabet[draws[at] % DefAlphabet.Length];
        }

        return picked;
    }

    /// <summary>
    /// The per-case watchdog. Reading and resolving a pack set of a dozen entries is well under a
    /// millisecond here, so a load still running <see cref="PerCase"/> later is one that stopped making
    /// progress. Thrown rather than asserted, so that
    /// <see cref="WithinThePerCaseLimit_ALoadStillRunningWhenTheLimitHasPassed_FailsTheCase"/> can hold it
    /// to firing.
    /// </summary>
    private static DefSet WithinThePerCaseLimit(Func<DefSet> load, string shown)
    {
        var started = Stopwatch.GetTimestamp();
        var defs = load();
        var took = Stopwatch.GetElapsedTime(started);

        return took < PerCase ? defs : throw new AssertionException($"the load took {took} on {shown}");
    }

    // A load that stopped making progress, as the watchdog sees one: still running once the limit has
    // passed. Spun on the clock rather than slept, because a sleep is banned (quality/BannedSymbols.txt)
    // and because a load that hangs is burning the CPU rather than waiting on anything.
    private static DefSet StillRunningPastThePerCaseLimit()
    {
        var started = Stopwatch.GetTimestamp();
        SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(started) > PerCase);
        return DefSet.Of(ContentLookup.Of([]), new DefTypeRegistry());
    }

    private static string Shown(byte[][] files)
    {
        var shown = new StringBuilder();
        for (var at = 0; at < files.Length; at++)
        {
            var text = Convert.ToHexString(files[at]);
            shown.Append(CultureInfo.InvariantCulture,
                $"{ThePacks[at]}: 0x{(text.Length <= 120 ? text : text[..120] + "...")} ");
        }

        return shown.ToString();
    }

    private static string Faults(IEnumerable<ContentError> faults) =>
        string.Join("; ", faults.Select(fault => fault.ToString()));
}
