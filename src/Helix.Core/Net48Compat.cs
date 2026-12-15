#if NET48
using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }

    internal static class RuntimeHelpers
    {
        public static T[] GetSubArray<T>(T[] array, Range range)
        {
            if (array is null) throw new ArgumentNullException(nameof(array));
            var (offset, length) = range.GetOffsetAndLength(array.Length);
            if (length == 0) return Array.Empty<T>();
            var dest = new T[length];
            Array.Copy(array, offset, dest, 0, length);
            return dest;
        }
    }
}

namespace System
{
    internal readonly struct Index : IEquatable<Index>
    {
        private readonly int _value;
        public Index(int value, bool fromEnd = false) => _value = fromEnd ? ~value : value;
        public int Value => _value < 0 ? ~_value : _value;
        public bool IsFromEnd => _value < 0;
        public int GetOffset(int length) => IsFromEnd ? length - (~_value) : _value;
        public static implicit operator Index(int value) => new(value);
        public bool Equals(Index other) => _value == other._value;
        public override bool Equals(object? obj) => obj is Index other && Equals(other);
        public override int GetHashCode() => _value;
    }

    internal readonly struct Range : IEquatable<Range>
    {
        public Index Start { get; }
        public Index End { get; }
        public Range(Index start, Index end) { Start = start; End = end; }
        public static Range StartAt(Index start) => new(start, new Index(0, true));
        public static Range EndAt(Index end) => new(0, end);
        public static Range All => new(0, new Index(0, true));
        public (int Offset, int Length) GetOffsetAndLength(int length)
        {
            int start = Start.GetOffset(length);
            int end = End.GetOffset(length);
            return (start, end - start);
        }
        public bool Equals(Range other) => Start.Equals(other.Start) && End.Equals(other.End);
        public override bool Equals(object? obj) => obj is Range other && Equals(other);
        public override int GetHashCode() => Start.GetHashCode() * 31 + End.GetHashCode();
    }
}
#endif

namespace Helix.Core
{
    public static class Compat
    {
        public static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        public static double Clamp(double value, double min, double max) => value < min ? min : value > max ? max : value;

        public static bool ContainsIgnoreCase(this string? source, string value) =>
            source is not null && source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;

        public static bool ContainsChar(this string? source, char c) =>
            source is not null && source.IndexOf(c) >= 0;

        public static string ReplaceIgnoreCase(this string source, string oldValue, string newValue)
        {
            int idx = source.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return source;
            return source.Substring(0, idx) + newValue + source.Substring(idx + oldValue.Length);
        }

        public static IEnumerable<T> TakeLastCompat<T>(this IReadOnlyList<T> list, int count)
        {
            int start = Math.Max(0, list.Count - count);
            for (int i = start; i < list.Count; i++) yield return list[i];
        }
    }
}
