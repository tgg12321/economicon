// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// What the test module's sim event carries: the cart that was loaded and the tons it took. An event payload
/// holds no reference into a world, and an entity ID is how it names one of its things (design section 4.3).
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct CartLoaded(EntityId Cart, long Tons);
