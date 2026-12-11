using System;
using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioEvent", menuName = "Boomguy/Audio Event")]
    public sealed class AudioEvent : ScriptableObject
    {
        [Serializable]
        private struct Layer
        {
            [SerializeField] private AudioPreset _preset;
            [SerializeField, Min(0f)] private float _delay;

            internal AudioPreset Preset => _preset;
            internal float Delay => _delay;
        }

        [Serializable]
        private struct Variant
        {
            [SerializeField] private Layer[] _layers;

            internal Layer[] Layers => _layers;
        }

        public const int MaxLayers = 4;

        [SerializeField] private Variant[] _variants = Array.Empty<Variant>();

        public int VariantCount => _variants.Length;

        internal int GetLayerCount(int variant)
        {
            if (variant < 0 || variant >= _variants.Length)
                return 0;
            return Mathf.Min(_variants[variant].Layers.Length, MaxLayers);
        }

        internal AudioPreset GetLayerPreset(int variant, int layer)
        {
            return _variants[variant].Layers[layer].Preset;
        }

        internal float GetLayerDelay(int variant, int layer)
        {
            return _variants[variant].Layers[layer].Delay;
        }
    }
}
