// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleScreenPack;

/// <summary>
/// The sample screen's simulation side: a bounded set of lines that publish their number and a reading that
/// moves every tick, which is the synthetic data the screen is drawn from. It registers through the same
/// calls a mod uses, so what the screen shows reaches it the way a game's own data would.
/// </summary>
public sealed class SampleScreenModule : IModule
{
    /// <summary>How many lines the set holds when nothing says otherwise.</summary>
    public const int DefaultLines = 16;

    /// <summary>
    /// The publication's one column, which holds a line's reading. The line's own number is what the reading
    /// is built from and never moves, so it stays a component of the entity and is not published: a list on
    /// the screen shows one column, and the one worth showing is the one that moves.
    /// </summary>
    public const int ReadingColumn = 0;

    private readonly int _lines;

    /// <summary>The set at its built-in size.</summary>
    public SampleScreenModule()
        : this(DefaultLines)
    {
    }

    /// <summary>
    /// The set at a size a host chooses. The number comes from outside the mechanism so a pack can set it
    /// later without this being rewritten.
    /// </summary>
    /// <param name="lines">How many lines the set holds.</param>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one line.</exception>
    public SampleScreenModule(int lines)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        _lines = lines;
    }

    /// <summary>A line's own number, which is what the screen shows it by.</summary>
    public static NamespacedId NumberId => new("samplescreen:line-number");

    /// <summary>A line's reading, as a fixed-point value a view turns into the float it draws.</summary>
    public static NamespacedId ReadingId => new("samplescreen:line-reading");

    /// <summary>The publication a view subscribes to for everything the screen shows.</summary>
    public static NamespacedId Lines => new("samplescreen:lines");

    /// <summary>
    /// The ID this module registers itself under, which a registry of view models names as the registrant of
    /// the sample's own.
    /// </summary>
    public static NamespacedId ModuleId => new("samplescreen:base");

    /// <inheritdoc />
    public NamespacedId Id => ModuleId;

    /// <inheritdoc />
    public ModuleVersion Version { get; } = new(1, 0, 0);

    /// <inheritdoc />
    public IReadOnlyList<NamespacedId> DependsOn { get; } = [];

    /// <inheritdoc />
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var lines = new SampleLines(builder, _lines);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("samplescreen:fill"), SystemPhase.PreUpdate, new FillSystem(lines))
            {
                Writes = [NumberId, ReadingId],
            });
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("samplescreen:move"), SystemPhase.Update, new MoveSystem(lines))
            {
                Reads = [NumberId],
                Writes = [ReadingId],
            });
        builder.AddPublication(
            new PublicationDeclaration(Lines)
            {
                Components = [ReadingId],
                Reads = [ReadingId],
            });
    }

    private sealed class FillSystem(SampleLines lines) : ISystem
    {
        public void Run(in SystemContext context) => lines.Fill(in context);
    }

    private sealed class MoveSystem(SampleLines lines) : ISystem
    {
        public void Run(in SystemContext context) => lines.Move(context.Tick);
    }
}
