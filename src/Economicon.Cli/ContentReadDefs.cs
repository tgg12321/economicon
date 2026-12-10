// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace Economicon.Cli;

/// <summary>
/// The four def types the <c>content-read</c> scenario's pack is written in, and the one line per type their
/// author owes the compiler so nothing is collected by reflection at run time. They are in one file because
/// together they are one thing: the shape goal.md defines the scenario as - 10 fields and 2 references each,
/// and between the four of them one field of every kind the binder supports, so the measurement covers the
/// whole binder and not the handful of kinds one def type happens to use. Their names and values mean
/// nothing: a benchmark's content is synthetic (design section 12).
/// </summary>
[JsonSerializable(typeof(ContentReadThing))]
[JsonSerializable(typeof(ContentReadGroup))]
[JsonSerializable(typeof(ContentReadPart))]
[JsonSerializable(typeof(ContentReadSpan))]
public sealed partial class ContentReadDefs : JsonSerializerContext;
