// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.RenderSmoke;

/// <summary>
/// The one thing the world of a hosted run holds: a store of one number and the command that writes it. It
/// is there so that a click on the screen's bound button has somewhere to land - the command reaches the
/// world, the tick that applies it writes the store, and the run's state hash is not what it was. Nothing
/// else moves it, so a hash that changed changed because of the click.
/// </summary>
internal sealed class CheckWorldModule : IModule
{
    /// <summary>The action the screen's bound button gives, which the host maps to the command below.</summary>
    public static NamespacedId Order => new("check:order");

    /// <summary>The command type that action submits.</summary>
    public static NamespacedId Load => new("check:load");

    /// <summary>How many crates one click orders, which is what the store ends up holding.</summary>
    public const byte CratesOrdered = 7;

    private static NamespacedId Crates => new("check:crates");

    public NamespacedId Id => new("check:world");

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
    }

    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var table = builder.AddTableStore(Crates, 1, typeof(long));
        var action = builder.AddAction(
            new ActionDeclaration<byte>(new NamespacedId("check:write-crates"), new WriteCrates(table))
            {
                Writes = [Crates],
            });
        builder.AddCommandType(Load, action, static (ref ByteReader reader) => reader.ReadByte("crates"));
    }

    private sealed class WriteCrates(TableStore store) : IAction<byte>
    {
        public ActionVerdict Validate(in SystemContext context, in byte input) => ActionVerdict.Accepted;

        public void Apply(in SystemContext context, in byte input) => store.Write<long>(0)[0] = input;
    }
}
