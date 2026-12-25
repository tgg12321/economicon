// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// What a release build of a game has of the development tools: nothing. A development build is one whose own
/// program composes the tools (work/m5-devtools-console/progress.md, T6, the decision record), so a program
/// that does not neither loads their assembly nor has their key, and this is the proof of it: these tests live
/// beside the host, which never references the tools, and run over the packs the engine ships.
/// </summary>
public class ReleaseBuildWithoutTheToolsTests
{
    /// <summary>
    /// The assembly the tools live in, named rather than referenced: naming the type would load it and this
    /// whole test project is the release build it stands for.
    /// </summary>
    private const string TheToolsAssembly = "Economicon.DevTools";

    /// <summary>
    /// What the tools' own pack binds the key that opens them to. Written out here for the same reason: a
    /// release build knows the ID only as text, and that is exactly what nothing registers.
    /// </summary>
    private static readonly NamespacedId OpeningTheTools = new("economicon.devtools:open-the-tools");

    [Test]
    public void Load_ThePacksAReleaseBuildShips_BindsNoKeyToOpeningTheTools()
    {
        var bindings = new InputBindings();

        using var packs = Loaded(bindings);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.ActionCount, Is.GreaterThan(0), "the engine's own interface keys did load");
            Assert.That(
                bindings.TryKey(OpeningTheTools, out _),
                Is.False,
                "no pack the engine ships beside a release build binds the tools' key");
            Assert.That(
                bindings.Action(OpeningTheTools).IsHeld,
                Is.False,
                "and the action itself is one no binding of the set names");
        });
    }

    [Test]
    public void Load_ThePacksAReleaseBuildShips_LoadsNoToolsAssembly()
    {
        var bindings = new InputBindings();

        using var packs = Loaded(bindings);

        Assert.That(
            LoadedAssemblyNames(),
            Has.None.EqualTo(TheToolsAssembly),
            "nothing of the engine references the tools, so a program that does not compose them never loads them");
    }

    /// <summary>
    /// The engine's own interface pack and the pack a game's own bindings stand in as, loaded through the two
    /// public calls a game's content goes down. The tools' pack is not among them: a release build's program
    /// never puts it in its load order.
    /// </summary>
    private static PackSet Loaded(InputBindings bindings)
    {
        var packs = PackSet.Open(
            [
                Path.Combine(AppContext.BaseDirectory, "packs", "economicon.ui"),
                Path.Combine(AppContext.BaseDirectory, "bindings"),
            ]);
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(new TheBindingDefType()), new RuleValueCatalogue([]), bindings.Load);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return packs;
    }

    // Every assembly this process holds, by name rather than by file, because the file an assembly came from
    // is not readable in a single-file build.
    private static string[] LoadedAssemblyNames() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Select(each => each.GetName().Name!)];

    private sealed class TheBindingDefType : IModule
    {
        public NamespacedId Id => new("test:the-binding-def-type");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<InputBindingDef>(InputBindings.DefType, BindingMetadata.Default);

        public void Register(ModuleBuilder builder)
        {
        }
    }
}
