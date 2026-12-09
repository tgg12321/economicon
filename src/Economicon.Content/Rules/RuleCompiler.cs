// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// Compiles a rule the type checker accepted to the flat form the engine evaluates. Compiling happens when
/// content loads; a compiled rule never changes afterwards.
/// </summary>
public static class RuleCompiler
{
    /// <summary>Compiles a formula or a condition.</summary>
    /// <exception cref="NotSupportedException">The rule holds a number with a fraction, which cannot be converted yet.</exception>
    public static CompiledRule Compile(CheckedRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return new RuleEmitter(rule).Emit();
    }

    /// <summary>Compiles a modifier's value and its gate.</summary>
    /// <exception cref="NotSupportedException">A rule in it holds a number with a fraction, which cannot be converted yet.</exception>
    public static CompiledModifier Compile(CheckedModifier modifier)
    {
        ArgumentNullException.ThrowIfNull(modifier);
        return new CompiledModifier(
            modifier.Target, modifier.Kind, Compile(modifier.Value), modifier.When is null ? null : Compile(modifier.When));
    }

    /// <summary>Compiles an effect's value and its gate.</summary>
    /// <exception cref="NotSupportedException">A rule in it holds a number with a fraction, which cannot be converted yet.</exception>
    public static CompiledEffect Compile(CheckedEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return new CompiledEffect(
            effect.Target, effect.Kind, Compile(effect.Value), effect.When is null ? null : Compile(effect.When));
    }
}
