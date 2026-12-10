// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Marks a <c>partial struct</c> the build writes the byte format of: a static <c>Write(ByteWriter, in T)</c>
/// and a static <c>Read(ref ByteReader)</c>, generated into the struct. They write and read every instance
/// field, in the order the struct declares them, through the <see cref="ByteWriter"/> and
/// <see cref="ByteReader"/> calls hand-written code uses, so a struct's writer and reader cannot drift apart.
/// A member is one of the kinds with a fixed size (the integers, <see cref="bool"/>, <see cref="Fixed64"/>,
/// <see cref="EntityId"/>) or another marked struct. The order is the format: moving, adding, removing or
/// retyping a member changes the bytes of every value of the struct already saved.
/// </summary>
/// <example>
/// <code>
/// [ByteFormat]
/// internal partial struct Order
/// {
///     public EntityId Buyer;
///     public long Quantity;
/// }
///
/// Order.Write(writer, order);
/// var read = Order.Read(ref reader);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class ByteFormatAttribute : Attribute;
