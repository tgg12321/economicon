// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace Economicon.Cli;

/// <summary>
/// How econ starts another econ of this same build: the program this process was started as, and whatever
/// has to come before the verb on that program's command line. A child that measures is started exactly as
/// the run that started it was, because the two ways differ in what they measure - the launcher built beside
/// the assembly and <c>dotnet econ.dll</c> read 10 to 15 % apart on most tick loads, and every stored
/// baseline of this machine was recorded through the launcher (benchmarks/README.md).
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
    /// <c>dotnet</c> at: a single-file or ahead-of-time published econ has none. Read before anything is
    /// measured, so no pass is spent finding out.
    /// </summary>
    public static EconLaunch? OfThisBuild() =>
        Of(Environment.ProcessPath, Assembly.GetEntryAssembly()?.GetName().Name, AppContext.BaseDirectory);

    /// <summary>
    /// The launch of a process started as <paramref name="processPath"/> whose entry assembly is called
    /// <paramref name="assemblyName"/> and was built in <paramref name="besideTheBuild"/>, or none when that
    /// build cannot be started again. The three are read off this process by <see cref="OfThisBuild"/>, so
    /// what each of them makes of a launch can be read without publishing a build of every shape.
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
