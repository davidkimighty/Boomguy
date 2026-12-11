namespace Boomguy
{
    internal struct AudioRandom
    {
        private const uint FallbackSeed = 0x9E3779B9u;
        private const int MantissaShift = 8;
        private const float MantissaScale = 1f / (1 << 24);

        private uint _state;

        internal AudioRandom(uint seed)
        {
            _state = seed == 0u ? FallbackSeed : seed;
        }

        internal float NextFloat()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state >> MantissaShift) * MantissaScale;
        }

        internal float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        internal int Range(int maxExclusive)
        {
            return (int)(NextFloat() * maxExclusive);
        }
    }
}
