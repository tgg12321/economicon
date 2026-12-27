// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Mercator.Content;
using Mercator.Core;

namespace Mercator.Cli.Tests;

/// <summary>
/// A value whose second field is another entity, which a component may hold and a scenario's claim cannot
/// name: a claim's expected value is a number, and an entity ID is not one.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Marked(long Mark, EntityId By, ContentRef Of);
