// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// One pass of <c>econ scenes</c>: the scenes of one suite that are measured together, in one
/// <c>econ bench</c> of their own, and whatever that pass needs on the command line beyond their names.
/// </summary>
/// <remarks>
/// The command runs passes of scenes rather than one scene at a time because a scene whose cost is read
/// against another scene's needs that scene measured before it in the same pass: the developer tools open
/// over the drawn table may add only so much to the same table with them closed, and the limit says nothing
/// at all otherwise (<see cref="AddedCost"/>, <see cref="ScenarioJudgement"/>). Scenes that need different
/// words from <c>econ bench</c> are passes of their own, because those words belong to the whole pass.
/// </remarks>
/// <param name="Suite">The suite that declares the scenes, as <c>econ bench</c>'s own first word.</param>
/// <param name="Scenes">
/// The scenes, by the <c>pack:name</c> each is reported under, in the order the suite declares them: that is
/// the order a pass measures them in, whatever order <c>--only</c> names them in
/// (<see cref="BenchCommand"/>).
/// </param>
internal sealed record SpeedScenePass(string Suite, ImmutableArray<string> Scenes)
{
    /// <summary>
    /// What this pass needs on the command line beyond the suite and the scene names, which is nothing for
    /// most passes.
    /// </summary>
    public ImmutableArray<string> AlsoAsks { get; init; } = [];

    /// <summary>
    /// The words <c>econ bench</c> is asked for this pass: the suite, a JSON report, whatever else the pass
    /// needs, and each of its scenes. The report is always asked for as JSON, because the run reads what the
    /// pass measured out of it; whatever the run was itself asked for goes after these.
    /// </summary>
    public ImmutableArray<string> BenchArguments()
    {
        var arguments = ImmutableArray.CreateBuilder<string>(3 + AlsoAsks.Length + (2 * Scenes.Length));
        arguments.Add("bench");
        arguments.Add(Suite);
        arguments.Add("--json");
        arguments.AddRange(AlsoAsks);
        foreach (var scene in Scenes)
        {
            arguments.Add("--only");
            arguments.Add(scene);
        }

        return arguments.ToImmutable();
    }
}
