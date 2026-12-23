// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a fingerprint of a real content set costs: the load <c>engine:patched-content-load</c> measures,
/// 24,500 defs with a mod's 8,500 changes over them, fingerprinted the way a save or a joining client would
/// (work/m3-fingerprint/goal.md, <c>Performance</c>: a median of 70 ms). Nothing here asserts a wall-clock
/// time, so a busy or slow machine cannot turn it red; the numbers go in progress.md, and the budget is held
/// by the bench scenario (<see cref="EngineSuite"/>). Slow, because it writes a pack of 20,000 defs and a mod
/// of 8,500 changes once for the class and loads them.
/// </summary>
[Category("Slow")]
public class ContentFingerprintScaleTests
{
    private string _contentFolder = string.Empty;
    private string _modFolder = string.Empty;
    private PatchedContentLoad _written = null!;

    [OneTimeSetUp]
    public void WriteTheFixture()
    {
        _contentFolder = OwnFolder("economicon-bench-content-read-tests");
        _modFolder = OwnFolder("economicon-bench-patched-content-tests");
        _written = new PatchedContentLoad(new ContentReadLoad(_contentFolder), _modFolder);
    }

    [OneTimeTearDown]
    public void RemoveTheFixture()
    {
        foreach (var folder in new[] { _contentFolder, _modFolder })
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    // The load is done once and left alone: what is measured is the fingerprint of content already loaded,
    // which is when a save, a replay or a joining client asks for one.
    [Test]
    public void Of_ThePatchedContentLoad_FingerprintsItAndReportsWhatItTook()
    {
        var defTypes = ModuleDefTypes.Of(new ContentReadModule());
        using var packs = PackSet.Open(_written.Sources);
        Assert.That(packs.Errors, Is.Empty, string.Join("; ", packs.Errors.Select(fault => fault.ToString())));
        var load = ContentLoad.Of(packs, defTypes, new RuleValueCatalogue([]));
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));

        var took = new double[PatchedContentLoad.MeasuredTicks];
        for (var pass = 0; pass < PatchedContentLoad.WarmUpTicks + took.Length; pass++)
        {
            var clock = Stopwatch.StartNew();
            var fingerprint = ContentFingerprint.Of(load, packs, defTypes, [], []);
            clock.Stop();
            Assert.That(fingerprint.Value, Is.Not.Zero);
            if (pass >= PatchedContentLoad.WarmUpTicks)
            {
                took[pass - PatchedContentLoad.WarmUpTicks] = clock.Elapsed.TotalMilliseconds;
            }
        }

        Array.Sort(took);
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"{load.Defs.Length} defs fingerprinted {took.Length} times: median {took[took.Length / 2]:F1} ms, "
                + $"fastest {took[0]:F1} ms, slowest {took[^1]:F1} ms"));
    }

    private static string OwnFolder(string prefix) =>
        Path.Combine(Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
}
