// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The engine module of the <c>turn-order</c> world, which the multi-slot scenario is written against: every
/// command writes its mark onto the end of one trail, so the trail reads as the order the tick applied its
/// commands in. Its commands do not commute, which is what lets a scenario claim the (player slot, sequence)
/// order a tick applies a turn in and have the claim fail when the order moves. Synthetic, with no game
/// meaning: a host submits the marks through <see cref="World.Submit{TInput}"/>, as a session, a console or a
/// peer does.
/// </summary>
public sealed class TurnOrderModule : IModule
{
    /// <summary>The lowest mark a command may carry; the action refuses one under it.</summary>
    public const int LowestMark = 1;

    /// <summary>The highest, so that one mark is one digit of the trail; the action refuses one over it.</summary>
    public const int HighestMark = 9;

    /// <summary>
    /// What one digit of the trail can hold: a mark, or none at all before a command wrote one there.
    /// </summary>
    public const int TrailDigitValues = HighestMark + 1;

    /// <summary>
    /// What the trail is kept under, which is <see cref="TrailDigitValues"/> to the twelve digits it keeps:
    /// a run of any length writes marks onto it without it ever climbing out of a <c>long</c>, which checked
    /// simulation arithmetic would fail a tick over.
    /// </summary>
    public const long TrailBound = 1_000_000_000_000;

    /// <summary>The column of the trail store holding the marks.</summary>
    public const int TrailColumn = 0;

    /// <summary>The column holding how many marks the world's ticks have applied.</summary>
    public const int AppliedColumn = 1;

    /// <summary>Why the action refuses a mark the trail has no digit for.</summary>
    public const string NoSuchMark = $"{Pack}:turn-order-no-such-mark";

    // The engine's own reserved pack, which every part of the suite's synthetic worlds is named in.
    private const string Pack = PackManifest.ReservedId;

    // The trail is one row: the world's whole state, which the scenario claims and the world hash is taken
    // over.
    private const int TrailRows = 1;

    private TableStore? _trail;

    // Made where they are asked for and never held in a static field: this is a simulation assembly, where
    // all state belongs to a World (the determinism rule, pinned by SimStaticStateTests).
    /// <summary>The ID of the command type a mark arrives as, and of the action it runs.</summary>
    public static NamespacedId MarkId => new($"{Pack}:turn-order-mark");

    /// <summary>The ID of the table store holding the trail and the marks applied to it.</summary>
    public static NamespacedId TrailId => new($"{Pack}:turn-order-trail");

    /// <summary>The module's ID: what a scenario or a mod names to run beside it.</summary>
    public NamespacedId Id { get; } = new($"{Pack}:turn-order");

    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>Nothing: the world is the engine's own and reads no other module's parts.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// The marks the ticks of the world built last have applied, as one number whose digits are those marks
    /// in the order they were applied; 0 until a world has been built from the module.
    /// </summary>
    public long Trail => _trail?.Read<long>(TrailColumn)[0] ?? 0;

    /// <summary>How many marks those ticks applied, which is every command they did not refuse.</summary>
    public long MarksApplied => _trail?.Read<long>(AppliedColumn)[0] ?? 0;

    /// <summary>
    /// Makes the trail of the world being built - the store is that world's - and registers the one command
    /// type its marks arrive as. The world has no system of its own: everything it does, a command does.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var trail = builder.AddTableStore(TrailId, TrailRows, typeof(long), typeof(long));
        _trail = trail;
        var mark = builder.AddAction(
            new ActionDeclaration<TurnOrderMark>(MarkId, new TurnOrderMarkAction(trail))
            {
                Writes = [TrailId],
            });
        builder.AddCommandType(MarkId, mark, ReadMark);
    }

    // The payload reader of the module's command type, as a method of the module rather than the struct's
    // generated static one: Roslyn keeps the delegate it makes of a static method in a static field of the
    // assembly the conversion is written in, and a simulation assembly holds no static state a world could
    // reach (the determinism rule, as CommandLoadModule.ReadOrder does).
    private TurnOrderMark ReadMark(ref ByteReader reader) => TurnOrderMark.Read(ref reader);
}
