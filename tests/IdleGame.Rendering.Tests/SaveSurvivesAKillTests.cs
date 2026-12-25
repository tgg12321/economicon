// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using IdleGame.Run;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// What a slot holds after the program writing to it is killed. A slot's file is only ever replaced whole
/// (<c>SaveSlots</c>), so whichever instant the kill lands on, the slot holds a save a build can load: the
/// one that was already there or the new one, never half of either.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SaveSurvivesAKillTests
{
    /// <summary>
    /// How long the test waits for the program to start writing a save before it gives up waiting for the
    /// moment to kill it. Far longer than the second between its saves, because the program has a window to
    /// open and its packs to read before the first one.
    /// </summary>
    private static readonly TimeSpan BeforeTheKill = TimeSpan.FromSeconds(60);

    /// <summary>How long a run that saves once by hand is given to finish.</summary>
    private static readonly TimeSpan LongEnoughToSaveOnce = TimeSpan.FromSeconds(60);

    /// <summary>How often the killed program saves itself, which is as often as a line may ask for.</summary>
    private const string AsOftenAsItMay = "1";

    /// <summary>More ticks than the program can play before the kill, so it never stops of its own accord.</summary>
    private const string MoreTicksThanItWillPlay = "1000000";

    private string _saves = string.Empty;

    [SetUp]
    public void MakeAFolderOfItsOwn() =>
        _saves = Path.Combine(Path.GetTempPath(), $"economicon-idle-killed-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveTheFolder()
    {
        if (Directory.Exists(_saves))
        {
            Directory.Delete(_saves, recursive: true);
        }
    }

    /// <summary>
    /// A program killed while it saves leaves the slot holding a whole save that loads. The test puts a save
    /// in the slot, starts a program that goes on saving itself into the same slot, kills it, and then reads
    /// and loads what the slot holds (work/m7-idle-game/goal.md, *Saves*).
    /// </summary>
    [Test]
    [Category("Slow")]
    public void Kill_OfAProgramWhileItSaves_LeavesTheSlotHoldingAWholeSaveThatLoads()
    {
        var first = TheSaveAlreadyInTheSlot();
        var killed = AProgramThatGoesOnSavingItself(_saves);

        var halfWritten = Killed(killed, _saves);

        var slots = new SaveSlots(_saves);
        var listed = slots.List()[SaveSlots.TimerSlot];
        using var into = AWorldOfTheGame();
        var refusal = slots.Load(SaveSlots.TimerSlot, into.World, out _);
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"the slot held {listed.Bytes} bytes at tick {listed.Tick} after the kill; the save already there was {first} bytes; the kill landed {(halfWritten ? "while a save was being written" : "with no save in flight")}"));
        Assert.Multiple(() =>
        {
            Assert.That(halfWritten, Is.True, "the program never started writing a save to kill it during");
            Assert.That(listed.Refused, Is.Null, "the slot no longer reads as a save");
            Assert.That(listed.Tick, Is.Not.Null);
            Assert.That(refusal, Is.Null, "the slot no longer loads");
            Assert.That(into.World.Tick, Is.EqualTo(listed.Tick));
            Assert.That(first, Is.Positive, "nothing was in the slot before the kill");
        });
    }

    // A save put in the timer's slot by a run of the program itself, which is the save that must still be
    // there and loadable if the kill lands before the next one is moved into place.
    private long TheSaveAlreadyInTheSlot()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Program.Run(
            [
                "--ticks", "1", "--size", "64x64", "--saves", _saves,
                "--player-folder", Path.Combine(_saves, "player"),
                "--save-slot", "0", "--autosave-seconds", "0",
            ],
            output,
            error,
            content: null,
            LongEnoughToSaveOnce);
        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        var listed = new SaveSlots(_saves).List()[SaveSlots.TimerSlot];
        Assert.That(listed.Tick, Is.Not.Null, "the first run saved nothing to load after the kill");
        return listed.Bytes;
    }

    // The program started and left playing, saving itself into the same slot as often as a line may ask.
    private static Process AProgramThatGoesOnSavingItself(string saves)
    {
        var program = Path.Combine(AppContext.BaseDirectory, "IdleGame.Run.dll");
        Assert.That(program, Does.Exist);
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
        {
            program, "--ticks", MoreTicksThanItWillPlay, "--size", "64x64", "--saves", saves,
            "--player-folder", Path.Combine(saves, "player"), "--autosave-seconds", AsOftenAsItMay,
        })
        {
            start.ArgumentList.Add(argument);
        }

        return Process.Start(start) ?? throw new InvalidOperationException("the game did not start.");
    }

    // Kills the program the moment it opens the file a save is written to, and answers whether that moment
    // came. The folder itself is what the test waits on, so the kill lands inside the write rather than at a
    // guessed time: the save's bytes are going down and the slot has not been replaced yet.
    private static bool Killed(Process killed, string saves)
    {
        using (killed)
        {
            var slot = Path.GetFileName(new SaveSlots(saves).FileOf(SaveSlots.TimerSlot));
            using var folder = new FileSystemWatcher(saves, slot + SaveSlots.WhileItIsWritten);
            var saving = folder.WaitForChanged(WatcherChangeTypes.Created, BeforeTheKill);
            killed.Kill(entireProcessTree: true);
            killed.WaitForExit();
            return !saving.TimedOut;
        }
    }

    // A world of the game the killed program played, built from the same pack beside the program, so the
    // save in the slot is loaded into a world of the same modules and stores.
    private static AWorldOfItsOwn AWorldOfTheGame()
    {
        IModule[] modules = [new IdleModule()];
        using var packs = PackSet.Open([Path.Combine(IdleGameRun.BesideTheProgram, "IdleGame", "pack")]);
        Assert.That(packs.Ok, Is.True, "the game's pack could not be opened");
        var content = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        Assert.That(content.Ok, Is.True, "the game's content could not be read");
        return new AWorldOfItsOwn(modules, content.Database!, content.Rules);
    }

    private sealed class AWorldOfItsOwn : IDisposable
    {
        private readonly JobScheduler _jobs = new(1);

        public AWorldOfItsOwn(IModule[] modules, DefDatabase defs, CompiledRules rules) =>
            this.World = new WorldBuilder(modules)
            {
                Seed = new WorldSeed(IdleGameArguments.DefaultSeed),
                Time = TimeProvider.System,
                Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
                Metrics = new MetricSampler(capacity: 1),
                Profiler = new Profiler(TimeProvider.System, capacity: 1),
                Jobs = _jobs,
                Defs = defs,
                Rules = rules,
                ChunkSize = 1024,
                MaximumLiveEntityIds = IdleGameRun.MostWorkshops,
                TimedTickCapacity = 1,
            }.Build();

        public World World { get; }

        public void Dispose() => _jobs.Dispose();
    }
}
