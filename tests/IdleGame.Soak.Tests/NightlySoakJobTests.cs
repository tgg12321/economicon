// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Quality.Tests;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// What the nightly soak job of <c>.github/workflows/nightly.yml</c> must keep saying. The job is split into
/// shards, and a split is the one thing about it nothing else can check: shards that between them miss a
/// seed, or play one twice, run green having soaked fifteen worlds or seventeen passes of sixteen. The seeds
/// and ticks are read through the soak's own command line, so a shard is read here exactly as the program
/// reads it on the runner.
/// </summary>
[TestFixture]
internal sealed class NightlySoakJobTests
{
    /// <summary>The job that soaks the idle game, as the workflow names it.</summary>
    private const string TheSoakJob = "soak";

    /// <summary>The folder the shard writes its report into, which is the folder the job uploads.</summary>
    private const string TheReportsFolder = "${{ runner.temp }}/nightly-soak";

    [Test]
    public void NightlyWorkflow_SoaksEverySeedOfTheNightlyOnceBetweenItsShards()
    {
        var soaked = new List<ulong>();
        foreach (var shard in TheShards())
        {
            var arguments = SoakArguments.Parse(["--seeds", shard], out var refusal);
            Assert.That(arguments, Is.Not.Null, $"the shard '{shard}' is not a range a soak reads: {refusal}");
            for (var seed = arguments!.FirstSeed; ; seed++)
            {
                soaked.Add(seed);
                if (seed == arguments.LastSeed)
                {
                    break;
                }
            }
        }

        var nightly = Enumerable
            .Range(0, SoakArguments.SeedsOfTheNightly)
            .Select(step => SoakArguments.FirstSeedOfTheNightly + (ulong)step);

        Assert.Multiple(() =>
        {
            Assert.That(soaked, Is.Unique, "a seed is soaked by two shards");
            Assert.That(soaked, Is.EquivalentTo(nightly), "the shards do not soak the nightly's seeds");
        });
    }

    // The ticks a seed is played for and the bots that play it are the soak's own defaults, which its
    // command line calls the nightly's (SoakArgumentsTests). A shard that named either could shrink what the
    // night soaks without a test anywhere saying so, so a shard names neither and the defaults are the job.
    [Test]
    public void NightlyWorkflow_LetsTheSoaksOwnDefaultsSayHowLongAndWithWhichBots()
    {
        var soaking = TheSoakStep();

        Assert.Multiple(() =>
        {
            Assert.That(soaking, Does.Not.Contain("--ticks"));
            Assert.That(soaking, Does.Not.Contain("--bots"));
            Assert.That(SoakArguments.TicksOfTheNightly, Is.EqualTo(1_000_000L), "the epic's million ticks");
        });
    }

    // One folder, written by the soak and uploaded by the job whether the soak passed or failed: a seed that
    // broke a rule leaves its failure bundle beside the report there, so the artifact hands back something
    // that reproduces rather than a report alone. if-no-files-found: error, because a shard that wrote
    // nothing must redden its own job rather than hand back an empty download.
    [Test]
    public void NightlyWorkflow_UploadsTheFolderTheSoakWritesInto_WhetherItPassedOrFailed()
    {
        var soaking = TheSoakStep();
        var upload = TheStepsOfTheSoakJob()
            .Single(step => step.Contains("upload-artifact", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(soaking, Does.Contain($"--reports \"{TheReportsFolder}\""));
            Assert.That(upload, Does.Contain($"path: {TheReportsFolder}"));
            Assert.That(upload, Does.Contain("if: ${{ !cancelled() }}"));
            Assert.That(upload, Does.Contain("if-no-files-found: error"));
        });
    }

    // The log is the only place a reader without the download sees what the night soaked, and a reader opens
    // a red run to find out which seed broke. The step reads the report the soak wrote, by the one name the
    // soak writes it under, so a rename of either that left the other behind cannot print nothing and stay
    // green; and it runs on a failed shard too, which is the shard whose lines are worth reading.
    [Test]
    public void NightlyWorkflow_PrintsALineForEverySeedItSoaked_EvenWhereOneBrokeARule()
    {
        var printing = TheStepsOfTheSoakJob()
            .Single(step => step.Contains(SoakArguments.ReportFile, StringComparison.Ordinal));

        Assert.That(printing, Does.Contain("if: ${{ !cancelled() }}"));
    }

    // A shard whose play outlasts its limit is killed with nothing uploaded, so the job carries a limit and
    // the soak step a tighter one, exactly as the presentation job does: the step's own limit is what leaves
    // the report behind to be printed and uploaded.
    [Test]
    public void NightlyWorkflow_GivesTheSoakStepATighterLimitThanItsJob()
    {
        var job = TheSoakJobText();
        var step = TheSoakStep();

        Assert.Multiple(() =>
        {
            Assert.That(MinutesAllowedBy(job), Is.GreaterThan(0), "the job has no timeout-minutes");
            Assert.That(MinutesAllowedBy(step), Is.LessThan(MinutesAllowedBy(job)));
        });
    }

    // The seed ranges the job's matrix shards the nightly into, in the order the workflow lists them.
    private static string[] TheShards()
    {
        var job = TheSoakJobText();
        const string named = "seeds: [";
        var start = job.IndexOf(named, StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), "the soak job's matrix names no seeds");
        var list = job[(start + named.Length)..];
        var end = list.IndexOf(']', StringComparison.Ordinal);
        Assert.That(end, Is.GreaterThanOrEqualTo(0), "the soak job's seed list is never closed");
        return [.. list[..end].Split(',').Select(shard => shard.Trim().Trim('\''))];
    }

    private static string TheSoakJobText()
    {
        var job = CiWorkflow.JobNamed(TheSoakJob);
        Assert.That(job, Is.Not.Null, $"a workflow job named '{TheSoakJob}'");
        return job!;
    }

    private static string[] TheStepsOfTheSoakJob() => CiWorkflow.StepsOfTheJob(TheSoakJob);

    // The step that plays the soak: the one that runs the program, not the one that builds it.
    private static string TheSoakStep() => TheStepsOfTheSoakJob()
        .Single(step => step.Contains("IdleGame.Soak.dll", StringComparison.Ordinal));

    // The minutes a job or a step is allowed, or zero where it names no limit at all.
    private static int MinutesAllowedBy(string text)
    {
        const string named = "timeout-minutes: ";
        var start = text.IndexOf(named, StringComparison.Ordinal);
        if (start < 0)
        {
            return 0;
        }

        var minutes = text[(start + named.Length)..].TakeWhile(char.IsDigit);
        return int.TryParse(string.Concat(minutes), CultureInfo.InvariantCulture, out var allowed)
            ? allowed
            : 0;
    }
}
