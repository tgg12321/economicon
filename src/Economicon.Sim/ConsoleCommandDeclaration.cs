// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A console command as its module declares it: a question a host, a console or a tool may ask the world by
/// name, which the module answers in its own words (design section 4.6).
/// </summary>
public sealed class ConsoleCommandDeclaration
{
    /// <summary>Declares one console command of a module.</summary>
    /// <param name="id">The command's stable identity, <c>pack:name</c>.</param>
    /// <param name="means">What asking for it does, in one line, as whoever lists the commands prints it.</param>
    /// <param name="answer">What answers one asking of it.</param>
    public ConsoleCommandDeclaration(NamespacedId id, string means, ConsoleCommandAnswer answer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(means);
        ArgumentNullException.ThrowIfNull(answer);
        Id = id;
        Means = means;
        Answer = answer;
    }

    /// <summary>The command's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>What asking for it does, in one line.</summary>
    public string Means { get; }

    /// <summary>What answers one asking of it.</summary>
    public ConsoleCommandAnswer Answer { get; }
}
