// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Economicon.Core.Tests;

/// <summary>Types of each kind and visibility, and members showing each part of a signature.</summary>
public static class ApiFixtures
{
    public interface IPriced<out TUnit>
    {
        public TUnit Unit { get; }
    }

    /// <summary>Members showing each part of a type name, and a header with more than one of everything.</summary>
    public interface ILedger<TKey, TEntry> : IEquatable<TKey>, IPriced<TKey>
        where TEntry : class, IPriced<int>, IEquatable<TEntry>
    {
        public int this[int row, int column] { get; }

        public string? Note { get; }

        public int[,]? Grid(string?[] names);

        public IReadOnlyDictionary<string, string?>? Index();

        public bool TryFind(int? id, out string? name);

        public unsafe int?* Skip(int?* cursor);

        [return: NotNullIfNotNull(nameof(name))]
        public string? Trim(string? name);

        public static abstract int Tare();

        public event EventHandler<EntryEventArgs<string?>>? Posted;
    }

    public sealed class EntryEventArgs<TEntry> : EventArgs;

    /// <summary>One method per constraint, each on a type parameter that no signature uses.</summary>
    public interface IConstrained
    {
        public void Unconstrained<TUnit>();

        public void Struct<TUnit>()
            where TUnit : struct;

        public void Unmanaged<TUnit>()
            where TUnit : unmanaged;

        public void NotNull<TUnit>()
            where TUnit : notnull;

        public void Reference<TUnit>()
            where TUnit : class;

        public void NullableReference<TUnit>()
            where TUnit : class?;

        public void NotNullPriced<TUnit>()
            where TUnit : notnull, IPriced<int>;
    }

    /// <summary>
    /// Types with a constraint on their own type parameter, which nothing in them uses. Interfaces, and three
    /// of them, because of where the compiler then writes the nullability: what two share once on Warehouse,
    /// the third's on the type itself, none on a parameter.
    /// </summary>
    public static class Warehouse
    {
        public interface IBin<TItem>
            where TItem : notnull;

        public interface IRack<TItem>
            where TItem : class;

        public interface IShelf<TItem>
            where TItem : class?;
    }

    /// <summary>
    /// One method per part of the nullable annotations on a constraint type, each on a type parameter that no
    /// signature uses. The two with parameters have them so that the compiler writes the annotation the
    /// parameters share once on the method, and on the constraint only where it differs.
    /// </summary>
    public interface IAnnotatedConstraints
    {
        public void Disposable<TUnit>()
            where TUnit : IDisposable;

        public void NullableDisposable<TUnit>()
            where TUnit : IDisposable?;

        public void NullableArgument<TUnit>()
            where TUnit : IPriced<string?>;

        public void NullableThroughout<TUnit>()
            where TUnit : IPriced<string?>?;

        public void ValueTypeArgument<TUnit>()
            where TUnit : IReadOnlyDictionary<int, string?>;

        public void NullableValueTypeArgument<TUnit>()
            where TUnit : IPriced<KeyValuePair<string, string?>?>;

        public unsafe void PointerArgument<TUnit>()
            where TUnit : IReadOnlyDictionary<int?*[], string?>;

        public void StructParameterArgument<TKey, TUnit>()
            where TKey : struct
            where TUnit : IReadOnlyDictionary<TKey, string?>;

        public void NamedTupleArgument<TUnit>()
            where TUnit : IPriced<(string? Name, int Count)>;

        public void OwnTypeParameter<TUnit>()
            where TUnit : class, IEquatable<TUnit?>;

        public void DisposableAmongNullables<TUnit>(string? first, string? second)
            where TUnit : IDisposable;

        public void NullableDisposableAmongNullables<TUnit>(string? first, string? second)
            where TUnit : IDisposable?;

        public void StructAmongNullables<TUnit>(string? first, string? second)
            where TUnit : struct;
    }

    /// <summary>
    /// A type inside a generic type has a copy of that type's parameter. The members give each nested type
    /// another nullable context than the type around it: the compiler leaves a copy's annotations out by the
    /// context of the type that declares the parameter.
    /// </summary>
    public interface IDepot<TItem>
        where TItem : class?, IDisposable?
    {
        public string? Region { get; }

        public string? District { get; }

        public interface IBay
        {
            public string Row { get; }

            public string Level { get; }

            public void Stow<TCrate>()
                where TCrate : notnull;

            public interface ICrate<TLabel>
                where TLabel : notnull;

            public interface IBin
            {
                public string? Label { get; }

                public string? Seal { get; }
            }
        }
    }

    /// <summary>The same the other way round: nothing nullable on the parameter, a nested type full of it.</summary>
    public interface IYard<TItem>
        where TItem : class, IDisposable
    {
        public string Gate { get; }

        public string Fence { get; }

        public interface ILot
        {
            public string? Tenant { get; }

            public string? Notice { get; }
        }
    }

    /// <summary>Two type parameters that annotate differently, so that a nested type's copies can be told apart.</summary>
    public interface IPort<TShip, TBerth>
        where TShip : class?, IDisposable?
        where TBerth : class?
    {
        public string? Harbour { get; }

        public string? Pilot { get; }

        public interface IQuay
        {
            public string Mooring { get; }

            public string Crane { get; }
        }
    }

    /// <summary>Pairs of types that differ only in a `?` inside the base type or the interface they name.</summary>
    public static class Stockroom
    {
        public class Stock<TItem>;

        public sealed class NamedStock : Stock<string>;

        public sealed class OptionallyNamedStock : Stock<string?>;

        public interface INamed : IPriced<string>;

        public interface IOptionallyNamed : IPriced<string?>;
    }

    /// <summary>
    /// One method per shape of tuple element names on a constraint type, each on a type parameter that no
    /// signature uses. The first two differ only in the names.
    /// </summary>
    public interface INamedConstraints
    {
        public void Range<TUnit>()
            where TUnit : IPriced<(int Low, int High)>;

        public void Bounds<TUnit>()
            where TUnit : IPriced<(int Min, int Max)>;

        public void Pair<TUnit>()
            where TUnit : IPriced<(int, int)>;

        public void HalfNamed<TUnit>()
            where TUnit : IPriced<(int Low, int)>;

        public void RangeAndBounds<TUnit>()
            where TUnit : IPriced<(int Low, int High)>, IEquatable<(int Min, int Max)>;
    }

    /// <summary>
    /// Types that differ only in the names of a tuple's elements inside the interface they name, or in which
    /// of the base type and the interface has the names.
    /// </summary>
    public static class Pricelist
    {
        public interface IRange : IPriced<(int Low, int High)>;

        public interface IBounds : IPriced<(int Min, int Max)>;

        public interface IPair : IPriced<(int, int)>;

        public sealed class RangeStock : Stockroom.Stock<(int Low, int High)>, IPriced<(int, int)>
        {
            public (int, int) Unit => (0, 0);
        }

        public sealed class PairStock : Stockroom.Stock<(int, int)>, IPriced<(int Low, int High)>
        {
            public (int Low, int High) Unit => (0, 0);
        }
    }

    /// <summary>
    /// Types that list again an interface their base type brings, with other tuple element names or another
    /// `?`, each beside one that leaves the interface to the base type. The interface has no member, or the
    /// compiler would refuse the other names.
    /// </summary>
    public static class Markings
    {
        public interface IMarked<TMark>;

        public class MarkedNamed : IMarked<(int Min, int Max)>;

        public sealed class MarkedRenamed : MarkedNamed, IMarked<(int A, int B)>;

        public sealed class MarkedAsNamed : MarkedNamed;

        public class MarkedPlain : IMarked<string>;

        public sealed class MarkedOptional : MarkedPlain, IMarked<string?>;

        public sealed class MarkedAsPlain : MarkedPlain;
    }

    /// <summary>
    /// Members of each kind whose type is a nullable generic struct, in pairs that differ only in a `?` on one
    /// of the struct's type arguments, beside two nullable value types that have no such argument.
    /// </summary>
    public abstract class Quotes
    {
        public static readonly KeyValuePair<string, string?>? Bid;

        public static readonly KeyValuePair<string, string>? Ask;

        public static readonly int? Depth;

        public static readonly KeyValuePair<int, int>? Spread;

        public abstract KeyValuePair<string, string?>? Best { get; }

        public abstract KeyValuePair<string, string>? Last { get; }

        public abstract KeyValuePair<string, string?>? Match(KeyValuePair<string, string>? wanted);

        public abstract KeyValuePair<string, string>? Fill(KeyValuePair<string, string?>? wanted);

        public abstract bool TryMatch(out KeyValuePair<string, string?>? found);
    }

    /// <summary>
    /// Members whose annotations the runtime's NullabilityInfoContext reports otherwise than they are declared:
    /// a `?` after a type parameter that is a value type or after a pointer, a type under an attribute that
    /// says when it is null, and a type parameter that may itself be a nullable type.
    /// </summary>
    public interface ICatalogue
    {
        public IReadOnlyDictionary<TKey, string?> Keyed<TKey>()
            where TKey : struct;

        public unsafe IReadOnlyDictionary<int*[], string?> Addressed();

        public bool TryFind([MaybeNullWhen(false)] out string name);

        public bool TryFindOptional([MaybeNullWhen(false)] out string? name);

        public TItem First<TItem>(TItem fallback);

        public TItem? FirstOrDefault<TItem>(TItem? fallback);
    }

    /// <summary>
    /// An indexer with nothing but nullable types among members with none, so that the compiler writes the
    /// indexer's annotations once on its accessor and not on its parameters.
    /// </summary>
    public interface IShelves
    {
        public string Aisle { get; }

        public string Bay { get; }

        public string Level { get; }

        public string? this[string? shelf, string? row] { get; }
    }

    /// <summary>The same with a setter only, whose last parameter is the value and not part of the index.</summary>
    public interface ILabels
    {
        public string Printer { get; }

        public string Paper { get; }

        public string Ink { get; }

        public string? this[string? shelf, string? row] { set; }
    }

    /// <summary>
    /// The other way round: an indexer whose own type is nullable like the members around it and whose
    /// parameters are not, so that the compiler leaves the indexer's type to the type around it and writes
    /// the parameters' annotation on the accessor.
    /// </summary>
    public interface ITags
    {
        public string? Colour { get; }

        public string? Shape { get; }

        public string? this[string shelf, string row] { get; }
    }

    /// <summary>
    /// Members whose type is a function pointer. Each field differs from Step, or from the field above it, in
    /// one part: the return type, a parameter's type, how a parameter or the return value is passed, how the
    /// pointer is called, a `?`. The last two fields have the pointer inside an array and behind a pointer.
    /// </summary>
    public abstract unsafe class Hooks
    {
        public static readonly delegate*<int, int> Step;

        public static readonly delegate*<int, long> Widen;

        public static readonly delegate*<long, int> Narrow;

        public static readonly delegate*<int, int, int> Add;

        public static readonly delegate*<int> Count;

        public static readonly delegate*<ref int, int> Advance;

        public static readonly delegate*<in int, int> Peek;

        public static readonly delegate*<out int, int> Reset;

        public static readonly delegate*<ref readonly int, int> Read;

        public static readonly delegate*<int, ref int> Locate;

        public static readonly delegate*<int, ref readonly int> Inspect;

        public static readonly delegate* unmanaged<int, int> Native;

        public static readonly delegate* unmanaged[Cdecl]<int, int> NativeCdecl;

        public static readonly delegate* unmanaged[Stdcall]<int, int> NativeStdcall;

        public static readonly delegate* unmanaged[Cdecl, SuppressGCTransition]<int, int> NativeInline;

        public static readonly delegate*<string, string> Copy;

        public static readonly delegate*<string?, string> Format;

        public static readonly delegate*<string, string?> Find;

        public static readonly delegate*<delegate*<string?, string>, delegate*<string, string?>>[]? Chain;

        public static readonly delegate*<string?, string>* Cursor;

        public abstract event EventHandler<EntryEventArgs<delegate* unmanaged[Cdecl]<int, int>[]>>? Hooked;

        public abstract delegate* unmanaged[Stdcall]<string?, string> Formatter { get; }

        public abstract delegate*<string, string?> Swap(delegate*<string?, string> format);

        public abstract delegate* unmanaged[Cdecl]<int, void> Hook(delegate* unmanaged[Cdecl]<int, void> native);
    }

    /// <summary>Properties that differ only in whether they return by reference, and in how.</summary>
    public interface ICounters
    {
        public int Total { get; }

        public ref int Running { get; }

        public ref readonly int Opening { get; }
    }

    /// <summary>
    /// The same as fields, which only a ref struct can have by reference. Internal, because the build refuses
    /// a visible instance field on a type other assemblies can see; its members list all the same.
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    internal ref struct Counter(ref int running, ref readonly int opening, ref int closing)
    {
        public int Total;

        public ref int Running = ref running;

        public ref readonly int Opening = ref opening;

        public readonly ref int Closing = ref closing;
    }

    public enum Side
    {
        Buy,
        Sell,
    }

    public readonly struct Price(int unit) : IPriced<int>
    {
        public int Unit { get; } = unit;
    }

    public sealed class Offer : Signatures
    {
        public override event EventHandler? Changed;

        public override int Size { get; init; }

        public override int this[int index] => index;

        public override string? Find(string name, int limit = 10)
        {
            Changed?.Invoke(this, EventArgs.Empty);
            return null;
        }
    }

    public abstract class Signatures
    {
        public const string Currency = "coin";

        public const string? Region = null;

        public const double Rate = 1.5;

        public static readonly TimeSpan Step = TimeSpan.FromSeconds(1);

        [Obsolete("Use Step")]
        public static readonly TimeSpan Tick = Step;

        // Not [Obsolete]: the constructor Offer gets from the compiler calls this one, and that would not build.
        [EditorBrowsable(EditorBrowsableState.Never)]
        protected Signatures()
        {
        }

        public abstract event EventHandler? Changed;

        [Obsolete("Use Changed")]
        public event EventHandler? Altered
        {
            add => Changed += value;
            remove => Changed -= value;
        }

        public abstract int Size { get; init; }

        [Obsolete("Use Size")]
        public int Length => Size;

        public abstract int this[int index] { get; }

        public static void Split(in int whole, ref int rest, out int count) => count = whole - rest;

        public abstract string? Find(string name, int limit = 10);

        [Obsolete("Use Find")]
        public static void Lookup()
        {
        }

        // Declared out of order: the listing sorts a member's attributes.
        [Obsolete("Use Find")]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public static void Search()
        {
        }

        public sealed override string ToString() => Currency;

        public virtual TChoice Pick<TChoice>(params TChoice[] choices)
            where TChoice : struct
            => choices[0];

        public static IEnumerable<int> Counts()
        {
            yield return 1;
        }

        protected class Inherited;

        internal sealed class Hidden;
    }

    /// <summary>Members a derived class can reach, beside private ones of every kind.</summary>
    public class Till
    {
        protected internal const int Capacity = 100;

        protected static readonly TimeSpan Shift = TimeSpan.FromHours(8);

        public Till(int coins) => Coins = coins;

        public event EventHandler? Emptied;

        private event EventHandler? Counted;

        public int Coins { get; private set; }

        public int Notes { get; protected set; }

        private bool IsEmpty => Coins == 0;

        public void Take(int coins)
        {
            Coins -= coins;
            Counted?.Invoke(this, EventArgs.Empty);
            if (IsEmpty)
            {
                Emptied?.Invoke(this, EventArgs.Empty);
            }
        }

        protected internal class Drawer;
    }

    internal sealed class HiddenNested
    {
        public sealed class PublicInsideHidden;
    }
}
