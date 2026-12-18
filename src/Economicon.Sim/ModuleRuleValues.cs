// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Sim;

/// <summary>
/// The rule values of a set of modules, gathered in one pass before anything is loaded. This is the only way
/// a value a rule may name reaches a load: every host - a game, a scenario run, a content tool - builds its
/// catalogue from the modules it has, so a mod's module registers its values the way the engine's do.
/// </summary>
public static class ModuleRuleValues
{
    /// <summary>
    /// Lets each of <paramref name="modules"/> register its rule values, in the order they are given, and
    /// closes the registry over what they registered.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Two modules registered one value name, or a module registered a value no rule could use.
    /// </exception>
    public static RuleValueCatalogue Of(params ReadOnlySpan<IModule> modules)
    {
        var values = new RuleValueRegistry();
        foreach (var module in modules)
        {
            ArgumentNullException.ThrowIfNull(module, nameof(modules));
            values.Registering(module.Id);
            module.RegisterRuleValues(values);
        }

        return values.Close();
    }
}
