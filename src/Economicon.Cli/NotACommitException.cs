// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// What <c>--against</c> was given is not a commit the repository knows: the caller's own mistake, which
/// <c>econ bench</c> reports as a usage error with this message and nothing else (design section 9,
/// <see cref="BenchComparison.Run"/>). Its own type rather than <see cref="ArgumentException"/>, whose
/// <see cref="Exception.Message"/> .NET ends with the name of a C# parameter the owner never typed
/// (work/bench-ab/progress.md, T17).
/// </summary>
public sealed class NotACommitException(string message) : Exception(message);
