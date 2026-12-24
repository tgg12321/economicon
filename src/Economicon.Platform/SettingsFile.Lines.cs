// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Platform;

/// <summary>
/// What the settings file says when it cannot read what it found: a line per setting it left at its default
/// and one for a file it could not read at all, each through a method the build writes.
/// </summary>
public sealed partial class SettingsFile
{
    private void Say(string why)
    {
        if (_log is not null)
        {
            FileNotRead(_log, _path, why, _keptAside);
        }
    }

    private void SayTheSettingWasNotRead(string why)
    {
        if (_log is not null)
        {
            SettingNotRead(_log, why);
        }
    }

    private void SayNothingDeclaredIt(string id)
    {
        if (_log is not null)
        {
            NothingDeclaredIt(_log, id);
        }
    }

    private void SayItCouldNotBeKeptAside(string why)
    {
        if (_log is not null)
        {
            NotKeptAside(_log, _keptAside, why);
        }
    }

    [LogMessage(
        LogLevel.Warning,
        "Could not read the player settings file {Path}: {Why} Every setting stands at its default and the "
        + "file is kept at {KeptAt}.")]
    private static partial void FileNotRead(JsonLinesLogger log, string path, string why, string keptAt);

    [LogMessage(LogLevel.Warning, "Could not read a player setting: {Why} It stands at its default.")]
    private static partial void SettingNotRead(JsonLinesLogger log, string why);

    [LogMessage(
        LogLevel.Information,
        "The player settings file holds the setting {Setting}, which nothing in this run declared.")]
    private static partial void NothingDeclaredIt(JsonLinesLogger log, string setting);

    [LogMessage(LogLevel.Warning, "Could not keep the player settings file at {KeptAt}: {Why}")]
    private static partial void NotKeptAside(JsonLinesLogger log, string keptAt, string why);
}
