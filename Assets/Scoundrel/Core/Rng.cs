using System;

namespace Scoundrel.Core
{
    public interface IRng
    {
        int NextInt(int minInclusive, int maxExclusive);
    }

    public sealed class SystemRng : IRng
    {
        private readonly Random _random;
        public SystemRng(int seed) => _random = new Random(seed);
        public int NextInt(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);
    }

    public static class ShuffleUtil
    {
        /// <summary>Fisher–Yates shuffle.</summary>
        public static void ShuffleInPlace<T>(T[] array, IRng rng)
        {
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (array[i], array[j]) = (array[j], array[i]);
            }
        }
    }
}
