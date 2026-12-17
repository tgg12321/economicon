// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.Sim;

/// <summary>
/// The def types a list of modules brings, gathered before anything is loaded: the one way a def type reaches
/// the engine, for the engine's own packs, a sample pack's and a mod's alike (design section 2, principle 3).
/// </summary>
public static class ModuleDefTypes
{
    /// <summary>
    /// Calls <see cref="IModule.RegisterDefTypes"/> on each module in turn and returns what they registered.
    /// The order is the module order, so the same list always gives the same registry. The registry takes
    /// nothing afterwards: a def type comes from a module or not at all.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Two modules registered the same def type ID, or a module registered a record no def file can bind to.
    /// </exception>
    public static DefTypeRegistry Of(params ReadOnlySpan<IModule> modules)
    {
        var defTypes = new DefTypeRegistry();
        foreach (var module in modules)
        {
            ArgumentNullException.ThrowIfNull(module, nameof(modules));
            module.RegisterDefTypes(defTypes);
        }

        defTypes.Close();
        return defTypes;
    }
}
