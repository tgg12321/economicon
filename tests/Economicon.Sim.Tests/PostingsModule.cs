// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// A module with one ledger, an action that posts to it and a command type that runs the action: the smallest
/// pack a command can change the world through. It registers them through the calls a mod uses.
/// </summary>
internal sealed class PostingsModule(
    Func<TableStore, WorldAction<Posting>, SystemDeclaration[]>? systems = null) : IModule
{
    internal const string Ledger = "a:ledger";

    /// <summary>The ID of the module itself, which the systems it declares are listed under.</summary>
    internal const string Module = "a:postings";

    /// <summary>The ID of the posting action, and of the command type that runs it.</summary>
    internal const string Post = "a:post";

    /// <summary>
    /// The ID of the action that posts only to a row nothing has posted to yet, and of its command type: the
    /// validation that reads what the tick's earlier commands left.
    /// </summary>
    internal const string PostToAnEmptyRow = "a:post-to-an-empty-row";

    /// <summary>
    /// The ID of the action that posts to an account named in the payload, and of its command type: the
    /// payload whose wire form carries an ID the format holds the ID rule over.
    /// </summary>
    internal const string PostToAnAccount = "a:post-to-an-account";

    /// <summary>The one account the module keeps, which a named posting names.</summary>
    internal const string Account = "a:main";

    internal const int Rows = 4;

    /// <summary>The one column the ledger has.</summary>
    internal const int Column = 0;

    public NamespacedId Id => new(Module);

    public ModuleVersion Version => new(1, 0, 0);

    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>The ledger made for the world built last.</summary>
    internal TableStore? Made { get; private set; }

    /// <summary>The posting action made for the world built last, for a test that runs it itself.</summary>
    internal WorldAction<Posting>? Action { get; private set; }

    /// <summary>The rows of the ledger made for the world built last.</summary>
    internal long[] Values => Made!.Read<long>(Column).ToArray();

    public void Register(ModuleBuilder builder)
    {
        var ledger = builder.AddTableStore(new NamespacedId(Ledger), Rows, typeof(long));
        Made = ledger;

        var post = builder.AddAction(
            new ActionDeclaration<Posting>(new NamespacedId(Post), new PostingAction(ledger))
            {
                Writes = [new NamespacedId(Ledger)],
            });
        Action = post;
        builder.AddCommandType(new NamespacedId(Post), post, Posting.Read);

        var postToAnEmptyRow = builder.AddAction(
            new ActionDeclaration<Posting>(
                new NamespacedId(PostToAnEmptyRow), new EmptyRowPostingAction(ledger))
            {
                Writes = [new NamespacedId(Ledger)],
            });
        builder.AddCommandType(new NamespacedId(PostToAnEmptyRow), postToAnEmptyRow, Posting.Read);

        var postToAnAccount = builder.AddAction(
            new ActionDeclaration<NamedPosting>(
                new NamespacedId(PostToAnAccount), new NamedPostingAction(ledger))
            {
                Writes = [new NamespacedId(Ledger)],
            });
        builder.AddCommandType(new NamespacedId(PostToAnAccount), postToAnAccount, NamedPosting.Read);

        foreach (var system in systems?.Invoke(ledger, post) ?? [])
        {
            builder.AddSystem(system);
        }
    }
}
