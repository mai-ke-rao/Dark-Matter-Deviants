using System;

namespace DMD.Core
{
    /// <summary>Deterministic xorshift RNG. The simulation never touches System.Random so a seed replays a run.</summary>
    public sealed class Rng
    {
        private uint _s;

        public Rng(int seed) { _s = (uint)seed * 2654435761u + 0x9E3779B9u; if (_s == 0) _s = 1; Next(); }

        public uint State { get => _s; set => _s = value == 0 ? 1u : value; }

        public uint Next()
        {
            uint x = _s;
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            _s = x;
            return x;
        }

        /// <summary>[0,1)</summary>
        public float NextFloat() => (Next() >> 8) * (1f / 16777216f);
        public float Range(float a, float b) => a + (b - a) * NextFloat();
        /// <summary>[a,b] inclusive</summary>
        public int Range(int a, int b) => a + (int)(Next() % (uint)(b - a + 1));
        public bool Chance(float p) => NextFloat() < p;
        public T Pick<T>(T[] arr) => arr[Range(0, arr.Length - 1)];
        public T Pick<T>(System.Collections.Generic.IList<T> list) => list[Range(0, list.Count - 1)];

        public void Shuffle<T>(System.Collections.Generic.IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
