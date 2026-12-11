using System;
using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "MusicTrack", menuName = "Boomguy/Music Track")]
    public sealed class MusicTrack : ScriptableObject
    {
        public const int MaxStems = 4;
        private const float DefaultBeatsPerMinute = 120f;
        private const int DefaultBeatsPerBar = 4;

        [SerializeField] private AudioPreset _loop;
        [SerializeField] private AudioPreset _intro;
        [SerializeField] private AudioPreset[] _stems = Array.Empty<AudioPreset>();
        [SerializeField, Min(0f)] private float _beatsPerMinute = DefaultBeatsPerMinute;
        [SerializeField, Min(1)] private int _beatsPerBar = DefaultBeatsPerBar;

        public AudioPreset Loop => _loop;
        public AudioPreset Intro => _intro;
        public int StemCount => Mathf.Min(_stems.Length, MaxStems);
        public float BeatsPerMinute => _beatsPerMinute;
        public int BeatsPerBar => _beatsPerBar;

        public AudioPreset GetStem(int index)
        {
            return _stems[index];
        }
    }
}
