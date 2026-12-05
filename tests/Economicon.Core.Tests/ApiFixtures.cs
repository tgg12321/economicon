// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;

namespace Economicon.Core.Tests;

/// <summary>Types of each kind and visibility, and members showing each part of a signature.</summary>
public static class ApiFixtures
{
    public interface IPriced<out TUnit>
    {
        public TUnit Unit { get; }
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

    internal sealed class HiddenNested
    {
        public sealed class PublicInsideHidden;
    }
}
