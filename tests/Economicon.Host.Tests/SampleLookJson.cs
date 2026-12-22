// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Economicon.Render;

namespace Economicon.Host.Tests;

/// <summary>The reader a material def is read with, generated so no reflection is needed to read one.</summary>
[JsonSerializable(typeof(MaterialDef))]
internal sealed partial class SampleLookJson : JsonSerializerContext;
