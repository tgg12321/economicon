// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// The work of one <c>command-load</c> world: the orders its commands apply, the events its systems publish
/// and read, and what each tick really did. One is made for each world the module registers in, so the
/// stores and the event types it reaches are that world's.
/// </summary>
internal sealed class CommandLoad
{
    // A row keeps its latest twelve digits, so a run of any length never overflows it, as the test module's
    // ledger does. Simulation arithmetic is checked, so a sum that climbed without a bound would fail a tick
    // rather than wrap.
    private const long Kept = 1_000_000_000_000;

    private readonly TableStore _orders;
    private readonly TableStore _total;
    private readonly WorldEvent<CommandLoadEvent> _events;
    private readonly WorldEvent<CommandRejected> _rejections;

    internal CommandLoad(
        TableStore orders, TableStore total, WorldEvent<CommandLoadEvent> events,
        WorldEvent<CommandRejected> rejections)
    {
        _orders = orders;
        _total = total;
        _events = events;
        _rejections = rejections;
    }

    /// <summary>The commands the world's ticks have applied since <see cref="StartCounting"/>.</summary>
    internal long CommandsApplied { get; private set; }

    /// <summary>
    /// The commands they rejected, counted off the engine's own rejection events rather than inside the
    /// action's validation, which reads the world and changes nothing.
    /// </summary>
    internal long CommandsRejected { get; private set; }

    /// <summary>The sim events the world's ticks have published since then.</summary>
    internal long EventsPublished { get; private set; }

    /// <summary>The sim events the reading system read in those ticks.</summary>
    internal long EventsRead { get; private set; }

    /// <summary>The sum of every order the world's rows hold: the state its commands left.</summary>
    internal long OrderTotal
    {
        get
        {
            var sum = 0L;
            foreach (var row in _orders.Read<long>(CommandLoadModule.Column))
            {
                sum += row;
            }

            return sum;
        }
    }

    /// <summary>The number its reading system folded the tick's events into.</summary>
    internal long EventTotal => _total.Read<long>(CommandLoadModule.Column)[0];

    /// <summary>
    /// Counts the ticks from here: what a benchmark pass reports is what its measured ticks did, and its
    /// warm-up ticks did the same work before them.
    /// </summary>
    internal void StartCounting()
    {
        CommandsApplied = 0;
        CommandsRejected = 0;
        EventsPublished = 0;
        EventsRead = 0;
    }

    /// <summary>Puts one accepted order in its row.</summary>
    internal void Apply(in CommandLoadOrder order)
    {
        var rows = _orders.Write<long>(CommandLoadModule.Column);
        rows[order.Row] = (rows[order.Row] + order.Amount) % Kept;
        CommandsApplied++;
    }

    /// <summary>Publishes the tick's ten thousand events, which the reading system below reads.</summary>
    internal void Publish(in SystemContext context)
    {
        for (var index = 0; index < CommandLoadModule.EventsPerTick; index++)
        {
            _events.Publish(in context, new CommandLoadEvent(index + context.Tick));
            EventsPublished++;
        }
    }

    /// <summary>
    /// Reads every event of the tick: the load's own, folded into its total, and the engine's rejection
    /// events, which are what a host or a pack learns a refused command from.
    /// </summary>
    internal void Read()
    {
        var sum = 0L;
        foreach (var published in _events.PublishedThisTick)
        {
            sum += published.Value;
        }

        EventsRead += _events.PublishedThisTick.Length;
        CommandsRejected += _rejections.PublishedThisTick.Length;
        var total = _total.Write<long>(CommandLoadModule.Column);
        total[0] = (total[0] + sum) % Kept;
    }
}
