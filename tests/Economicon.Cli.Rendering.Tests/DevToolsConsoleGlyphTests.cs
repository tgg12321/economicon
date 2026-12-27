// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The setup of the <c>devtools-console</c> scene draws every character the scene can show, so none is
/// rasterized inside a frame a pass measures. Run over the bench's own 10,000 rows and its own sort: sorted by
/// name the whole screen is one good's name, and the letters only the other name holds first appear when a
/// later sort turns the order around, long after the setup saw its frames go quiet. A fixture of its own
/// because only one <c>App</c> may exist in a process at a time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class DevToolsConsoleGlyphTests
{
    private const int WarmUpFrames = 2;

    // Both directions of a sort by each of the table's eight columns.
    private const int Frames = TableLoad.SortEveryFrames * 16;

    private DevToolsConsoleLoad _load = null!;

    [OneTimeSetUp]
    public void StartTheScene() =>
        _load = DevToolsConsoleLoad.Full(
            toolsOpen: false, WarmUpFrames, Frames - WarmUpFrames, TableLoad.SortEveryFrames);

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_ThroughEverySortOfTheTable_DrawsNoCharacterForTheFirstTime()
    {
        for (var frame = 0; frame < Frames; frame++)
        {
            _load.BeforeTick();
            _load.RunTick();
        }

        Assert.Multiple(() =>
        {
            Assert.That(_load.GlyphsAddedSinceTheSetup, Is.Zero);
            Assert.That(_load.Faults(), Is.Empty);
        });
    }
}
