// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// Every method a world under <c>econ serve</c> answers. This is the list <c>econ call</c> prints when no
/// method is named and the one it checks a named method against, and <see cref="ServedWorld"/> names its
/// methods out of it (.claude/rules/visibility.md: an agent learns what it can ask without reading code).
/// </summary>
internal static class ServedMethods
{
    public static readonly ServedMethod Stop = new(
        "host:stop",
        null,
        "Ends the serve: the world answers the tick it is at, and nothing is served out of this run after that.");

    public static readonly ServedMethod StateHash = new(
        "world:state-hash",
        null,
        "Answers the hash of the world's state as it stands, so two runs of the same requests can be compared.");

    public static readonly ServedMethod Step = new(
        "world:step",
        null,
        "Runs one tick and answers the tick the world reached.");

    public static readonly ServedMethod Tick = new(
        "world:tick",
        null,
        "Answers the tick the world is sitting at, without moving it.");

    /// <summary>Every method, in the order a request name sorts in, as the host's own table is ordered.</summary>
    public static readonly IReadOnlyList<ServedMethod> All = [Stop, StateHash, Step, Tick];

    /// <summary>Every method's name, for naming them all in one line.</summary>
    public static readonly string[] Names = [.. All.Select(method => method.Name)];

    /// <summary>The method of this name, or null where no served world answers it.</summary>
    public static ServedMethod? Named(string name) =>
        All.FirstOrDefault(method => string.Equals(method.Name, name, StringComparison.Ordinal));
}
