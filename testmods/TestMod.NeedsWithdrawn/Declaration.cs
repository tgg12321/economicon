// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using TestMod.NeedsWithdrawn;

// The one module this mod brings, which needs a member its pack's library may not have.
[assembly: DeclaredModules(typeof(CounterOnAWithdrawnMember))]
