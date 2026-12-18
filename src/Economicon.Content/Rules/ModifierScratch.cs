// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The working space one thread needs to combine the modifiers of one value: made once by the system that
/// combines them and reused every tick, so no tick allocates. It may not be shared between threads.
/// </summary>
public sealed class ModifierScratch
{
    /// <summary>Makes the space the modifiers of one value need, once, outside the tick.</summary>
    /// <param name="modifiers">The modifiers this space is for; combining any others with it is refused.</param>
    public ModifierScratch(ValueModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        Modifiers = modifiers;

        // One rule is evaluated at a time, so the longest of them says how much room they all need.
        var longest = 0;
        foreach (var modifier in modifiers.InOrder)
        {
            var needed = modifier.Modifier.Value.ScratchLength;
            longest = needed > longest ? needed : longest;
        }

        Rule = new long[longest];
        Amounts = new long[CompiledRule.RowsPerBatch];
        RuleFailures = new int[CompiledRule.RowsPerBatch];
    }

    internal ValueModifiers Modifiers { get; }

    /// <summary>Where a modifier's value rule evaluates.</summary>
    internal long[] Rule { get; }

    /// <summary>The amount one modifier gives each row of a batch.</summary>
    internal long[] Amounts { get; }

    /// <summary>The failure of that modifier's rule on each row of a batch.</summary>
    internal int[] RuleFailures { get; }
}
