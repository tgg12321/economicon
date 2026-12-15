// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// Every method a world under <c>econ serve</c> answers. This is the list <c>econ call</c> prints when no
/// method is named and the one it checks a named method against, and <see cref="ServedWorld"/> names its
/// methods out of it (.claude/rules/visibility.md: an agent learns what it can ask without reading code).
/// </summary>
internal static class ServedMethods
{
    /// <summary>The tick <c>world:run-to</c> runs the world on to.</summary>
    public static readonly ServedArgument TickToRunTo = new(
        "tick",
        ServedArgumentKind.WholeNumber,
        "The tick to run the world on to, which cannot be one it has already gone by.");

    /// <summary>The grid store <c>world:field-image</c> draws a column of.</summary>
    public static readonly ServedArgument StoreToDraw = new(
        "store",
        ServedArgumentKind.Text,
        "The pack:name of the store to draw, which is a table store registered with a width and a height.");

    /// <summary>Which column of that store <c>world:field-image</c> draws.</summary>
    public static readonly ServedArgument ColumnToDraw = new(
        "column",
        ServedArgumentKind.WholeNumber,
        "Which of the store's columns to draw, numbered from 0 in the order its module registered them.");

    public static readonly ServedMethod Stop = new(
        "host:stop",
        [],
        "Ends the serve: the world answers the tick it is at, and nothing is served out of this run after that.");

    public static readonly ServedMethod FieldImage = new(
        "world:field-image",
        [StoreToDraw, ColumnToDraw],
        "Draws one column of a grid store into this run's folder as a picture and answers where that picture "
            + "is and the scale its colours stand for.");

    public static readonly ServedMethod RunTo = new(
        "world:run-to",
        [TickToRunTo],
        "Runs the world on until it is at the tick asked for and answers that tick; a tick it is already past "
            + "is refused and nothing runs.");

    public static readonly ServedMethod Snapshot = new(
        "world:snapshot",
        [],
        "Writes the world as it stands into this run's folder and answers where that file is and what it holds.");

    public static readonly ServedMethod StateHash = new(
        "world:state-hash",
        [],
        "Answers the hash of the world's state as it stands, so two runs of the same requests can be compared.");

    public static readonly ServedMethod Step = new(
        "world:step",
        [],
        "Runs one tick and answers the tick the world reached.");

    public static readonly ServedMethod Tick = new(
        "world:tick",
        [],
        "Answers the tick the world is sitting at, without moving it.");

    /// <summary>Every method, in the order a request name sorts in, as the host's own table is ordered.</summary>
    public static readonly IReadOnlyList<ServedMethod> All = [Stop, FieldImage, RunTo, Snapshot, StateHash, Step, Tick];

    /// <summary>Every method's name, for naming them all in one line.</summary>
    public static readonly string[] Names = [.. All.Select(method => method.Name)];

    /// <summary>The method of this name, or null where no served world answers it.</summary>
    public static ServedMethod? Named(string name) =>
        All.FirstOrDefault(method => string.Equals(method.Name, name, StringComparison.Ordinal));
}
