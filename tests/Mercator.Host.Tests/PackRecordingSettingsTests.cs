// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Content.Tests;
using Mercator.Core;
using Mercator.Sim;
using NUnit.Framework;

namespace Mercator.Host.Tests;

public class PackRecordingSettingsTests
{
    private const string Shipped =
        """{"width":0,"height":0,"picturesPerSecond":60,"quality":60,"largestFileMegabytes":0,"encoder":"software","framesHeldAtOnce":6,"keyframeSeconds":2,"longestWaitSeconds":30}""";

    private static readonly NamespacedId Trailer = new("base:trailer");

    [Test]
    public void Load_OfAPackAndAModThatPatchesIt_GivesTheSettingsTheModLeft()
    {
        var settings = new PackRecordingSettings();

        var load = Load(settings, Shipped, """{"quality":90,"largestFileMegabytes":30}""");

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
            Assert.That(settings.TryResolve(Trailer, out var left), Is.True);
            Assert.That(left, Is.EqualTo(new RecordingSettings
            {
                PicturesPerSecond = 60,
                Quality = 90,
                LargestFileMegabytes = 30,
                Encoder = RecordingEncoder.Software,
            }));
        });
    }

    [TestCase("""{"width":63}""", "width")]
    [TestCase("""{"height":4097}""", "height")]
    [TestCase("""{"picturesPerSecond":0}""", "picturesPerSecond")]
    [TestCase("""{"quality":101}""", "quality")]
    [TestCase("""{"largestFileMegabytes":-1}""", "largestFileMegabytes")]
    [TestCase("""{"encoder":"webm"}""", "encoder")]
    [TestCase("""{"framesHeldAtOnce":1}""", "framesHeldAtOnce")]
    [TestCase("""{"keyframeSeconds":11}""", "keyframeSeconds")]
    [TestCase("""{"longestWaitSeconds":0}""", "longestWaitSeconds")]
    public void Load_OfAPatchOutOfRange_NamesTheModAndTheFieldAndKeepsNothing(string patch, string field)
    {
        var settings = new PackRecordingSettings();

        var error = Load(settings, Shipped, patch).Errors.Single();

        Assert.Multiple(() =>
        {
            Assert.That(error.Ids, Is.EqualTo(new[] { "engine:recording", "base:trailer", field }));
            Assert.That(error.Where.Pack, Is.EqualTo("mod"));
            Assert.That(settings.TryResolve(Trailer, out _), Is.False);
        });
    }

    private static ContentLoad Load(PackRecordingSettings settings, string shipped, string patch)
    {
        using var folder = TestFolder.Create();
        using var packs = PackSet.Open(
        [
            TestPacks.PackAt(folder, "base", null, ("defs/recording.json", Def("add", shipped))),
            TestPacks.PackAt(folder, "mod", "base", ("defs/recording.json", Def("patch", patch))),
        ]);
        return ContentLoad.Of(packs, ModuleDefTypes.Of(new Module()), new RuleValueCatalogue([]), settings.Load);
    }

    private static string Def(string verb, string fields) =>
        $$"""[{"type":"engine:recording","id":"base:trailer","{{verb}}":{{fields}}}]""";

    private sealed class Module : IModule
    {
        public NamespacedId Id => new("base:module");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<RecordingDef>(PackRecordingSettings.DefType, RecordingJson.Default);
    }
}
