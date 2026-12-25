// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;

namespace TestMod;

/// <summary>
/// The stand-in mod's orders from outside: a dispatch desk of a few lanes in a table store the mod
/// registers, an action that sends crates down a lane with a validation of its own, a command type a player
/// or a peer submits to run it, and a system of the mod that runs the same action directly, as a mod's AI
/// does. All of it goes through the public API of Economicon.Core and Economicon.Sim, which is all a mod
/// has: the world applies the mod's command in the tick it targets, refuses what the mod's validation
/// refuses for the mod's own reason, and holds the mod's action to the stores it declared, as it does the
/// engine's own.
/// </summary>
public sealed class DispatchModule : IModule
{
    /// <summary>The store's one column: how many crates have gone down each lane.</summary>
    public const int CratesColumn = 0;

    /// <summary>How many crates a lane takes before the mod's validation refuses the next dispatch.</summary>
    public const long CratesALaneHolds = 10;

    /// <summary>The lane the mod's own system fills.</summary>
    public const int LaneTheModFills = 0;

    /// <summary>The fewest, the most and the starting number of crates the mod's own system sends a tick.</summary>
    public const long FewestCratesATick = 0;

    public const long MostCratesATick = 3;

    public const long CratesATickByDefault = 1;

    /// <summary>Why the mod refuses a dispatch its lane has no room for.</summary>
    public const string LaneFull = "testmod:lane-full";

    private const int Lanes = 3;

    /// <summary>The ID of the mod's table store, which is what the world's hash trail lists it under.</summary>
    public static NamespacedId Desk { get; } = new("testmod:desk");

    /// <summary>The ID of the mod's action, and of the command type that runs it.</summary>
    public static NamespacedId Dispatch { get; } = new("testmod:dispatch");

    /// <summary>The ID of the mod's system, which runs the action itself.</summary>
    public static NamespacedId System { get; } = new("testmod:dispatching");

    /// <summary>
    /// The ID of the mod's sim event type, which it publishes whenever crates go down a lane: another pack
    /// reads it in the same tick by this ID alone, and the host reads it when the tick closes.
    /// </summary>
    public static NamespacedId Dispatched { get; } = new("testmod:dispatched");

    /// <summary>
    /// The ID of the mod's tunable: how many crates its own system sends down its lane each tick. A host, a
    /// console or a peer changes it by submitting the engine's set-tunable command, and the mod's system
    /// reads what the tick it runs in is set to.
    /// </summary>
    public static NamespacedId CratesATick { get; } = new("testmod:crates-a-tick");

    /// <summary>
    /// The ID of the mod's console command: what a developer types into the console, and what a control
    /// client asks for by the same name, to read how many crates have gone down one lane.
    /// </summary>
    public static NamespacedId Crates { get; } = new("testmod:crates");

    /// <summary>What the mod's console command does, as the console and a control client are told it.</summary>
    public const string CratesMeans = "Answers how many crates have gone down one lane of the dispatch desk.";

    /// <summary>The lane the mod's console command answers for.</summary>
    public static ConsoleArgument Lane { get; } = new(
        "lane",
        ConsoleArgumentKind.WholeNumber,
        "Which lane of the desk to answer for, numbered from 0 in the order the desk holds them.");

    public NamespacedId Id { get; } = new("testmod:dispatch-desk");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the desk for the world being built, the action over it with the store it writes, the
    /// command type that runs that action, and the mod's own system, which declares the action's write as
    /// its own because it runs it.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var desk = builder.AddTableStore(Desk, Lanes, typeof(long));
        var dispatched = builder.AddOutboundEventType<TestMod.Dispatched>(Dispatched);
        var dispatch = builder.AddAction(
            new ActionDeclaration<Dispatch>(Dispatch, new Dispatching(desk, dispatched))
            {
                Writes = [Desk],
            });

        var cratesATick = builder.AddTunable(
            CratesATick, FewestCratesATick, MostCratesATick, CratesATickByDefault);

        builder.AddCommandType(Dispatch, dispatch, TestMod.Dispatch.Read);
        builder.AddConsoleCommand(
            Crates,
            CratesMeans,
            (in ControlRequest request, Utf8JsonWriter answer) => AnswerTheCrates(desk, request, answer),
            Lane);
        builder.AddSystem(
            new SystemDeclaration(System, SystemPhase.Update, new Dispatcher(dispatch, cratesATick))
            {
                Reads = [new NamespacedId(Tunables.Store)],
                Writes = [Desk],
            });
    }

    // What the mod's own console command answers: the crates that have gone down the lane it was given, read
    // off the mod's desk between ticks. A lane the desk does not hold is refused with the count it has, which
    // is what a developer who typed the wrong number needs to see; nothing of the world is touched.
    private static void AnswerTheCrates(TableStore desk, in ControlRequest request, Utf8JsonWriter answer)
    {
        var lane = ControlArguments.WholeNumber(request, Lane);
        if (lane < 0 || lane >= Lanes)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"lane {lane} is no lane of the dispatch desk, which has {Lanes}, numbered from 0."));
        }

        answer.WriteStartObject();
        answer.WriteNumber("lane"u8, lane);
        answer.WriteNumber("crates"u8, desk.Read<long>(CratesColumn)[(int)lane]);
        answer.WriteEndObject();
    }

    // Sends crates down a lane, and refuses a dispatch the lane has no room left for: the validation reads
    // the state of the moment it runs, so what a tick's earlier dispatches sent decides this one's verdict.
    private sealed class Dispatching(TableStore desk, WorldEvent<TestMod.Dispatched> dispatched)
        : IAction<Dispatch>
    {
        // Read once, as a mod reads every ID it names: a refusal on the tick path builds no text.
        private readonly ActionVerdict _laneFull = ActionVerdict.RejectedBecause(new NamespacedId(LaneFull));

        public ActionVerdict Validate(in SystemContext context, in Dispatch input)
        {
            if (input.Lane < 0 || input.Lane >= Lanes || input.Crates <= 0)
            {
                return _laneFull;
            }

            return desk.Read<long>(CratesColumn)[input.Lane] + input.Crates > CratesALaneHolds
                ? _laneFull
                : ActionVerdict.Accepted;
        }

        public void Apply(in SystemContext context, in Dispatch input)
        {
            var crates = desk.Write<long>(CratesColumn);
            crates[input.Lane] = checked(crates[input.Lane] + input.Crates);

            // Whoever ran the action: a command the world applied, or the mod's own system calling it.
            dispatched.Publish(in context, new TestMod.Dispatched(input.Lane, input.Crates));
        }
    }

    // The mod's own system, which sends crates down its lane through the action itself: the same validation
    // a command gets, and the reason comes back to the system instead of the world's log. How many it sends
    // is the mod's tunable, read for the tick it is running in, so an order that set it earlier in this tick
    // has already changed what the mod does.
    private sealed class Dispatcher(WorldAction<Dispatch> dispatch, Tunable<long> cratesATick) : ISystem
    {
        public void Run(in SystemContext context) =>
            dispatch.Run(in context, new Dispatch(LaneTheModFills, cratesATick.Value));
    }
}
