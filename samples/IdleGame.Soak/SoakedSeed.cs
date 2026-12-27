// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;

namespace IdleGame.Soak;

/// <summary>
/// One seed of the game played by one bot, with every rule the world holds itself to checked on every tick.
/// It watches the figures a long run passes through as it goes, because a restart clears the coins and the
/// stock away and what a run reached is only known by looking every tick.
/// </summary>
internal sealed class SoakedSeed : IDisposable
{
    /// <summary>
    /// Room for every workshop the game's own caps allow, standing at once. A world cannot be given more
    /// live entity IDs than it may need, and the soak plays long enough to buy every one of them.
    /// </summary>
    private const int LiveEntityIds = 1_024;

    /// <summary>How many rows of each store the world keeps while the soak reads its figures.</summary>
    private const int ChunkSize = 16;

    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;
    private readonly JobScheduler _jobs;
    private readonly TableStore _stock;
    private readonly TableStore _coins;
    private readonly TableStore _restarts;

    /// <summary>
    /// Builds the world one seed is soaked in, from the content and modules a host would hand it.
    /// </summary>
    /// <param name="content">The defs and compiled rules the world is built from.</param>
    /// <param name="modules">The modules the world is built with, the game's own among them.</param>
    /// <param name="seed">The world seed, so two soaks of one seed play the same game.</param>
    /// <param name="checkpointInterval">
    /// Every how many ticks the world records a hash of the whole of itself. One, which is what the figures
    /// a soak reports are taken from, except for the pass that records a failure bundle's replay: a hash
    /// costs 21 bytes in that replay and the replay has to stay inside what a reader will read, and how often
    /// a world hashes itself changes nothing it computes (design section 4.4).
    /// </param>
    internal SoakedSeed(GameContent content, IModule[] modules, ulong seed, int checkpointInterval = 1)
    {
        ArgumentNullException.ThrowIfNull(modules);

        // Written nowhere: a million ticks of a log kept in memory would grow without end, and nothing in a
        // soak reads what a tick logged. What a soak reports instead is its own figures and the rule a tick
        // broke, which come off the world.
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8, ticksPerSample: 1);
        _jobs = new JobScheduler(threadCount: 1);
        var builder = new WorldBuilder(modules)
        {
            Seed = new WorldSeed(seed),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            Defs = content.Defs,
            Rules = content.Rules,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = LiveEntityIds,

            // Every rule on every tick, which is what a soak is for: a world that checked every seventh tick
            // would let a run pass through a state no tick may leave it in.
            CheckInterval = 1,
            CheckpointInterval = checkpointInterval,
            TimedTickCapacity = 8,
        };
        this.World = builder.Build();

        // What the world was built from, as a replay of this seed records it: the bundle a broken seed
        // leaves is made by playing the seed again, and a playback is held to these.
        this.Inputs = ReplayWorldInputs.Of(builder);

        // Taken once: a tick of the soak asks the world for no store, so watching the figures allocates
        // nothing however long the run is.
        _stock = (TableStore)this.World.GetStore(IdleModule.Stock);
        _coins = (TableStore)this.World.GetStore(IdleModule.Coins);
        _restarts = (TableStore)this.World.GetStore(IdleModule.Restarted);
    }

    /// <summary>The world this seed is played in.</summary>
    internal World World { get; }

    /// <summary>What that world was built from, as a replay of this seed records it.</summary>
    internal ReplayWorldInputs Inputs { get; }

    /// <summary>
    /// Plays <paramref name="ticks"/> ticks of the game with <paramref name="bot"/>, and reports what the run
    /// came to. A tick that breaks a rule ends this seed and is named in the row; every seed after it is
    /// still played, because one world's fault says nothing about the next world's.
    /// </summary>
    internal PlayedSeed Play(ulong seed, string bot, long ticks)
    {
        var play = this.Playing(bot);
        for (var tick = 0L; tick < ticks && this.PlayOneTick(play); tick++)
        {
        }

        return new PlayedSeed(
            seed,
            bot,
            this.TicksPlayed,
            this.Restarts(),
            this.CommandsRefused,
            this.World.ChecksRun,
            this.PeakCoins,
            this.PeakStock,
            this.World.FinalStateHash(),
            this.Broken);
    }

    /// <summary>How many ticks of this seed have been played and broke no rule.</summary>
    internal long TicksPlayed { get; private set; }

    /// <summary>How many commands those ticks refused in all.</summary>
    internal long CommandsRefused { get; private set; }

    /// <summary>The most coins the game held at once over those ticks.</summary>
    internal long PeakCoins { get; private set; }

    /// <summary>The most units of one good it held at once over those ticks.</summary>
    internal long PeakStock { get; private set; }

    /// <summary>The rule this seed's world broke, or null while it has broken none.</summary>
    internal BrokenRule? Broken { get; private set; }

    /// <summary>
    /// Plays one tick: the bot's commands, the world's own work, its rules checked, and the figures the run
    /// passed through taken in. False once the seed is finished, which is when a tick broke a rule.
    /// </summary>
    internal bool PlayOneTick(Action play)
    {
        ArgumentNullException.ThrowIfNull(play);

        if (this.Broken is not null)
        {
            return false;
        }

        play();
        try
        {
            this.World.Advance();
        }
        catch (InvariantFailedException failed)
        {
            this.Broken = BrokenRule.Of(failed);
            return false;
        }

        this.CommandsRefused += this.World.RejectedCommandCount;
        this.TicksPlayed++;
        this.PeakCoins = Math.Max(this.PeakCoins, this.Coins());
        this.PeakStock = Math.Max(this.PeakStock, this.MostOfOneGood());
        return true;
    }

    /// <summary>What one tick of the named bot's play does, ready to be called every tick.</summary>
    /// <param name="bot">The bot that plays, as a command line and a report name it.</param>
    /// <param name="recording">
    /// The replay's command log every command is written into as well as sent, or null for a pass nobody is
    /// recording, which is every pass but the one a failure bundle is made of.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="bot"/> is not a bot the game ships.</exception>
    internal Action Playing(string bot, CommandLogWriter? recording = null)
    {
        // Always through the controls and a sink of this seed's own, recorded or not: a pass played again to
        // bundle a failure has to send exactly what the pass that failed sent, so both go the one way in.
        var controls = new PlayerControls(TheCommandsOf(this.World, recording));
        switch (bot)
        {
            case SoakBots.Greedy:
                var greedy = new GreedyBot(this.World, this.World.Defs, controls);
                return greedy.Play;
            case SoakBots.Random:
                var drawing = new RandomBot(this.World, this.World.Defs, controls);
                return drawing.Play;
            default:
                throw new ArgumentException($"The game ships no bot called '{bot}'.", nameof(bot));
        }
    }

    /// <summary>
    /// Plays this seed again as far as <paramref name="brokenTick"/>, recording every command and every
    /// checkpoint into <paramref name="replay"/>, and gives the world as it stood before that tick. The
    /// commands of the broken tick itself are recorded without playing it: the replay has to carry them for
    /// a playback to reach the failure, and this pass has no reason to run a tick already known to break.
    /// </summary>
    /// <param name="bot">The bot that played the pass being bundled.</param>
    /// <param name="brokenTick">The tick that broke a rule, as the soak reported it.</param>
    /// <param name="replay">The replay being recorded, whose head has already been written.</param>
    internal WorldSnapshot RecordUpToTheBrokenTick(string bot, long brokenTick, ReplayWriter replay)
    {
        ArgumentNullException.ThrowIfNull(replay);

        // This world's own interval and not one of the replay's choosing: a playback reads how far the
        // recording got as its last checkpoint plus the interval the head declares, so a trail recorded on
        // other ticks than the world hashes on would say the run stopped where it did not.
        var checkpointsEvery = this.Inputs.CheckpointInterval;
        var play = this.Playing(bot, replay.CommandLog);
        for (var tick = 0L; tick < brokenTick; tick++)
        {
            play();
            this.World.Advance();
            if (tick % checkpointsEvery == 0)
            {
                replay.Checkpoint(tick, this.World.FinalStateHash());
            }
        }

        var before = WorldSnapshot.Of(this.World);
        play();
        return before;
    }

    /// <summary>The command types this seed's world registered, as a replay's command log names them.</summary>
    internal NamespacedId[] CommandTypes()
    {
        var types = new NamespacedId[this.World.CommandTypeCount];
        for (var order = 0; order < types.Length; order++)
        {
            types[order] = this.World.GetCommandType(order);
        }

        return types;
    }

    // Where a bot's commands go: into the world, as a game on one machine sends them, and into the replay
    // where one is being recorded. Numbered and timed here exactly as PlayerControls numbers and times them
    // for a world of its own, so the two passes of one seed send the same commands in the same order.
    private static PlayerCommandSink TheCommandsOf(World world, CommandLogWriter? recording)
    {
        var sequence = 0L;
        return (type, slot, payload) =>
        {
            var command = new Command(type, slot, world.Tick, sequence++, payload);
            world.Submit(command);
            recording?.Record(command);
        };
    }

    /// <summary>How many coins the game holds now.</summary>
    internal long Coins() => _coins.Read<long>(IdleModule.CoinCount)[0];

    /// <summary>The most units of any one good the game holds now.</summary>
    internal long MostOfOneGood()
    {
        var counts = _stock.Read<long>(IdleModule.StockCount);
        var most = 0L;
        for (var row = 0; row < counts.Length; row++)
        {
            most = Math.Max(most, counts[row]);
        }

        return most;
    }

    /// <summary>How many times the run has been started over, on every restart the content holds.</summary>
    internal long Restarts()
    {
        var taken = _restarts.Read<long>(IdleModule.TimesTaken);
        var times = 0L;
        for (var row = 0; row < taken.Length; row++)
        {
            times += taken[row];
        }

        return times;
    }

    public void Dispose()
    {
        _jobs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }
}
