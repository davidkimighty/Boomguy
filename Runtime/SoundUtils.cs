using UnityEngine;

namespace Boomguy
{
    public static class SoundUtils
    {
        public const float MinDecibel = -80f;
        private const float DecibelScale = 20f;
        private const float DecimalBase = 10f;

        private static readonly float MinLinear = Mathf.Pow(DecimalBase, MinDecibel / DecibelScale);

        public static float DecibelToLinear(float decibel)
        {
            if (decibel <= MinDecibel)
                return 0f;
            return Mathf.Pow(DecimalBase, decibel / DecibelScale);
        }

        public static float LinearToDecibel(float value01)
        {
            return Mathf.Log10(Mathf.Clamp(value01, MinLinear, 1f)) * DecibelScale;
        }
    }
}
