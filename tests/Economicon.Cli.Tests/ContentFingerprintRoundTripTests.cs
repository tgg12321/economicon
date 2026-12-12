// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;
using SampleBasePack;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// The fingerprint over content written back out in the canonical form and loaded again: a save carries the
/// fingerprint of the content it was made with, so content that went through the writer has to fingerprint
/// as what it was (work/m3-fingerprint/goal.md). The sample base pack alone here, and a mod's own def type
/// loaded in process with its modules beside it; the base pack under the sample data mod is the same test in
/// the file that may name that pack.
/// </summary>
public class ContentFingerprintRoundTripTests
{
    private const string ModId = "testmod";
    private const string ModDefs = "defs/widgets.json";
    private const string Widget = "testmod:widget-001";

    /// <summary>What a host that loaded the test mod in process hands in: the modules it registered.</summary>
    private static readonly FingerprintedModule[] TheModsModules =
    [
        Fingerprinted(new FloorModule()),
        Fingerprinted(new StockroomModule()),
    ];

    [Test]
    public void ContentFingerprint_TheSampleBasePackWrittenBackOutAndLoadedAgain_IsTheSame()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var defTypes = Registered();

        var before = Fingerprint([BasePack.Folder], defTypes, [], into);
        var after = Fingerprint([Path.Combine(into, "sample")], defTypes, []);

        Assert.Multiple(() =>
        {
            Assert.That(before.ReasonItDiffersFrom(after), Is.Null);
            Assert.That(after.Value, Is.EqualTo(before.Value));
        });
    }

    // A mod's def type and a mod's modules, through the public registry and the public fingerprint alone,
    // which is the whole of what a mod gets: what the engine ships has no word for either of them.
    [Test]
    public void ContentFingerprint_AModsDefTypeWrittenBackOutAndLoadedAgain_IsTheSame()
    {
        using var folder = PackFolder.Create();
        var into = folder.PathOf("written");
        var defTypes = Registered();
        var mod = folder.Pack(
            "mod",
            PackFolder.Manifest(ModId, dependencies: "sample"),
            (ModDefs, $"[{AWidget(WidgetPack.WidgetType.ToString())}]"));

        var before = Fingerprint([BasePack.Folder, mod], defTypes, TheModsModules, into);
        var after = Fingerprint(
            [Path.Combine(into, "sample"), Path.Combine(into, ModId)], defTypes, TheModsModules);

        Assert.Multiple(() =>
        {
            Assert.That(before.ReasonItDiffersFrom(after), Is.Null);
            Assert.That(after.Value, Is.EqualTo(before.Value));
        });
    }

    /// <summary>
    /// The fingerprint of what <paramref name="sources"/> load as, with the canonical form written to
    /// <paramref name="writeTo"/> on the way when one is given.
    /// </summary>
    private static ContentFingerprint Fingerprint(
        string[] sources, DefTypeRegistry defTypes, FingerprintedModule[] modules, string? writeTo = null)
    {
        using var packs = PackSet.Open([.. sources]);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        if (writeTo is not null)
        {
            CanonicalContent.Of(load, packs, defTypes).WriteTo(writeTo);
        }

        var fingerprint = ContentFingerprint.Of(load, packs, defTypes, modules);
        TestContext.Out.WriteLine(
            $"{fingerprint} over {string.Join(", ", fingerprint.Packs.Select(pack => pack.Id))}");
        return fingerprint;
    }

    private static FingerprintedModule Fingerprinted(IModule module) => new(module.Id, module.Version);

    private static DefTypeRegistry Registered()
    {
        var registry = new DefTypeRegistry();
        BasePack.Register(registry);
        WidgetPack.Register(registry);
        return registry;
    }

    private static string AWidget(string type) => $$"""
        {
          "type": "{{type}}",
          "id": "{{Widget}}",
          "batch": 1,
          "price": 0.5,
          "sold": true,
          "name": "one",
          "madeIn": "sample:thing-001",
          "trail": [1, 2],
          "grade": { "weight": 0.25, "limit": 4 }
        }
        """;
}
