// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An action and a command type are parts of a pack like any other: each has a <c>pack:name</c> of its own,
/// and two modules cannot register one under the same ID. Caught once every module has registered, so the
/// error names both modules whichever of them ran first.
/// </summary>
public class CommandRegistrationTests
{
    private const string SharedId = "a:same";

    [Test]
    public void Build_WithTwoActionsOfTheSameId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule("a:mint", builder => AddPosting(builder, "a:mint-ledger", SharedId)),
            new RegisteringModule("a:bank", builder => AddPosting(builder, "a:bank-ledger", SharedId)),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("action").And.Contain($"'{SharedId}'")
            .And.Contain("'a:bank'").And.Contain("'a:mint'"));
    }

    [Test]
    public void Build_WithTwoCommandTypesOfTheSameId_FailsNamingThatIdAndBothModules()
    {
        using var host = new WorldHost();
        var builder = host.Builder(
        [
            new RegisteringModule("a:mint", builder => AddPostingCommand(builder, "a:mint-ledger", "a:mint-post")),
            new RegisteringModule("a:bank", builder => AddPostingCommand(builder, "a:bank-ledger", "a:bank-post")),
        ]);

        var failure = Assert.Throws<WorldLoadException>(() => builder.Build());

        Assert.That(failure!.Message, Does.Contain("command type").And.Contain($"'{SharedId}'")
            .And.Contain("'a:bank'").And.Contain("'a:mint'"));
    }

    // An action and a command type of one ID is what every module writes (a:post runs a:post): the two are
    // different kinds of part and their IDs are counted apart.
    [Test]
    public void Build_WithAnActionAndACommandTypeOfTheSameId_IsBuilt()
    {
        using var host = new WorldHost();

        var world = host.Build([new PostingsModule()]);

        Assert.That(world.SystemCount, Is.EqualTo(1));
    }

    private static WorldAction<Posting> AddPosting(ModuleBuilder builder, string ledger, string action)
    {
        var store = builder.AddTableStore(new NamespacedId(ledger), PostingsModule.Rows, typeof(long));
        return builder.AddAction(
            new ActionDeclaration<Posting>(new NamespacedId(action), new PostingAction(store))
            {
                Writes = [new NamespacedId(ledger)],
            });
    }

    private static void AddPostingCommand(ModuleBuilder builder, string ledger, string action) =>
        builder.AddCommandType(new NamespacedId(SharedId), AddPosting(builder, ledger, action), Posting.TryRead);
}
