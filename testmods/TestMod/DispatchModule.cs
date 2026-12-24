// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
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

    /// <summary>What the mod's console command says it does, as whoever lists the commands prints it.</summary>
    public const string LaneMeans = "Says how many crates have gone down the lane you name.";

    /// <summary>Why the mod's console command refuses a lane the desk has not got.</summary>
    public const string NoSuchLane = "the desk has three lanes";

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
    /// The ID of the mod's console command: a question about the desk that a console, the CLI or a control
    /// client asks by name and the mod answers itself.
    /// </summary>
    public static NamespacedId Lane { get; } = new("testmod:lane");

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
        builder.AddConsoleCommand(new ConsoleCommandDeclaration(Lane, LaneMeans, argument =>
            int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var lane)
            && lane is >= 0 and < Lanes
                ? ConsoleAnswer.Says(LaneSays(lane, desk.Read<long>(CratesColumn)[lane]))
                : ConsoleAnswer.Refuses($"'{argument}' is no lane of the desk: {NoSuchLane}.")));
        builder.AddSystem(
            new SystemDeclaration(System, SystemPhase.Update, new Dispatcher(dispatch, cratesATick))
            {
                Reads = [new NamespacedId(Tunables.Store)],
                Writes = [Desk],
            });
    }

    /// <summary>What the mod's console command answers about a lane, which a test reads it back by.</summary>
    public static string LaneSays(int lane, long crates) =>
        string.Create(CultureInfo.InvariantCulture, $"lane {lane} has taken {crates} crates");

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
