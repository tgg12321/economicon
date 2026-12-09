// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A throwaway kind of world part, declared entirely in this test project through
/// <see cref="Economicon.Sim"/>'s public registration path: nothing in <c>src</c> knows it exists. It stands
/// in for the stores, components and job pools later packs bring, and exercises all three things such a part
/// needs: a module adds it from <see cref="IModule.Register"/>, it takes a per-system declaration (which
/// system to tally) and checks it against the systems the world really has, and it adds an engine step of its
/// own at a fixed point of a phase.
/// </summary>
internal sealed class TallyPart : IWorldPart
{
    /// <summary>The ID of the step the part adds, which a test reads back off the world's run order.</summary>
    internal const string Step = "test:tally";

    private readonly NamespacedId _step;
    private readonly List<NamespacedId> _declared = [];

    // Taken when the part is built, so a system reaching its own slot proves it reaches what the part built.
    private int[] _tallies = [];

    /// <summary>A part with its own identity and its own step, so a world can hold two of them.</summary>
    internal TallyPart(string id = "test:tally-part", string step = Step)
    {
        Id = new NamespacedId(id);
        _step = new NamespacedId(step);
    }

    /// <summary>The phase the part's step takes; the engine's own phase is open to a step.</summary>
    internal SystemPhase StepPhase { get; init; } = SystemPhase.Publish;

    /// <summary>The systems the part's step runs after.</summary>
    internal IReadOnlyList<NamespacedId> StepAfter { get; init; } = [];

    /// <summary>The systems the part's step runs before.</summary>
    internal IReadOnlyList<NamespacedId> StepBefore { get; init; } = [];

    public NamespacedId Id { get; }

    /// <summary>The systems the world had when the part was built, in the order it saw them.</summary>
    internal IReadOnlyList<RegisteredSystem> SystemsAtBuild { get; private set; } = [];

    /// <summary>How many times the part's step has run.</summary>
    internal int StepRuns { get; private set; }

    /// <summary>
    /// What a module calls while it registers to declare one of its systems tallied, getting back the slot
    /// that system's tally will live in. The declaration is the part's own, typed and kept in its own files.
    /// </summary>
    internal int Declare(NamespacedId system)
    {
        _declared.Add(system);
        return _declared.Count - 1;
    }

    /// <summary>What a system of the built world reaches: the slot the part made for it.</summary>
    internal void Tally(int slot) => _tallies[slot]++;

    /// <summary>How often the system in <paramref name="slot"/> has run.</summary>
    internal int TallyAt(int slot) => _tallies[slot];

    public void Build(WorldPartBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var seen = builder.Systems.ToArray();
        SystemsAtBuild = seen;
        foreach (var declared in _declared)
        {
            if (!Array.Exists(seen, system => system.Id == declared))
            {
                throw new InvalidOperationException(
                    $"The system '{declared}' was declared to the tally, but no module registered it.");
            }
        }

        _tallies = new int[_declared.Count];
        builder.AddStep(new SystemDeclaration(_step, StepPhase, new TallyStep(this))
        {
            After = StepAfter,
            Before = StepBefore,
        });
    }

    private sealed class TallyStep(TallyPart part) : ISystem
    {
        public void Run(in SystemContext context) => part.StepRuns++;
    }
}
