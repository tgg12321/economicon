// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>The build of the commit an A/B comparison measures the new code against.</summary>
/// <param name="Sha">The commit's full sha, which is what the report names: a commit-ish is not a commit.</param>
/// <param name="Econ">
/// Its <c>econ.dll</c>, for <see cref="BenchPass"/> to run. The folder it is in is the whole build: the
/// runtime configuration and the dependencies beside it are read from there.
/// </param>
/// <param name="Built">
/// Whether this call built it, rather than finding it already built. A reader of the report needs to know:
/// a run that had to build its base paid tens of seconds for it out of the time the whole comparison took.
/// </param>
public sealed record BaseBuild(string Sha, string Econ, bool Built);
