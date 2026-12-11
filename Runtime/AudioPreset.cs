using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioPreset", menuName = "Boomguy/Audio Preset")]
    public class AudioPreset : ScriptableObject
    {
        public const int MaxParameterBindings = 4;
        internal const float MinPitch = 0.1f;
        internal const float MaxPitch = 3f;
        private const float SemitonesPerOctave = 12f;
        private const float MaxPitchVariation = 12f;
        private const float MaxSpread = 360f;
        private const float MaxDopplerLevel = 5f;
        private const float MaxReverbZoneMix = 1.1f;
        private const float MinPan = -1f;
        private const float MaxPan = 1f;
        private const float MinRolloffDistance = 0.01f;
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
        [SerializeField, Range(MinPan, MaxPan)] private float _panStereo;
        [SerializeField] private bool _spatialize;
        [SerializeField] private bool _spatializePostEffects;
        [SerializeField, Min(0f)] private float _fadeInDuration;
        [SerializeField, Min(0f)] private float _fadeOutDuration;
        [SerializeField, Min(0f)] private float _startDelay;
        [SerializeField] private VirtualMode _virtualMode;
        [SerializeField] private AudioConcurrencyGroup _concurrencyGroup;
        [SerializeField] private AudioBus _bus;
        [SerializeField] private AudioParameterBinding[] _parameterBindings = Array.Empty<AudioParameterBinding>();

        [NonSerialized] private int _version;

        public AudioResource Resource => _resource;
        public AudioMixerGroup MixerGroup => _mixerGroup;
        public bool Loop => _loop;
        public bool RandomStartTime => _randomStartTime;
        public float Volume => _volume;
        public float SpatialBlend => _spatialBlend;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public int Priority => _priority;
        public bool IgnoreListenerPause => _ignoreListenerPause;
        public int MaxInstances => _maxInstances;
        public VoiceStealMode StealMode => _stealMode;
        public float MinRetriggerInterval => _minRetriggerInterval;
        public float FadeInDuration => _fadeInDuration;
        public float FadeOutDuration => _fadeOutDuration;
        public float StartDelay => _startDelay;
        public VirtualMode VirtualMode => _virtualMode;
        public AudioConcurrencyGroup ConcurrencyGroup => _concurrencyGroup;
        public AudioBus Bus => _bus;
        internal AudioClip Clip => _resource as AudioClip;
        internal float DopplerLevel => _dopplerLevel;
        internal int Version => _version;
        internal int BindingCount => Mathf.Min(_parameterBindings.Length, MaxParameterBindings);

        internal bool Virtualizes
        {
            get
            {
                if (_virtualMode == VirtualMode.Kill)
                    return false;
                if (_loop)
                    return true;
                return _virtualMode == VirtualMode.Virtualize && _resource is AudioClip;
            }
        }

        private void OnValidate()
        {
            _maxDistance = Mathf.Max(_maxDistance, _minDistance);
            _version++;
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
            source.panStereo = _panStereo;
            source.spatialize = _spatialize;
            source.spatializePostEffects = _spatializePostEffects;
        }

        internal float SampleVolume(ref AudioRandom random)
        {
            return _volume * (1f - random.Range(0f, _volumeVariation));
        }

        internal float SamplePitch(ref AudioRandom random)
        {
            float semitones = random.Range(-_pitchVariation, _pitchVariation);
            return Mathf.Clamp(_pitch * Mathf.Pow(2f, semitones / SemitonesPerOctave), MinPitch, MaxPitch);
        }

        internal float Attenuation(float distance)
        {
            if (_spatialBlend <= 0f)
                return 1f;
            float minDistance = Mathf.Max(_minDistance, MinRolloffDistance);
            float maxDistance = Mathf.Max(_maxDistance, minDistance);
            float attenuation;
            if (_rolloffMode == AudioRolloffMode.Logarithmic)
                attenuation = minDistance / Mathf.Clamp(distance, minDistance, maxDistance);
            else if (_rolloffMode == AudioRolloffMode.Linear)
                attenuation = 1f - Mathf.InverseLerp(minDistance, maxDistance, distance);
            else
                attenuation = Mathf.Clamp01(_rolloffCurve.Evaluate(distance / maxDistance));
            return Mathf.Lerp(1f, attenuation, _spatialBlend);
        }

        internal void GetConcurrency(out UnityEngine.Object key, out int maxInstances, out VoiceStealMode stealMode, out float minRetriggerInterval)
        {
            if (_concurrencyGroup != null)
            {
                key = _concurrencyGroup;
                maxInstances = _concurrencyGroup.MaxInstances;
                stealMode = _concurrencyGroup.StealMode;
                minRetriggerInterval = _concurrencyGroup.MinRetriggerInterval;
            }
            else
            {
                key = this;
                maxInstances = _maxInstances;
                stealMode = _stealMode;
                minRetriggerInterval = _minRetriggerInterval;
            }
        }

        internal AudioParameter GetBindingParameter(int index)
        {
            return _parameterBindings[index].Parameter;
        }

        internal float EvaluateBinding(int index, float value, out AudioParameterTarget target)
        {
            target = _parameterBindings[index].Target;
            return _parameterBindings[index].Evaluate(value);
        }
    }
}
