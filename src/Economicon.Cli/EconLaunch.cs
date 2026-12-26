// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace Economicon.Cli;

/// <summary>
/// How econ starts another econ of this same build: the program this process was started as, and whatever
/// has to come before the verb on that program's command line. A child started the other way measures other
/// numbers than its parent would - the launcher built beside the assembly and <c>dotnet econ.dll</c> differ
/// by 10 to 15 % on most tick loads of the engine suite, and every stored baseline of this machine was
/// recorded through the launcher (benchmarks/README.md) - so a child that measures a scenario is started
/// exactly as the run that started it was (work/speed-test-isolation/progress.md, T1).
/// </summary>
/// <param name="Program">This build's own launcher, or the <c>dotnet</c> that is running its assembly.</param>
/// <param name="Before">
/// What comes before the verb: the assembly, where the program is a <c>dotnet</c>, and nothing where the
/// program is the launcher.
/// </param>
internal sealed record EconLaunch(string Program, IReadOnlyList<string> Before)
{
    /// <summary>
    /// How this process was started, or none when there is no assembly beside this build to point a
    /// <c>dotnet</c> at: a single-file or ahead-of-time published econ has none, and such a build measures
    /// its scenarios in the process it was started in instead (goal.md, <c>Done when</c>, item 2). None, too,
    /// when the parent that started this process asked for the whole suite in one process
    /// (<see cref="BenchInOneProcess"/>), which is what a comparison's passes are asked for. Read
    /// before anything is measured, so no scenario is measured twice to find out.
    /// </summary>
    public static EconLaunch? OfThisBuild() =>
        BenchInOneProcess.Asked()
            ? null
            : Of(Environment.ProcessPath, Assembly.GetEntryAssembly()?.GetName().Name, AppContext.BaseDirectory);

    /// <summary>
    /// The launch of a process started as <paramref name="processPath"/> whose entry assembly is called
    /// <paramref name="assemblyName"/> and was built in <paramref name="besideTheBuild"/>, or none when that
    /// build cannot be started again. The three are read off this process by
    /// <see cref="OfThisBuild"/> and handed in here, so what each of them makes of a launch is testable
    /// without publishing a build of every shape.
    /// </summary>
    internal static EconLaunch? Of(string? processPath, string? assemblyName, string besideTheBuild)
    {
        if (string.IsNullOrEmpty(processPath) || string.IsNullOrEmpty(assemblyName))
        {
            return null;
        }

        // Not Assembly.Location, which is empty in a single-file app (IL3000): the entry assembly's own name
        // beside this build is the one answer that is right however econ was started.
        var assembly = Path.Combine(besideTheBuild, assemblyName + ".dll");
        if (!File.Exists(assembly))
        {
            return null;
        }

        // The launcher built beside the assembly is named after it, so a process path of any other name is
        // the dotnet the assembly was handed to, and a child has to be handed to it the same way. Matched
        // without case because that is how Windows names the file it started.
        return Path.GetFileNameWithoutExtension(processPath)
                .Equals(assemblyName, StringComparison.OrdinalIgnoreCase)
            ? new EconLaunch(processPath, [])
            : new EconLaunch(processPath, [assembly]);
    }

    /// <summary>This build started again, with <paramref name="arguments"/> after whatever its launch needs.</summary>
    public ChildProcess Starting(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        return new ChildProcess(Program, [.. Before, .. arguments]);
    }
}
