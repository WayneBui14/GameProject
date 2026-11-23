// Core/Common/RngService.cs
// Pure C# — NO UnityEngine dependency
// Seedable RNG — inject vào mọi Core system cần random để dễ unit test.

using System;
using System.Collections.Generic;

namespace CardGame.Core.Common
{
    public class RngService
    {
        private readonly Random _rng;

        public int Seed { get; }

        public RngService() : this(Environment.TickCount) { }

        public RngService(int seed)
        {
            Seed = seed;
            _rng = new Random(seed);
        }

        /// <summary>[0.0, 1.0)</summary>
        public double NextDouble() => _rng.NextDouble();

        /// <summary>[0.0f, 1.0f)</summary>
        public float NextFloat() => (float)_rng.NextDouble();

        /// <summary>[min, max)</summary>
        public int Next(int min, int max) => _rng.Next(min, max);

        /// <summary>[0, max)</summary>
        public int Next(int max) => _rng.Next(max);

        /// <summary>true với xác suất [0, 1]</summary>
        public bool Chance(double probability) => _rng.NextDouble() < probability;

        /// <summary>Shuffle in-place — Fisher-Yates.</summary>
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Chọn 1 phần tử theo trọng số (weights phải cùng độ dài với items).</summary>
        public T WeightedChoice<T>(IList<T> items, IList<double> weights)
        {
            if (items.Count != weights.Count)
                throw new ArgumentException("items and weights must have equal length");

            double total = 0;
            foreach (var w in weights) total += w;

            double roll = _rng.NextDouble() * total;
            double cum  = 0;

            for (int i = 0; i < items.Count; i++)
            {
                cum += weights[i];
                if (roll < cum) return items[i];
            }

            return items[items.Count - 1]; // floating-point safety
        }
    }
}
