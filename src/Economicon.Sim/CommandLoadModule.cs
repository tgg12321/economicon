// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module that runs the <c>command-load</c> world beside <see cref="CoreLoadModule"/>: a thousand
/// commands a tick, a tenth of them refused, and ten thousand sim events published and read in the same tick
/// (the epic's <c>Performance</c> shape for this child). Its orders and events are synthetic and have no game
/// meaning: the scenario measures what commands and events cost a tick, not what they mean. A host submits
/// the tick's orders through <see cref="World.Submit{TInput}"/>, as a session, a console or a peer does; a
/// mod that wants to run beside it names this module's ID as a dependency and its systems' IDs in a
/// constraint.
/// </summary>
public sealed class CommandLoadModule : IModule
{
    /// <summary>The commands one tick of the scenario is given (goal.md, <c>Performance</c>).</summary>
    public const int OrdersPerTick = 1_000;

    /// <summary>
    /// How many of them the action refuses: a tenth, which the host submits as orders of nothing. Each one
    /// costs the tick a rejection event and a line through the world's log.
    /// </summary>
    public const int RejectedPerTick = OrdersPerTick / 10;

    /// <summary>The sim events one tick publishes and reads.</summary>
    public const int EventsPerTick = 10_000;

    /// <summary>The rows the orders go to, which a payload names one of.</summary>
    public const int Rows = 1_024;

    /// <summary>The one column the orders and the event total each have.</summary>
    public const int Column = 0;

    /// <summary>
    /// The lines a tick of the world may write: twice the rejections of a tick, so the load writes every
    /// line it wrote when its baseline was stored and the limit is still checked on each one, as
    /// <c>diag-load</c>'s is. The limit itself is <c>m1-jobs</c>' and not this module's.
    /// </summary>
    public const int LogLinesPerTick = 2 * RejectedPerTick;

    /// <summary>Why the action refuses an order of nothing, which is a tenth of the commands.</summary>
    public const string AmountNotPositive = $"{Pack}:command-load-amount-not-positive";

    /// <summary>Why it refuses an order for a row the load does not have.</summary>
    public const string NoSuchRow = $"{Pack}:command-load-no-such-row";

    // The engine's own reserved pack, which every part of the suite's loads is named in (CoreLoadModule).
    private const string Pack = PackManifest.ReservedId;

    private CommandLoad? _load;

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests). An ID is made at
    // world build and by a host before its first submit, never in a tick.
    /// <summary>The ID of the action a command runs, and of the command type that runs it.</summary>
    public static NamespacedId OrderId => new($"{Pack}:command-load-order");

    /// <summary>The ID of the table store the orders go to.</summary>
    public static NamespacedId OrdersId => new($"{Pack}:command-load-orders");

    /// <summary>The ID of the one-row store the reading system folds the tick's events into.</summary>
    public static NamespacedId EventTotalId => new($"{Pack}:command-load-event-total");

    /// <summary>The ID of the sim event type a tick publishes ten thousand of.</summary>
    public static NamespacedId EventId => new($"{Pack}:command-load-event");

    /// <summary>The ID of the system that publishes them.</summary>
    public static NamespacedId PublishId => new($"{Pack}:command-load-publish");

    /// <summary>The ID of the system that reads them, and the tick's rejection events with them.</summary>
    public static NamespacedId ReadId => new($"{Pack}:command-load-read");

    /// <summary>The module's ID: what a mod names to depend on it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:command-load");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the load is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The commands the ticks of the world built last applied since the last
    /// <see cref="StartCounting"/>; none until one has run.
    /// </summary>
    public long CommandsApplied => _load?.CommandsApplied ?? 0;

    /// <summary>The commands they rejected, counted off the engine's own rejection events.</summary>
    public long CommandsRejected => _load?.CommandsRejected ?? 0;

    /// <summary>The sim events they published.</summary>
    public long EventsPublished => _load?.EventsPublished ?? 0;

    /// <summary>The sim events the reading system read in those ticks.</summary>
    public long EventsRead => _load?.EventsRead ?? 0;

    /// <summary>
    /// The sum of the orders the rows of that world hold: the state its commands left, so a tick that
    /// counted its work without doing it shows here.
    /// </summary>
    public long OrderTotal => _load?.OrderTotal ?? 0;

    /// <summary>The number its reading system folded the ticks' events into.</summary>
    public long EventTotal => _load?.EventTotal ?? 0;

    /// <summary>
    /// The order of the command numbered <paramref name="sequence"/> in a tick: every tenth one is an order
    /// of nothing, which the action refuses, so a tenth of a tick's commands are rejected. A host reads it
    /// on the tick path, so it allocates nothing.
    /// </summary>
    public static CommandLoadOrder OrderOf(int sequence) =>
        new(sequence % Rows, sequence % 10 == 0 ? 0 : sequence + 1);

    /// <summary>
    /// Counts the ticks of the world built last from here: what a benchmark pass reports is what its
    /// measured ticks did. Nothing to count until a world has been built from the module.
    /// </summary>
    public void StartCounting() => _load?.StartCounting();

    /// <summary>
    /// Makes the load for the world being built - its stores and its event type are that world's - and adds
    /// its two systems to <see cref="SystemPhase.Update"/>, the reader after the publisher, so the events of
    /// a tick are read in the tick they were published in.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var orders = builder.AddTableStore(OrdersId, Rows, typeof(long));
        var total = builder.AddTableStore(EventTotalId, rowCount: 1, typeof(long));
        var load = new CommandLoad(
            orders,
            total,
            builder.AddEventType<CommandLoadEvent>(EventId),
            builder.GetEventType<CommandRejected>(new NamespacedId(CommandRejections.EventType)));
        _load = load;

        var order = builder.AddAction(
            new ActionDeclaration<CommandLoadOrder>(OrderId, new CommandLoadOrderAction(load))
            {
                Writes = [OrdersId],
            });
        builder.AddCommandType(OrderId, order, ReadOrder);

        builder.AddSystem(new SystemDeclaration(PublishId, SystemPhase.Update, new PublishingSystem(load)));
        builder.AddSystem(
            new SystemDeclaration(ReadId, SystemPhase.Update, new ReadingSystem(load))
            {
                After = [PublishId],
                Writes = [EventTotalId],
            });
    }

    // The payload reader of the module's command type, as a method of the module rather than the struct's
    // generated static one: Roslyn keeps the delegate it makes of a static method in a static field of the
    // assembly the conversion is written in, and a simulation assembly holds no static state a world could
    // reach (the determinism rule, as WorldTunables.ReadSet does). A mod's own assembly is free to hand in
    // its struct's generated Read.
    private CommandLoadOrder ReadOrder(ref ByteReader reader) => CommandLoadOrder.Read(ref reader);

    // The system that publishes the tick's ten thousand events.
    private sealed class PublishingSystem(CommandLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Publish(in context);
    }

    // The system that reads them, and the tick's rejection events with them.
    private sealed class ReadingSystem(CommandLoad load) : ISystem
    {
        public void Run(in SystemContext context) => load.Read();
    }
}
