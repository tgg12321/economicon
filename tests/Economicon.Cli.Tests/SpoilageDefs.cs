// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli.Tests;

/// <summary>
/// The one line registering <see cref="SpoilageDef"/> owes the compiler, so its metadata is written out and
/// nothing is collected by reflection at run time.
/// </summary>
[JsonSerializable(typeof(SpoilageDef))]
internal sealed partial class SpoilageDefs : JsonSerializerContext;
