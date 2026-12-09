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
}
