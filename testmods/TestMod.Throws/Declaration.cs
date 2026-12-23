// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.Throws;

// The one module this mod brings, which cannot be made at all.
[assembly: DeclaredModules(typeof(TillThatWillNotOpen))]
