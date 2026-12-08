using UnityEngine;
using UnityEngine.Audio;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioPreset", menuName = "Boomguy/Audio Preset")]
    public class AudioPreset : ScriptableObject
    {
        internal const float MinPitch = 0.1f;
        internal const float MaxPitch = 3f;
        private const float SemitonesPerOctave = 12f;
        private const float MaxPitchVariation = 12f;
        private const float MaxSpread = 360f;
        private const float MaxDopplerLevel = 5f;
        private const float MaxReverbZoneMix = 1.1f;
        private const int HighestPriority = 0;
        private const int LowestPriority = 256;
        private const int DefaultPriority = 128;
        private const float DefaultMinDistance = 1f;
        private const float DefaultMaxDistance = 50f;

        [SerializeField] private AudioResource _resource;
        [SerializeField] private AudioMixerGroup _mixerGroup;
        [SerializeField] private bool _loop;
        [SerializeField] private bool _randomStartTime;
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [SerializeField, Range(0f, 1f)] private float _volumeVariation;
        [SerializeField, Range(MinPitch, MaxPitch)] private float _pitch = 1f;
        [SerializeField, Range(0f, MaxPitchVariation)] private float _pitchVariation;
        [SerializeField, Range(0f, 1f)] private float _spatialBlend;
        [SerializeField, Min(0f)] private float _minDistance = DefaultMinDistance;
        [SerializeField, Min(0f)] private float _maxDistance = DefaultMaxDistance;
        [SerializeField] private AudioRolloffMode _rolloffMode = AudioRolloffMode.Logarithmic;
        [SerializeField] private AnimationCurve _rolloffCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [SerializeField, Range(0f, MaxSpread)] private float _spread;
        [SerializeField, Range(0f, MaxDopplerLevel)] private float _dopplerLevel = 1f;
        [SerializeField, Range(0f, MaxReverbZoneMix)] private float _reverbZoneMix = 1f;
        [SerializeField, Range(HighestPriority, LowestPriority)] private int _priority = DefaultPriority;
        [SerializeField] private bool _ignoreListenerPause;
        [SerializeField] private bool _bypassEffects;
        [SerializeField] private bool _bypassListenerEffects;
        [SerializeField] private bool _bypassReverbZones;
        [SerializeField, Min(0)] private int _maxInstances;
        [SerializeField] private VoiceStealMode _stealMode = VoiceStealMode.Oldest;
        [SerializeField, Min(0f)] private float _minRetriggerInterval;

        public AudioResource Resource => _resource;
        public AudioMixerGroup MixerGroup => _mixerGroup;
        public bool Loop => _loop;
        public bool RandomStartTime => _randomStartTime;
        public float SpatialBlend => _spatialBlend;
        public float MaxDistance => _maxDistance;
        public int Priority => _priority;
        public int MaxInstances => _maxInstances;
        public VoiceStealMode StealMode => _stealMode;
        public float MinRetriggerInterval => _minRetriggerInterval;

        private void OnValidate()
        {
            _maxDistance = Mathf.Max(_maxDistance, _minDistance);
        }

        internal void ApplyTo(AudioSource source)
        {
            source.resource = _resource;
            source.outputAudioMixerGroup = _mixerGroup;
            source.loop = _loop;
            source.spatialBlend = _spatialBlend;
            source.minDistance = _minDistance;
            source.maxDistance = _maxDistance;
            source.rolloffMode = _rolloffMode;
            if (_rolloffMode == AudioRolloffMode.Custom)
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _rolloffCurve);
            source.spread = _spread;
            source.dopplerLevel = _dopplerLevel;
            source.reverbZoneMix = _reverbZoneMix;
            source.priority = _priority;
            source.ignoreListenerPause = _ignoreListenerPause;
            source.bypassEffects = _bypassEffects;
            source.bypassListenerEffects = _bypassListenerEffects;
            source.bypassReverbZones = _bypassReverbZones;
        }

        internal float SampleVolume()
        {
            return _volume * (1f - Random.Range(0f, _volumeVariation));
        }

        internal float SamplePitch()
        {
            float semitones = Random.Range(-_pitchVariation, _pitchVariation);
            return Mathf.Clamp(_pitch * Mathf.Pow(2f, semitones / SemitonesPerOctave), MinPitch, MaxPitch);
        }
    }
}
