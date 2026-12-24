// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The names the navigation actions are bound by, which is how a key a pack bound reaches a screen: a host
/// resolves the frame's bindings into action IDs and looks each one up here, so the interface knows nothing
/// about keys and a mod moving a key moves nothing else.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class NavigationActionTests
{
    private static readonly string[] TheInterfacesOwnPack = ["economicon.ui"];

    [Test]
    public void TryOf_TheIdOfEveryAction_AnswersThatActionBack()
    {
        var found = new List<NavigationAction>();
        foreach (var action in Enum.GetValues<NavigationAction>())
        {
            if (NavigationActions.TryOf(NavigationActions.IdOf(action), out var back))
            {
                found.Add(back);
            }
        }

        Assert.That(found, Is.EqualTo(Enum.GetValues<NavigationAction>()));
    }

    [Test]
    public void IdOf_EveryAction_IsNamedInTheInterfacesOwnPack()
    {
        var packs = Enum.GetValues<NavigationAction>()
            .Select(action => NavigationActions.IdOf(action).Pack)
            .Distinct(StringComparer.Ordinal);

        Assert.That(packs, Is.EqualTo(TheInterfacesOwnPack));
    }

    [Test]
    public void TryOf_AnActionTheInterfaceDoesNotNavigateBy_AnswersNo()
    {
        var known = NavigationActions.TryOf(new NamespacedId("somegame:build-a-road"), out var action);

        Assert.Multiple(() =>
        {
            Assert.That(known, Is.False);
            Assert.That(action, Is.EqualTo(default(NavigationAction)));
        });
    }

    /// <summary>
    /// A host looks an ID up per key event of a frame, so the lookup must not touch the heap: that is why
    /// the IDs are compared by name rather than kept in a table of their own.
    /// </summary>
    [Test]
    public void TryOf_LookedUpOverAndOverAsAFramesKeysAre_AllocatesNothing()
    {
        var bound = NavigationActions.IdOf(NavigationAction.MoveDownAPage);
        var theGames = new NamespacedId("somegame:build-a-road");

        var told = false;

        var allocated = Allocation.Measure(
            16,
            1_024,
            lookup => told = NavigationActions.TryOf(bound, out var action)
                && action == NavigationAction.MoveDownAPage
                && !NavigationActions.TryOf(theGames, out _));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(told, Is.True, "the lookups really answered rather than being optimized away");
        });
    }

    [Test]
    public void IdOf_AValueNoActionStandsFor_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NavigationActions.IdOf((NavigationAction)99));
    }
}
