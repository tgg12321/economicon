// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The names the editing actions are bound by, read exactly as the navigation ones are: a host resolves the
/// frame's bindings into action IDs and looks each one up here, so the field knows nothing about keys.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class EditActionTests
{
    private static readonly string[] TheInterfacesOwnPack = ["economicon.ui"];

    [Test]
    public void TryOf_TheIdOfEveryAction_AnswersThatActionBack()
    {
        var found = new List<EditAction>();
        foreach (var action in Enum.GetValues<EditAction>())
        {
            if (EditActions.TryOf(EditActions.IdOf(action), out var back))
            {
                found.Add(back);
            }
        }

        Assert.That(found, Is.EqualTo(Enum.GetValues<EditAction>()));
    }

    [Test]
    public void IdOf_EveryAction_IsNamedInTheInterfacesOwnPack()
    {
        var packs = Enum.GetValues<EditAction>()
            .Select(action => EditActions.IdOf(action).Pack)
            .Distinct(StringComparer.Ordinal);

        Assert.That(packs, Is.EqualTo(TheInterfacesOwnPack));
    }

    // The two sets are bound side by side in one pack, so a name in both would make a binding ambiguous.
    [Test]
    public void IdOf_AnEditingAction_IsNeverTheIdOfANavigationAction()
    {
        var navigation = Enum.GetValues<NavigationAction>().Select(NavigationActions.IdOf).ToList();

        var editing = Enum.GetValues<EditAction>().Select(EditActions.IdOf);

        Assert.That(editing.Intersect(navigation), Is.Empty);
    }

    [Test]
    public void TryOf_AnActionTheInterfaceDoesNotEditBy_AnswersNo()
    {
        var known = EditActions.TryOf(new NamespacedId("somegame:build-a-road"), out var action);

        Assert.Multiple(() =>
        {
            Assert.That(known, Is.False);
            Assert.That(action, Is.EqualTo(default(EditAction)));
        });
    }

    // A navigation ID is not an editing one either, and a host asks both of every key event it resolves.
    [Test]
    public void TryOf_TheIdOfANavigationAction_AnswersNo()
    {
        Assert.That(EditActions.TryOf(NavigationActions.IdOf(NavigationAction.MoveLeft), out _), Is.False);
    }

    /// <summary>
    /// A host looks an ID up per key event of a frame, so the lookup must not touch the heap.
    /// </summary>
    [Test]
    public void TryOf_LookedUpOverAndOverAsAFramesKeysAre_AllocatesNothing()
    {
        var bound = EditActions.IdOf(EditAction.Paste);
        var theGames = new NamespacedId("somegame:build-a-road");

        var told = false;

        var allocated = Allocation.Measure(
            16,
            1_024,
            lookup => told = EditActions.TryOf(bound, out var action)
                && action == EditAction.Paste
                && !EditActions.TryOf(theGames, out _));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(told, Is.True, "the lookups really answered rather than being optimized away");
        });
    }

    [Test]
    public void IdOf_AValueNoActionStandsFor_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => EditActions.IdOf((EditAction)99));
    }
}
