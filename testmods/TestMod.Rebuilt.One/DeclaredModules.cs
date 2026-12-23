// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.Rebuilt;

// The one module this mod brings, which both of its builds declare under the same ID and version.
[assembly: DeclaredModules(typeof(WidgetCount))]
