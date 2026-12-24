// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Analyzers;

/// <summary>
/// What the generator made of one marked class: the file to add, under its name, or the build errors to
/// report. Plain values throughout, for the reason <see cref="SourcePlace"/> gives, and never the comparison
/// point for caching itself: the <see cref="Refuses"/> array compares by reference, so the generator hands
/// the compiler the file and the refusals apart, each of which compares by value.
/// </summary>
internal sealed record ViewModelMade
{
    public ViewModelMade(
        string type,
        SourcePlace declared,
        (string File, string Text)? writes,
        ImmutableArray<ViewModelRefusal> refuses)
    {
        Type = type;
        Declared = declared;
        Writes = writes;
        Refuses = refuses;
    }

    /// <summary>The marked class's name.</summary>
    public string Type { get; }

    /// <summary>Where the class was declared, which a refusal about the class as a whole points at.</summary>
    public SourcePlace Declared { get; }

    /// <summary>The file to add and its text, or nothing when the class was refused.</summary>
    public (string File, string Text)? Writes { get; }

    /// <summary>The build errors to report, empty when the class was written.</summary>
    public ImmutableArray<ViewModelRefusal> Refuses { get; }

    /// <summary>
    /// The same view model turned away for the tier of the assembly it sits in. The tier is the only error
    /// reported: whatever else is wrong with a view model that does not belong in that assembly at all would
    /// send its author to fix the wrong thing.
    /// </summary>
    public ViewModelMade RefusedInASimAssembly(string tier) =>
        new(Type, Declared, null, [ViewModelRefusal.OfASimTier(Type, Declared, tier)]);
}
