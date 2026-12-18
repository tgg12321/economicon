// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One pack's contribution to a world: the engine's own parts and a mod's arrive the same way (design section
/// 4.6). A module names itself, says which modules it needs before it, and adds its parts in
/// <see cref="Register"/> by hand - nothing is found by reflection or by a generated table.
/// </summary>
public interface IModule
{
    /// <summary>The module's stable identity, <c>pack:name</c>. Two modules may not share one.</summary>
    public NamespacedId Id { get; }

    /// <summary>The module's own version.</summary>
    public ModuleVersion Version { get; }

    /// <summary>
    /// The IDs of the modules that must register before this one. Every one of them has to be among the
    /// modules the world is built from, or the world fails to load.
    /// </summary>
    public IReadOnlyList<NamespacedId> DependsOn { get; }

    /// <summary>
    /// Adds the module's parts to the world being built. Called once per world, after every module this one
    /// depends on has registered.
    /// </summary>
    public void Register(ModuleBuilder builder);

    /// <summary>
    /// Declares the def types the module brings, if it brings any. Called once over a module list before
    /// anything is loaded and before any world exists, because the def types a pack's files are read against
    /// have to be known to read them at all - which is why this is not part of <see cref="Register"/>, where
    /// a world is already being built. A module that brings no def types leaves this alone.
    /// </summary>
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
    }

    /// <summary>
    /// Declares the values the module's rules may name, if it has any. Called once over a module list before
    /// anything is loaded, beside <see cref="RegisterDefTypes"/>: a rule is checked and compiled while the
    /// content loads, so what it may read, write, add to and multiply has to be known by then. Each
    /// registration says what a rule may do with that value; a value nothing registered is a fault in the
    /// pack that names it. A module whose content has no rules leaves this alone.
    /// </summary>
    public void RegisterRuleValues(RuleValueRegistry values)
    {
    }
}
