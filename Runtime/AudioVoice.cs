using UnityEngine;

namespace Boomguy
{
    internal sealed class AudioVoice
    {
        private AudioPreset _appliedPreset;
        private int _appliedVersion;
        private float _dopplerLevel;
        private int _dopplerRestoreFrame = -1;
        private bool _lowPassEnabled;

        internal AudioVoice(Transform transform, AudioSource source, AudioLowPassFilter lowPass)
        {
            Transform = transform;
            Source = source;
            LowPass = lowPass;
        }

        internal Transform Transform { get; }
        internal AudioSource Source { get; }
        internal AudioLowPassFilter LowPass { get; }
        internal double DrainEndDspTime { get; private set; }

        internal void Apply(AudioPreset preset)
        {
            if (!ReferenceEquals(_appliedPreset, preset) || _appliedVersion != preset.Version)
            {
                preset.ApplyTo(Source);
                _appliedPreset = preset;
                _appliedVersion = preset.Version;
                _dopplerLevel = preset.SpatialBlend > 0f ? preset.DopplerLevel : 0f;
            }
            if (_dopplerLevel <= 0f) return;
            Source.dopplerLevel = 0f;
            _dopplerRestoreFrame = Time.frameCount + 1;
        }

        internal void RestoreDoppler(int frame)
        {
            if (_dopplerRestoreFrame < 0 || frame < _dopplerRestoreFrame) return;
            Source.dopplerLevel = _dopplerLevel;
            _dopplerRestoreFrame = -1;
        }

        internal void SetCutoff(float frequency)
        {
            if (!_lowPassEnabled)
            {
                LowPass.enabled = true;
                _lowPassEnabled = true;
            }
            LowPass.cutoffFrequency = frequency;
        }

        internal void Drain(double endDspTime)
        {
            Source.volume = 0f;
            DrainEndDspTime = endDspTime;
        }

        internal void Reset()
        {
            Source.Stop();
            Source.mute = false;
            if (!_lowPassEnabled) return;
            LowPass.enabled = false;
            _lowPassEnabled = false;
        }

        internal void ClearApplied()
        {
            Source.resource = null;
            _appliedPreset = null;
        }
    }
}
