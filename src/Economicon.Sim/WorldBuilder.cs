// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// Builds a <see cref="World"/> from its modules. The modules may be handed in any order: the builder calls
/// each one's <see cref="IModule.Register"/> after the modules it depends on, and breaks a tie by module ID,
/// so the same modules always register in the same order. Anything wrong with them is a
/// <see cref="WorldLoadException"/> and no world is returned.
/// </summary>
public sealed class WorldBuilder
{
    private readonly IReadOnlyList<IModule> _modules;

    /// <summary>Declares a world's modules; nothing registers until <see cref="Build"/> is called.</summary>
    public WorldBuilder(IReadOnlyList<IModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules = modules;
    }

    /// <summary>
    /// Registers every module in dependency order and returns the world they built.
    /// </summary>
    /// <exception cref="WorldLoadException">
    /// Two modules share an ID, a module depends on one that was not handed in, the dependencies form a cycle,
    /// or a module threw while it registered. Nothing is built: the world does not exist to be half-loaded.
    /// </exception>
    public World Build()
    {
        var ordered = ModuleOrder.Of(_modules);
        foreach (var module in ordered)
        {
            var builder = new ModuleBuilder(module.Id);

            // The load boundary for a mod's code: whatever a module throws, the host is told which module it
            // was (the moddability rule: a bad mod fails loudly at load, naming its pack).
            try
            {
                module.Register(builder);
            }
            catch (Exception cause)
            {
                throw new WorldLoadException(
                    $"Module '{module.Id}' failed while it registered: {cause.Message}", cause);
            }
        }

        return new World();
    }
}
