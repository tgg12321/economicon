// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>What a fenced block of the guide is, which is what the guide test does with it.</summary>
internal enum GuideDirective
{
    /// <summary>The whole of a file, written at the path the block names.</summary>
    File,

    /// <summary>
    /// Lines added to or taken from a file, marked as a diff is: a leading space is a line the file already
    /// holds, a plus a line to add and a minus a line to take away.
    /// </summary>
    Change,

    /// <summary>The file at the path the block names reads exactly this, and nothing is written.</summary>
    Matches,

    /// <summary>Commands the reader runs, one per line, in the folder the guide has reached.</summary>
    Run,

    /// <summary>What the commands of the block before printed.</summary>
    Prints,

    /// <summary>An illustration: the guide test reads it and does nothing with it.</summary>
    Aside,
}
