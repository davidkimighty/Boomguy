using System;
using System.Collections.Generic;
using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioBank", menuName = "Boomguy/Audio Bank")]
    public sealed class AudioBank : ScriptableObject
    {
        [SerializeField] private AudioPreset[] _presets = Array.Empty<AudioPreset>();

        public IReadOnlyList<AudioPreset> Presets => _presets;
    }
}
