using System;
using System.Collections.Generic;

namespace AccountDown.Core
{
    /// <summary>
    /// Minimal randomness abstraction so game logic stays deterministic and
    /// unit-testable (inject a seeded or scripted source in tests, the real
    /// PRNG at runtime). Kept free of UnityEngine on purpose.
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>Returns an int in [0, exclusiveMax).</summary>
        int Next(int exclusiveMax);
    }

    /// <summary>Default <see cref="IRandomSource"/> backed by <see cref="System.Random"/>.</summary>
    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        public SystemRandomSource() : this(Environment.TickCount) { }

        public SystemRandomSource(int seed)
        {
            _random = new Random(seed);
        }

        public int Next(int exclusiveMax) => _random.Next(exclusiveMax);
    }

    internal static class RandomExtensions
    {
        /// <summary>In-place Fisher–Yates shuffle.</summary>
        public static void Shuffle<T>(this IRandomSource random, IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
