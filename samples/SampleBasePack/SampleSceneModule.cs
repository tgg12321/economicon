// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleBasePack;

/// <summary>
/// The sample pack's scene: a bounded set of figures that walk a box every tick and publish where they
/// stand, what number each is and what colour it is tinted, plus one command that recolours them all. It is
/// what the sample's views draw from, and it registers through the same calls a mod uses. A host that does
/// not register it sees nothing of it, so the pack's defs, rules and scenarios are untouched by its being here.
/// </summary>
public sealed class SampleSceneModule : IModule
{
    /// <summary>How many figures the scene holds when nothing says otherwise.</summary>
    public const int DefaultFigures = 8;

    /// <summary>How many colours the figures cycle through when nothing says otherwise.</summary>
    public const int DefaultTints = 4;

    /// <summary>The publication column holding how far east a figure stands.</summary>
    public const int EastColumn = 0;

    /// <summary>The publication column holding how far north a figure stands.</summary>
    public const int NorthColumn = 1;

    /// <summary>The publication column holding the figure's own number in the scene.</summary>
    public const int KindColumn = 2;

    /// <summary>The publication column holding the colour a figure is tinted.</summary>
    public const int TintColumn = 3;

    /// <summary>How far east a figure stands, in whole units.</summary>
    public static readonly NamespacedId EastId = new("sample:scene-east");

    /// <summary>How far north a figure stands, in whole units.</summary>
    public static readonly NamespacedId NorthId = new("sample:scene-north");

    /// <summary>
    /// The figure's own number in the scene. A view maps it to whatever it draws for that figure, so what a
    /// figure looks like is the view's and the pack's business and never a closed set in here.
    /// </summary>
    public static readonly NamespacedId KindId = new("sample:scene-kind");

    /// <summary>Which of the scene's colours a figure is tinted, as a number the recolour command moves.</summary>
    public static readonly NamespacedId TintId = new("sample:scene-tint");

    /// <summary>The publication a view subscribes to for everything it draws.</summary>
    public static readonly NamespacedId Figures = new("sample:scene");

    /// <summary>The recolour action, and the command type that runs it.</summary>
    public static readonly NamespacedId Recolour = new("sample:scene-recolour");

    /// <summary>
    /// How far east the box the figures walk reaches, in whole units: the one tunable this pack registers,
    /// so a panel over a run of the sample has a number of its own to list and to change
    /// (work/m5-devtools-console/goal.md, <i>How the owner will check it</i>). Every tick's walk reads it,
    /// so a set shows in the next publication and in the next frame drawn from it.
    /// </summary>
    public static readonly NamespacedId EastSpan = new("sample:scene-east-span");

    /// <summary>The narrowest box <see cref="EastSpan"/> takes: one whole unit still holds every figure.</summary>
    public const int NarrowestEastSpan = 1;

    /// <summary>
    /// The widest box it takes, which keeps a figure's place well inside the whole numbers a place is
    /// counted in however long the scene walks.
    /// </summary>
    public const int WidestEastSpan = 16;

    /// <summary>How far east the box reaches until a command sets it otherwise.</summary>
    public const int DefaultEastSpan = 8;

    /// <summary>Why a recolour of no colours, or of more than the scene has, is refused.</summary>
    public static readonly NamespacedId StepOutOfRange = new("sample:scene-step-out-of-range");

    private readonly int _figures;
    private readonly long _tints;

    /// <summary>The scene at its built-in size.</summary>
    public SampleSceneModule()
        : this(DefaultFigures, DefaultTints)
    {
    }

    /// <summary>
    /// The scene at a size a host chooses. Both numbers come from outside the mechanism so a pack can set
    /// them later without this being rewritten.
    /// </summary>
    /// <param name="figures">How many figures the scene holds.</param>
    /// <param name="tints">How many colours the figures cycle through.</param>
    public SampleSceneModule(int figures, int tints)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(figures, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(tints, 1);
        _figures = figures;
        _tints = tints;
    }

    public NamespacedId Id { get; } = new("sample:scene");

    public ModuleVersion Version { get; } = new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn { get; } = [];

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var scene = new SampleScene(builder, _figures, _tints);
        var tunables = new NamespacedId(Tunables.Store);
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("sample:scene-fill"), SystemPhase.PreUpdate, new FillSystem(scene))
            {
                Reads = [tunables],
                Writes = [EastId, NorthId, KindId, TintId],
            });
        builder.AddSystem(
            new SystemDeclaration(new NamespacedId("sample:scene-walk"), SystemPhase.Update, new WalkSystem(scene))
            {
                Reads = [KindId, tunables],
                Writes = [EastId, NorthId],
            });
        var recolour = builder.AddAction(
            new ActionDeclaration<SceneRecolour>(Recolour, new RecolourAction(scene))
            {
                Writes = [TintId],
            });
        builder.AddCommandType(Recolour, recolour, SceneRecolour.Read);
        builder.AddPublication(
            new PublicationDeclaration(Figures)
            {
                Components = [EastId, NorthId, KindId, TintId],
                Reads = [EastId, NorthId, KindId, TintId],
                PreviousValues = true,
            });
    }

    private sealed class FillSystem(SampleScene scene) : ISystem
    {
        public void Run(in SystemContext context) => scene.Fill(in context);
    }

    private sealed class WalkSystem(SampleScene scene) : ISystem
    {
        public void Run(in SystemContext context) => scene.Walk(context.Tick);
    }

    // The step comes from a payload a peer wrote, so it is checked here: a step of no colours would leave
    // the scene as it was and a step past the scene's colours would be the same as a smaller one.
    private sealed class RecolourAction(SampleScene scene) : IAction<SceneRecolour>
    {
        // Read once, as a module reads every ID it names: a rejection on the tick path builds no text.
        private readonly ActionVerdict _outOfRange = ActionVerdict.RejectedBecause(StepOutOfRange);

        public ActionVerdict Validate(in SystemContext context, in SceneRecolour input) =>
            input.Step > 0 && input.Step < scene.Tints ? ActionVerdict.Accepted : _outOfRange;

        public void Apply(in SystemContext context, in SceneRecolour input) => scene.Recolour(input.Step);
    }
}
