
/// <summary>
/// Creates isolated, read-only snapshots of collections so immutable messages
/// never share mutable state with their callers.
/// </summary>
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System;

namespace WarlordRhapsody.Gameplay.Domain
{
    public static class ReadOnlyCopy
    {
        public static IReadOnlyList<T> List<T>(IEnumerable<T> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            return new ReadOnlyCollection<T>(new List<T>(source));
        }

        public static IReadOnlyDictionary<TKey, TValue> Dictionary<TKey, TValue>(
            IEnumerable<KeyValuePair<TKey, TValue>> source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            var copy = new Dictionary<TKey, TValue>();
            foreach (var pair in source)
                copy[pair.Key] = pair.Value;

            return new ReadOnlyDictionary<TKey, TValue>(copy);
        }
    }
}
