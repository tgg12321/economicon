// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module whose entities are carts: one component, one archetype, an action that loads the cart a command
/// names and one that replaces it, each with a command type that runs it, and the sim event the loading
/// action publishes. The smallest pack whose commands name entities of the world they change. It registers
/// everything through the calls a mod uses, and keeps what it was handed for the world built last.
/// </summary>
/// <param name="systems">The systems the test wants, given the module once it has registered its parts.</param>
internal sealed class CartsModule(Func<CartsModule, SystemDeclaration[]>? systems = null) : IModule
{
    /// <summary>The component one cart's load lives in.</summary>
    internal const string TonsId = "a:tons";

    /// <summary>The ID of the loading action, and of the command type that runs it.</summary>
    internal const string Load = "a:load-a-cart";

    /// <summary>The ID of the replacing action, and of the command type that runs it.</summary>
    internal const string Replace = "a:replace-a-cart";

    /// <summary>The ID of the sim event type the loading action publishes.</summary>
    internal const string Loaded = "a:cart-loaded";

    public NamespacedId Id { get; } = new("a:carts");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The load of one cart, in tons.</summary>
    internal Component<long> Tons { get; private set; } = null!;

    /// <summary>What a cart is made of: its load and nothing else.</summary>
    internal Archetype Cart { get; private set; } = null!;

    /// <summary>Every cart of the world.</summary>
    internal EntityQuery Carts { get; private set; } = null!;

    /// <summary>The loading action, for a system that runs it itself.</summary>
    internal WorldAction<Carting> Loading { get; private set; } = null!;

    /// <summary>The replacing action, for a system that runs it itself.</summary>
    internal WorldAction<Carting> Replacing { get; private set; } = null!;

    /// <summary>The sim event type the loading action publishes, for a system that reads it.</summary>
    internal WorldEvent<CartLoaded> LoadedCarts { get; private set; } = null!;

    public void Register(ModuleBuilder builder)
    {
        Tons = builder.AddComponent<long>(new NamespacedId(TonsId));
        Cart = builder.AddArchetype(Tons);
        Carts = builder.AddQuery(Tons);
        LoadedCarts = builder.AddEventType<CartLoaded>(new NamespacedId(Loaded));

        Loading = builder.AddAction(
            new ActionDeclaration<Carting>(new NamespacedId(Load), new LoadingAction(Tons, LoadedCarts))
            {
                Writes = [new NamespacedId(TonsId)],
            });
        builder.AddCommandType(
            new NamespacedId(Load), Loading, Carting.Read, static (in Carting input) => input.Cart);

        Replacing = builder.AddAction(
            new ActionDeclaration<Carting>(new NamespacedId(Replace), new ReplacingAction(Tons, Cart))
            {
                Writes = [new NamespacedId(TonsId)],
            });
        builder.AddCommandType(
            new NamespacedId(Replace), Replacing, Carting.Read, static (in Carting input) => input.Cart);

        foreach (var system in systems?.Invoke(this) ?? [])
        {
            builder.AddSystem(system);
        }
    }
}
