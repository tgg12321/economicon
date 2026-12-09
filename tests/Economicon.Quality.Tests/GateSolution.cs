// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// The solution the gate was told to check, where it was told one. CI names it on a system whose gate leaves
/// some test projects out (work/m4-gpu-spike, question 3), and a gate a test starts on a copy of the repo
/// then checks the copy's file of the same name, so it leaves out the same projects and no others.
/// </summary>
internal static class GateSolution
{
    /// <summary>Holds the solution's path from the repo's root; unset or empty where the gate chooses.</summary>
    public const string Variable = "ECONOMICON_GATE_SOLUTION";

    /// <summary>
    /// The arguments that run the fast gate of the repo at <paramref name="root"/> with pwsh, started in that
    /// folder.
    /// </summary>
    public static string[] CheckArguments(string root, string? solution)
    {
        // The solution stays a path from the folder the gate runs in. On macOS the temp folder is reached
        // through a link, and a solution named by a path through the link builds the copy under another
        // name than the one the gate finds it by: project references then go missing from a test project's
        // deps.json (CI run 48310158523).
        string[] gate = ["-NoProfile", "-File", Path.Combine(root, "scripts/check.ps1")];
        return string.IsNullOrEmpty(solution) ? gate : [.. gate, "-Solution", solution];
    }
}
