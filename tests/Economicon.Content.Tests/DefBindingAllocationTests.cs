// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// What checking one def costs the heap beyond what the def itself keeps. A load of 20,000 defs walks a
/// quarter of a million fields, so a string per field path is a quarter of a million strings the load pays a
/// collection for (work/m3-defs-binding/progress.md, T10). The walk keeps its own lists between defs, so
/// after the first few defs it has nothing left to allocate at all.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class DefBindingAllocationTests
{
    private const int WarmUpRuns = 20;

    private const int MeasuredRuns = 50;

    private const string ADef =
        """
        [
          {
            "type": "sample:thing",
            "id": "sample:thing-001",
            "count": 7,
            "rate": 0.1,
            "enabled": true,
            "label": "a thing",
            "needs": "sample:thing-002",
            "steps": [1, 2, 3],
            "part": { "weight": 2.5, "limit": 9 },
            "note": "a note"
          }
        ]
        """;

    // The walk tells a def's own two fields from a field of its def type by their bytes, and the compiler
    // cannot tie a UTF-8 literal to the string one beside it: a typo in either would make every def report
    // its type as an unknown field.
    [Test]
    public void TypeInBytesAndIdInBytes_AreTheTwoNamesTheLoaderReads()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Encoding.UTF8.GetString(ReservedFieldNames.TypeInBytes), Is.EqualTo(ReservedFieldNames.Type));
            Assert.That(Encoding.UTF8.GetString(ReservedFieldNames.IdInBytes), Is.EqualTo(ReservedFieldNames.Id));
        });
    }

    [Test]
    public void Check_OneDefOverAndOver_AllocatesNothing()
    {
        var read = ContentReader.Read("base", "defs/things.json", Encoding.UTF8.GetBytes(ADef));
        Assert.That(read.Error, Is.Null, "the def this measures is a well-formed def file");
        var def = new WrittenFields(read.File!.Root.Child(0));
        var options = DefTypeRegistry.ReadWith(ThingDefs.Default);
        var thing = options.GetTypeInfo(typeof(ThingDef));
        var handOff = new ArrayBufferWriter<byte>(1024);
        using var writer = new Utf8JsonWriter(handOff, DefBinder.HandOffWriting());
        var binding = new DefBinding(options, writer);
        var root = new DefBinding.FieldPath(string.Empty);

        var bytes = Allocation.Measure(
            WarmUpRuns, MeasuredRuns, _ => Walk(binding, thing, def, root, handOff, writer));

        Assert.That(bytes, Is.Zero);
    }

    private static void Walk(
        DefBinding binding,
        JsonTypeInfo thing,
        WrittenFields def,
        DefBinding.FieldPath root,
        ArrayBufferWriter<byte> handOff,
        Utf8JsonWriter writer)
    {
        handOff.ResetWrittenCount();
        writer.Reset(handOff);
        binding.StartOver(Things.Type, Things.Id, ContentStage.Binding, requiredFields: true);
        binding.Check(thing, def, root);
        writer.Flush();
        if (!binding.IsClean)
        {
            throw new InvalidOperationException(binding.Faults()[0].ToString());
        }
    }
}
