// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Content;

/// <summary>
/// What a module registers its rule values into, while the modules of a world or of a tool register and
/// before any content is loaded. The pass that made it closes it and hands on the
/// <see cref="RuleValueCatalogue"/> every rule of the load is then checked against.
/// </summary>
public sealed class RuleValueRegistry
{
    private readonly List<RuleValue> _inOrder = [];

    // The module each name came from. The catalogue refuses a name given twice as well, but it knows only
    // the name; a clash between two modules is worth saying which two they were.
    private readonly Dictionary<string, NamespacedId> _registeredBy = new(StringComparer.Ordinal);

    private NamespacedId _registering;

    private bool _closed;

    internal RuleValueRegistry()
    {
    }

    /// <summary>
    /// Registers <paramref name="value"/> under its name, with what it says a rule may do with it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The modules have finished registering.</exception>
    /// <exception cref="ArgumentException">Another module has registered that name.</exception>
    public void Add(RuleValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (_closed)
        {
            throw new InvalidOperationException(
                $"The rule values are registered while the modules register, and that pass is over, so "
                + $"'{value.Name}' can no longer be added.");
        }

        if (_registeredBy.TryGetValue(value.Name, out var first))
        {
            throw new ArgumentException(
                $"The rule value '{value.Name}' is already registered, by module '{first}', so module "
                + $"'{_registering}' cannot register it as well.",
                nameof(value));
        }

        _registeredBy.Add(value.Name, _registering);
        _inOrder.Add(value);
    }

    /// <summary>Says whose registrations follow, so a clash can name both modules.</summary>
    internal void Registering(NamespacedId module) => _registering = module;

    /// <summary>
    /// The catalogue of everything registered, in the order the modules registered it, after which the
    /// registry takes nothing more.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A module registered a name no rule could write, or a <c>bool</c> that accepts add or multiply.
    /// </exception>
    internal RuleValueCatalogue Close()
    {
        _closed = true;
        return new RuleValueCatalogue(_inOrder);
    }
}
