// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Reflection;
using Economicon.Content;

namespace Economicon.Mods;

/// <summary>
/// The screens a run's packs bring: the step between loading the packs' code (<see cref="LoadedCode"/>) and
/// a game registering the view models its layout files bind to. It is the presentation half of
/// <see cref="PackModules"/>, and comes back in the same resolved load order, so the same packs give the same
/// screens in the same order on every machine. A load with a fault brings none at all: half a mod's interface
/// never reaches a window.
/// </summary>
public sealed class PackScreens
{
    private PackScreens(ImmutableArray<IPackScreens> screens, ImmutableArray<ContentError> errors)
    {
        Screens = screens;
        Errors = errors;
    }

    /// <summary>
    /// Every screens type the packs bring, by pack in load order and within a pack in the order its
    /// assemblies and their declarations list them. Empty when <see cref="Errors"/> is not, and empty for a
    /// headless run, which loads no presentation assembly to read a declaration from.
    /// </summary>
    public ImmutableArray<IPackScreens> Screens { get; }

    /// <summary>
    /// Every fault: the load's own when it had any, and otherwise what the declarations and the identities
    /// they report turned out to be, so no fault is a follow-on of another.
    /// </summary>
    public ImmutableArray<ContentError> Errors { get; }

    /// <summary>Whether the packs' presentation code could be read and what it brings made.</summary>
    public bool Ok => Errors.IsEmpty;

    /// <summary>
    /// Reads what every presentation assembly <paramref name="code"/> loaded declares, and makes the screens
    /// it brings. This is where a pack's own presentation types are resolved, so a host that wants to show a
    /// player what its packs carry asks <see cref="LoadedCode"/> first and calls this once they have agreed.
    /// </summary>
    /// <param name="code">
    /// The code the run's packs carry, already loaded. A headless load took no presentation assembly and so
    /// brings no screens; a load that is not <see cref="LoadedCode.Ok"/> took none either.
    /// </param>
    public static PackScreens Of(LoadedCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        if (!code.Ok)
        {
            return new PackScreens([], code.Errors);
        }

        var screens = ImmutableArray.CreateBuilder<IPackScreens>();
        foreach (var loaded in code.Assemblies)
        {
            if (loaded.Runs is not PackAssemblyRuns.Presentation)
            {
                continue;
            }

            // A declaration that cannot be used says nothing about the next assembly's, so the first one
            // refuses the whole set rather than gathering faults a modder would read as separate problems.
            var declared = loaded.Code.DeclaredScreens(loaded.Assembly);
            if (declared.Error is { } refused)
            {
                return new PackScreens([], [refused]);
            }

            if (ScreensOf(loaded, declared, screens) is { } unmade)
            {
                return new PackScreens([], [unmade]);
            }
        }

        return new PackScreens(screens.DrainToImmutable(), []);
    }

    // Gives back the fault of the first screens that could not be made or that named themselves outside their
    // own pack: a run whose interface is wrong in one pack shows none of it, so nothing later is worth
    // reporting beside it.
    private static ContentError? ScreensOf(
        LoadedCode.LoadedAssembly loaded,
        PackScreensDeclaration declared,
        ImmutableArray<IPackScreens>.Builder screens)
    {
        foreach (var declaration in declared.Screens)
        {
            IPackScreens made;
            try
            {
                // The first line of a pack's own presentation code to run, and it may do anything, so it is
                // inside the boundary the loader holds for a mod: whatever it throws is one pack's fault and
                // names it. Its ID is asked here for the same reason a module's is - the manifest's word for
                // it would be a claim the code could contradict.
                made = declaration.New();
                if (!string.Equals(made.Id.Pack, loaded.Pack, StringComparison.Ordinal))
                {
                    return OutsideItsPack(loaded, declaration, made);
                }
            }
            catch (Exception threw)
            {
                return CouldNotBeMade(loaded, declaration, threw);
            }

            screens.Add(made);
        }

        return null;
    }

    private static ContentError OutsideItsPack(
        LoadedCode.LoadedAssembly loaded,
        DeclaredScreens declaration,
        IPackScreens made) =>
        new(
            ContentErrorKind.ScreensIdOutsideItsPack,
            ContentStage.Reading,
            new ContentLocation(loaded.Pack, loaded.Assembly.Path, 0, 0),
            $"the screens '{declaration.Name}' of '{loaded.Pack}' call themselves '{made.Id}', which is not "
                + $"under that pack's own ID: name them '{loaded.Pack}:something'")
        { Ids = [loaded.Pack] };

    private static ContentError CouldNotBeMade(
        LoadedCode.LoadedAssembly loaded,
        DeclaredScreens declaration,
        Exception threw)
    {
        // Activator wraps whatever the constructor threw, and the wrapper says nothing a modder can use.
        var cause = threw is TargetInvocationException { InnerException: { } inner } ? inner : threw;
        return new ContentError(
            ContentErrorKind.ScreensThrewWhenMade,
            ContentStage.Reading,
            new ContentLocation(loaded.Pack, loaded.Assembly.Path, 0, 0),
            $"making the screens '{declaration.Name}' of '{loaded.Pack}' threw: "
                + $"{cause.GetType().Name}: {cause.Message}")
        { Ids = [loaded.Pack] };
    }
}
