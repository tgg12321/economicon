// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>The ways a rule that parses can still be wrong.</summary>
public enum RuleTypeErrorKind
{
    /// <summary>An operator with two operands of different types, as in <c>1.5 * 2</c>.</summary>
    MixedOperands,

    /// <summary>An operator on a type it does not take, as in <c>true + true</c> or <c>not 1</c>.</summary>
    OperatorNotForType,

    /// <summary>A function given more or fewer arguments than it takes.</summary>
    WrongArgumentCount,

    /// <summary>A function given an argument of a type it does not take, as in <c>sqrt(4)</c>.</summary>
    WrongArgumentType,

    /// <summary>A call to a function that is not one of the rules' functions.</summary>
    UnknownFunction,

    /// <summary>A name no module registered, as a reference or as a modifier's or an effect's target.</summary>
    UnknownName,

    /// <summary>A reference to a registered value that rules may not read.</summary>
    NotReadable,

    /// <summary>A condition, or a modifier's or an effect's <c>when</c>, that is not a <c>bool</c>.</summary>
    ConditionNotBool,

    /// <summary>A formula, or a modifier's or an effect's value, whose type is not its target's.</summary>
    WrongResultType,

    /// <summary>An effect on a registered value that effects may not change.</summary>
    NotWritable,

    /// <summary>
    /// A modifier kind its target does not accept, or an effect that adds to a <c>bool</c>.
    /// </summary>
    KindNotAccepted,

    /// <summary>
    /// A number with a fraction that no <c>Fixed64</c> holds, or that has more digits than the engine reads
    /// exactly. A whole number out of range is caught earlier, by the parser.
    /// </summary>
    NumberOutOfRange,

    /// <summary>
    /// A <c>self.</c> name that is not a field of the def carrying the rule, or a field of a kind no rule can
    /// read: text, a reference to another def, a list or a nested record.
    /// </summary>
    FieldNotAValue,
}
