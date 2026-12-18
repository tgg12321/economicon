// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Sim.Tests;

/// <summary>
/// The one line registering <see cref="StockingDef"/> owes the compiler, so its metadata is written out and
/// nothing is collected by reflection at run time.
/// </summary>
[JsonSerializable(typeof(StockingDef))]
internal sealed partial class StockingDefs : JsonSerializerContext;
