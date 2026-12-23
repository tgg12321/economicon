// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

[Category("Slow")]
public class PatchedLoadDeterminismTests
{
    // Compare both loads to the same pre-optimization witness in every test process.
    [Test]
    public void RepeatedLoads_KeepTheFingerprintSlotsAndOrderedFaults()
    {
        var pack = Directory.CreateTempSubdirectory("economicon-bench-content-read-tests-");
        var patch = Directory.CreateTempSubdirectory("economicon-bench-patched-content-tests-");
        try
        {
            var mod = patch.FullName;
            var fixture = new PatchedContentLoad(new ContentReadLoad(pack.FullName), mod);
            var first = Snapshot(fixture);
            Assert.That(Snapshot(fixture), Is.EqualTo(first));

            // The real fixture has no errors. Add bad files in reverse order for a nonempty comparison.
            File.WriteAllText(Path.Combine(mod, "defs", "z.json"), "42");
            File.WriteAllText(Path.Combine(mod, "defs", "a.json"), "true");
            var faults = Faults(fixture);
            Assert.That(Faults(fixture), Is.EqualTo(faults));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.Fingerprint, Is.EqualTo("0xB525A1725F1C0EBF"));
                Assert.That(first.Slots, Is.EqualTo(
                    "6F070F8552165D38DAF0F78968C9D087A44792D7BC5337FE2FC9CA2D8BDDFA3E"));
                Assert.That(faults, Is.EqualTo(
                    "37FC9B3E747849BAC9A2AA8134994592DC89262531CC935FD0FA7816D07AFFA2"));
            }
        }
        finally
        {
            pack.Delete(recursive: true);
            patch.Delete(recursive: true);
        }
    }

    private static (string Fingerprint, string Slots) Snapshot(PatchedContentLoad fixture)
    {
        using var packs = PackSet.Open(fixture.Sources);
        var types = ModuleDefTypes.Of(new ContentReadModule());
        var load = ContentLoad.Of(packs, types, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty);
        var ids = new string[PatchedContentLoad.DefsBoundPerTick];
        foreach (var def in load.Defs)
        {
            if (!load.Database!.TryGetSlot(def.Id, out var slot))
            {
                throw new InvalidOperationException(def.Id.ToString());
            }
            ids[slot] = def.Id.ToString();
        }
        Assert.That(ids, Has.None.Null);
        var bytes = Encoding.UTF8.GetBytes(string.Join("\n", ids));
        return (ContentFingerprint.Of(load, packs, types, [], []).ToString(), Convert.ToHexString(SHA256.HashData(bytes)));
    }

    private static string Faults(PatchedContentLoad fixture)
    {
        using var packs = PackSet.Open(fixture.Sources);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(new ContentReadModule()), new RuleValueCatalogue([]));
        Assert.That(load.Errors, Has.Length.EqualTo(2));
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartArray();
            foreach (var error in load.Errors)
            {
                error.WriteJson(writer);
            }
            writer.WriteEndArray();
        }
        return Convert.ToHexString(SHA256.HashData(bytes.ToArray()));
    }
}
