// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.WithoutAudio.Tests;

/// <summary>
/// What a run that makes no sound loads: the verbs that simulate a world run with the audio assembly taken
/// out of this fixture's own folder, so the simulation and everything under it reach no mixer, no sound def
/// and no device (goal.md of engine-audio, *The simulation never knows*: the headless stack does not load
/// the audio project). It reads what a run really loads rather than what a project file says, the way
/// <c>Economicon.Cli.WithoutSdl.Tests</c> reads what a verb that draws nothing loads.
/// </summary>
/// <remarks>
/// A project of its own: the assembly is missing from its output folder for the whole process, so every test
/// of the repo that plays a sound would fail beside these. Two verbs are left out on purpose and stand here
/// as the negative controls - <c>econ content</c> reads a pack's sound and bus defs, and <c>econ info
/// --json</c> names every engine assembly this build holds, the audio one among them.
/// </remarks>
[NonParallelizable]
public class WithoutAudioTests
{
    // Design section 9: 0 ok.
    private const int Ok = 0;

    // A world of the engine's own, and a world built from packs on the disk: the second one reads content
    // through the loader a mod's pack goes through, which is where a sound def would be bound.
    private static readonly string[][] HeadlessRuns =
    [
        ["run", "scenarios/diag-load.json", "10 of 10 ticks"],
        ["run", "scenarios/pack-load.json", "5 of 5 ticks"],
    ];

    // The negative controls: without them every test below would pass on a folder that still held the
    // assembly perfectly well and prove nothing at all.
    [TestCase("info", "--json")]
    [TestCase("audio", "packs/economicon.audio")]
    public void Verb_ThatReachesTheAudioAssembly_CannotRunWithoutIt(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        Assert.That(
            () => Program.Run(arguments, output, error, TimeProvider.System),
            Throws.InstanceOf<FileNotFoundException>().With.Message.Contains("Economicon.Audio"));
    }

    [TestCase("info")]
    [TestCase("rules", "samples")]
    public void Verb_ThatMakesNoSound_RunsWithTheAudioAssemblyUnloadable(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments, output, error, TimeProvider.System);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(Ok));
        Assert.That(output.ToString(), Is.Not.Empty);
    }

    /// <summary>
    /// The one that matters: a whole simulation, ticked from a scenario and hashed, with no audio assembly
    /// to load. A tick that reached the mixer - or a module of the engine's own catalog that registered a
    /// sound def type on the way - would throw instead of running.
    /// </summary>
    [TestCaseSource(nameof(HeadlessRuns))]
    public void Run_OfAScenario_TicksAWorldWithTheAudioAssemblyUnloadable(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(arguments[..^1], output, error, TimeProvider.System);

        Assert.That(error.ToString(), Is.Empty);
        Assert.That(exitCode, Is.EqualTo(Ok));
        Assert.That(output.ToString(), Does.Contain(arguments[^1]).And.Contains("Pass."));
    }
}
