using UnityEngine;

namespace Boomguy
{
    public readonly struct AudioHandle
    {
        private readonly AudioVoice _voice;
        private readonly int _generation;

        internal AudioHandle(AudioVoice voice)
        {
            _voice = voice;
            _generation = voice.Generation;
        }

        public bool IsValid => _voice != null && _voice.Generation == _generation;
        public bool IsPlaying => IsValid && _voice.IsPlaying;
        public bool IsPaused => IsValid && _voice.State == AudioVoice.VoiceState.Paused;
        public AudioPreset Preset => IsValid ? _voice.Preset : null;
        internal AudioVoice Voice => IsValid ? _voice : null;

        public void Stop(float fadeDuration = 0f)
        {
            if (!IsValid) return;
            _voice.Stop(fadeDuration);
        }

        public void Pause()
        {
            if (!IsValid) return;
            _voice.Pause();
        }

        public void Resume()
        {
            if (!IsValid) return;
            _voice.Resume();
        }

        public void SetVolume(float value01)
        {
            if (!IsValid) return;
            _voice.SetUserGain(value01);
        }

        public void FadeTo(float value01, float duration)
        {
            if (!IsValid) return;
            _voice.FadeTo(value01, duration);
        }

        public void SetPitch(float pitch)
        {
            if (!IsValid) return;
            _voice.SetPitch(pitch);
        }

        public void Mute(bool mute)
        {
            if (!IsValid) return;
            _voice.SetMute(mute);
        }

        public void SetPosition(Vector3 position)
        {
            if (!IsValid) return;
            _voice.SetPosition(position);
        }

        public void Follow(Transform target)
        {
            if (!IsValid) return;
            _voice.SetFollow(target);
        }
    }
}
