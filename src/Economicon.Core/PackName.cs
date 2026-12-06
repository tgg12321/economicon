// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>The form every name a pack brings has: <c>pack:name</c>, one colon with something on each side.</summary>
internal static class PackName
{
    public static bool IsPackName(string name) =>
        name.AsSpan().Count(':') == 1 && name[0] != ':' && name[^1] != ':';
}
