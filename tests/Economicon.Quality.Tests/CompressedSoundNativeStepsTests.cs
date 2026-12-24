// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The compressed sound format is decoded by an adopted pure-managed library, so the native build must be
/// shown to decode a real file of it rather than only to carry the code
/// (work/engine-audio/goal.md, *Risks and unknowns*).
/// </summary>
public class CompressedSoundNativeStepsTests
{
    private const string Job = "native-aot";

    // The committed file the audio tests are held to, which the job builds its pack from: nothing is
    // committed for CI alone, so a fixture that changed changes what the native binary decodes too.
    private const string TheCommittedFile = "tests/Economicon.Audio.Tests/sounds/chime.ogg";

    [Test]
    public void NativeAotJob_BuildsItsPackFromTheFileTheAudioTestsAreHeldTo()
    {
        var steps = CiWorkflow.StepsOfTheJob(Job);

        Assert.That(steps, Has.One.Contains(TheCommittedFile));
    }

    [TestCase("content validate", TestName = "NativeAotJob_ValidatesThePackWhoseSoundIsCompressed")]
    [TestCase("--play base:chime", TestName = "NativeAotJob_PlaysTheCompressedSoundFromThePublishedBinary")]
    public void NativeAotJob_RunsTheCompressedSoundThroughThePublishedBinary(string asked)
    {
        var running = CiWorkflow.StepsOfTheJob(Job)
            .Where(step => step.Contains("econ-aot/econ", StringComparison.Ordinal))
            .Where(step => step.Contains("ogg-pack", StringComparison.Ordinal));

        Assert.That(running, Has.One.Contains(asked));
    }
}
