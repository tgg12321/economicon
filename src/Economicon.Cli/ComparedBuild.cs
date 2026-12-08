// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>Which of the two builds an A/B comparison measures.</summary>
public enum ComparedBuild
{
    /// <summary>The build <c>--against</c> names, which the new code is judged against.</summary>
    Base,

    /// <summary>The build being judged: the code of the working tree econ was built from.</summary>
    Head,
}
