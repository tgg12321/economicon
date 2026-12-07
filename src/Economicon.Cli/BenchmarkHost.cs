// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Reflection;
using Economicon.Core;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ bench</c> must know about the host it measures on, read where the program starts and handed to
/// the verb (work/m1-measurement/progress.md, T7): the machine a baseline is stored under, and the assembly
/// whose code the JIT does not optimise, if there is one.
/// </summary>
/// <param name="Machine">The machine a baseline is stored and looked up under.</param>
/// <param name="AllowedProcessors">
/// The processors this run was allowed to use, for the report to print. Not part of the machine a baseline is
/// stored under, which holds how many processors a run may use and not which ones
/// (work/bench-ab/progress.md, *Decision: where the processors a run may use are said*).
/// </param>
/// <param name="UnoptimisedAssembly">
/// The assembly whose code the JIT does not optimise, or none when every assembly the measured ticks run is
/// optimised. A tick of unoptimised code is not the tick a game runs, so a run on such a host measures nothing.
/// </param>
public sealed record BenchmarkHost(Machine Machine, string AllowedProcessors, string? UnoptimisedAssembly)
{
    /// <summary>
    /// The host this process runs on: this machine, and whether <c>econ</c> or the engine was compiled with
    /// the JIT's optimizer off. It reads those two assemblies only, so a game or a mod measuring a scenario of
    /// its own gets no optimizer check on the assembly that scenario lives in and should call
    /// <see cref="UnoptimisedAmong"/> with a type of its own among the anchors.
    /// </summary>
    /// <exception cref="InvalidOperationException">A fact about the machine cannot be read here.</exception>
    public static BenchmarkHost OfThisProcess() =>
        new(
            Machine.OfThisProcess(),
            // Qualified: this record's own property has the same name as the type that reads the fact.
            Cli.AllowedProcessors.OfThisProcess(),
            UnoptimisedAmong(typeof(Program), typeof(EngineInfo)));

    /// <summary>
    /// The name of the first assembly among those defining <paramref name="anchors"/> whose code the JIT does
    /// not optimise, or none when every one of them is optimised. The compiler leaves that mark on an assembly
    /// it builds without optimization; an assembly carrying no mark counts as optimised, which is every
    /// assembly a NativeAOT publish compiles.
    /// </summary>
    public static string? UnoptimisedAmong(params ReadOnlySpan<Type> anchors)
    {
        foreach (var anchor in anchors)
        {
            // Reached through a type the assembly defines, never looked up by name, so trimming and NativeAOT
            // keep it (EngineAssembly).
            var assembly = anchor.Assembly;
            if (assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true)
            {
                return assembly.GetName().Name;
            }
        }

        return null;
    }
}
