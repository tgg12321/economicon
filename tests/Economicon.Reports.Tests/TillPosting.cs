// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Reports.Tests;

/// <summary>
/// The input of the test module's one command: how much is taken at the till. Marked the way a module marks
/// its own payloads, so the build writes its writer and reader (<see cref="ByteFormatAttribute"/>).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct TillPosting(long Amount);
