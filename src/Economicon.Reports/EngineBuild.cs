// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.Json;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// Which engine a report came from: its name, the build it was compiled from, and the two versions that say
/// whether another build would have run the same simulation. Read while the process is still well and
/// carried with the run, so that a report of a run that did not end still names the build that was running
/// and not whichever build found it afterwards.
/// </summary>
internal readonly record struct EngineBuild(
    string Name, string Build, int ContractVersion, int SimulationVersion)
{
    private const string Name_ = "name";
    private const string Build_ = "build";
    private const string ContractVersion_ = "contractVersion";
    private const string SimulationVersion_ = "simulationVersion";

    /// <summary>The engine this process is running.</summary>
    internal static EngineBuild OfThisEngine() => new(
        EngineInfo.Name,
        BuildOfThisEngine(),
        EngineInfo.ContractVersion,
        EngineInfo.SimulationVersion);

    /// <summary>
    /// Writes which engine this is. The build text is whatever the build stamped on the assembly, so it goes
    /// through <paramref name="privateText"/> as every other piece of text a report holds does.
    /// </summary>
    internal void WriteTo(Utf8JsonWriter json, string name, PrivateText privateText)
    {
        json.WriteStartObject(name);
        json.WriteString(Name_, Name);
        json.WriteString(Build_, privateText.ReplacedIn(Build));
        json.WriteNumber(ContractVersion_, ContractVersion);
        json.WriteNumber(SimulationVersion_, SimulationVersion);
        json.WriteEndObject();
    }

    /// <summary>The engine <paramref name="written"/> names, or none where it names no whole one.</summary>
    internal static EngineBuild? In(JsonElement written) =>
        written.ValueKind is JsonValueKind.Object
        && ReportJson.TextIn(written, Name_) is { } name
        && ReportJson.TextIn(written, Build_) is { } build
        && ReportJson.NumberIn(written, ContractVersion_) is { } contract
        && ReportJson.NumberIn(written, SimulationVersion_) is { } simulation
            ? new EngineBuild(name, build, contract, simulation)
            : null;

    // The version stamped on the engine's own assembly. No version is set in this repo, so it reads as the
    // SDK's default followed by the commit the build came from (source link adds that), which is what a
    // report needs to be matched to a build.
    private static string BuildOfThisEngine() =>
        typeof(EngineBuild).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
        ?? "unknown";
}
