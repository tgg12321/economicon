// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a build with <c>EconomiconZones</c> switched off carries. Zones are the fine-grained half of
/// profiling and are compiled out of a shipped game, which then shows system timing alone (docs/design,
/// section 9): the frame path opens none, and the names it would have opened them under are not in the
/// assembly at all, so nothing a player's build holds names a stage of a frame.
/// </summary>
/// <remarks>
/// The test builds each assembly that opens zones itself, because the names are that assembly's own. A build
/// of its own is given an artifacts path outside the checkout's, so it never writes into src/ beside the
/// gate's build.
/// </remarks>
[Category("Slow")]
public sealed class ZonesCompiledOutTests
{
    // An assembly and everything it references, built cold, takes about 20 s on a busy PC.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // The names the host opens its frame zones under (Economicon.Host.FrameZones), written out rather than
    // named: what is under test is whether these bytes are in the assembly at all.
    private static readonly string[] FrameZoneNames =
        ["frame:pump", "frame:views", "frame:submit", "frame:events", "frame:text"];

    // The names the report surface opens its press zones under (Economicon.Moments.ReportZones), which go out
    // of a shipped build with the host's own.
    private static readonly string[] PressZoneNames =
    [
        "report:begin",
        "report:picture",
        "report:capture",
        "report:box",
        "report:layout",
        "report:copy",
        "report:asked",
    ];

    public static IEnumerable<TestCaseData> TheAssembliesThatOpenZones()
    {
        yield return new TestCaseData("Economicon.Host", FrameZoneNames, "true", true);
        yield return new TestCaseData("Economicon.Host", FrameZoneNames, "false", false);
        yield return new TestCaseData("Economicon.Moments", PressZoneNames, "true", true);
        yield return new TestCaseData("Economicon.Moments", PressZoneNames, "false", false);
    }

    [TestCaseSource(nameof(TheAssembliesThatOpenZones))]
    public async Task Build_OfAnAssemblyThatOpensZones_HoldsItsZoneNamesOnlyWhereZonesAreCompiledIn(
        string assemblyName, string[] zoneNames, string zones, bool held)
    {
        using var scratch = ScratchFolder.Create();

        var built = await BuildAsync(scratch, assemblyName, zones);

        Assert.That(built.Errors, Is.Empty, built.Output);
        var assembly = File.ReadAllBytes(
            Path.Combine(scratch.Root, "bin", assemblyName, "debug", $"{assemblyName}.dll"));
        Assert.Multiple(() =>
        {
            foreach (var name in zoneNames)
            {
                Assert.That(
                    Holds(assembly, name),
                    Is.EqualTo(held),
                    $"the assembly built with EconomiconZones={zones} holding \"{name}\"");
            }
        });
    }

    private static Task<BuildResult> BuildAsync(ScratchFolder scratch, string assemblyName, string zones) =>
        DotnetBuild.RunAsync(
            Path.Combine(Worktree.Root, "src", assemblyName, $"{assemblyName}.csproj"),
            BuildTimeout,
            "-c",
            "Debug",
            $"-p:ArtifactsPath={scratch.Root}",
            $"-p:EconomiconZones={zones}",
            $"-p:EconomiconAnalyzersAssembly={FixtureProject.RulesAssembly}");

    // A string in an assembly is UTF-16, both as the value of a constant and in the heap a literal is read
    // from, so the name is searched for as those bytes and not as text.
    private static bool Holds(byte[] assembly, string name) =>
        assembly.AsSpan().IndexOf(Encoding.Unicode.GetBytes(name)) >= 0;
}
