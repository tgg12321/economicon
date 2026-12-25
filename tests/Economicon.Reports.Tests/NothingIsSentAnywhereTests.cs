// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// A report goes nowhere: it is written on this disk and sending one is the player's own act and a later goal
/// (goal.md, "Private by default" and "Decisions already made"). What proves it is the assembly itself rather
/// than a reading of the code - every type and every assembly the crash report code reaches is written in its
/// metadata, so a call added later through any library at all is caught here.
/// </summary>
public class NothingIsSentAnywhereTests
{
    /// <summary>
    /// Everything the runtime offers for reaching another machine lives under these, whichever library puts
    /// it there: sockets, HTTP, mail, web requests and the rest of <c>System.Net</c>, and the engine's own
    /// listener for the control API.
    /// </summary>
    private static readonly string[] NothingHereMayReach = ["System.Net", "Economicon.Net"];

    [Test]
    public void TheCrashReportCode_ReachesNoTypeThatCanSendAnything()
    {
        var reached = WhatTheCrashReportCodeReaches(out _);

        Assert.Multiple(() =>
        {
            Assert.That(
                reached,
                Does.Contain("System.IO.FileStream"),
                "the reading of the assembly sees what it reaches, so finding nothing means nothing is there");
            Assert.That(reached.Where(ReachesAnotherMachine), Is.Empty);
        });
    }

    [Test]
    public void TheCrashReportCode_IsBuiltAgainstNoAssemblyThatCanSendAnything()
    {
        _ = WhatTheCrashReportCodeReaches(out var assemblies);

        Assert.Multiple(() =>
        {
            Assert.That(assemblies, Does.Contain("System.Runtime"), "the assemblies really were read");
            Assert.That(assemblies.Where(ReachesAnotherMachine), Is.Empty);
        });
    }

    private static bool ReachesAnotherMachine(string name) =>
        Array.Exists(
            NothingHereMayReach,
            banned => name.Equals(banned, StringComparison.Ordinal)
                || name.StartsWith(banned + ".", StringComparison.Ordinal));

    /// <summary>
    /// Every type the crash report assembly names, as <c>namespace.name</c>, and every assembly it is built
    /// against. A type its own code defines is not among them: what is referenced is what it reaches.
    /// </summary>
    private static List<string> WhatTheCrashReportCodeReaches(out List<string> assemblies)
    {
        // Beside the test program, not Assembly.Location: a single-file build answers nothing for that, and
        // the analyzer is right to say so.
        var built = Path.Combine(
            AppContext.BaseDirectory, typeof(CrashGuard).Assembly.GetName().Name + ".dll");
        using var file = File.OpenRead(built);
        using var portable = new PEReader(file);
        var metadata = portable.GetMetadataReader();
        assemblies =
        [
            .. metadata.AssemblyReferences.Select(
                handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name)),
        ];
        return
        [
            .. metadata.TypeReferences
                .Select(metadata.GetTypeReference)
                .Select(reference => NameOf(metadata, reference)),
        ];
    }

    // A nested type carries no namespace of its own: the type it is nested in holds it, and that type is
    // referenced here too, so the namespace is never missed.
    private static string NameOf(MetadataReader metadata, TypeReference reference) =>
        reference.Namespace.IsNil
            ? metadata.GetString(reference.Name)
            : metadata.GetString(reference.Namespace) + "." + metadata.GetString(reference.Name);
}
