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

        // One rule is evaluated at a time, a condition before the amount it gates, so the longest of them all
        // says how much room they need.
        var longest = 0;
        foreach (var modifier in modifiers.InOrder)
        {
            longest = Longer(longest, modifier.Modifier.Value);
            if (modifier.Modifier.When is { } when)
            {
                longest = Longer(longest, when);
            }
        }

        Rule = new long[longest];
        Amounts = new long[CompiledRule.RowsPerBatch];
        RuleFailures = new int[CompiledRule.RowsPerBatch];
        Gates = new long[CompiledRule.RowsPerBatch];
        GateFailures = new int[CompiledRule.RowsPerBatch];
    }

    internal ValueModifiers Modifiers { get; }

    /// <summary>Where a modifier's value rule evaluates.</summary>
    internal long[] Rule { get; }

    /// <summary>The amount one modifier gives each row of a batch.</summary>
    internal long[] Amounts { get; }

    /// <summary>The failure of that modifier's rule on each row of a batch.</summary>
    internal int[] RuleFailures { get; }

    /// <summary>Whether one modifier's condition holds on each row of a batch: 1 where it does.</summary>
    internal long[] Gates { get; }

    /// <summary>The failure of that condition on each row of a batch.</summary>
    internal int[] GateFailures { get; }

    private static int Longer(int longest, CompiledRule rule) =>
        rule.ScratchLength > longest ? rule.ScratchLength : longest;
}
