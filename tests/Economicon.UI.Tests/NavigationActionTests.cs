// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The names the navigation actions are bound by, which is how a key a pack bound reaches a screen: a host
/// resolves the frame's bindings into action IDs and looks each one up here, so the interface knows nothing
/// about keys and a mod moving a key moves nothing else.
/// </summary>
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

    [Test]
    public void IdOf_AValueNoActionStandsFor_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NavigationActions.IdOf((NavigationAction)99));
    }
}
