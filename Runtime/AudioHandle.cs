using System.Threading;
using UnityEngine;

namespace Boomguy
{
    public readonly struct AudioHandle
    {
        private readonly AudioInstance _instance;
        private readonly int _generation;

        internal AudioHandle(AudioInstance instance)
        {
            _instance = instance;
            _generation = instance.Generation;
        }

        public bool IsValid => _instance != null && _instance.Generation == _generation;
        public bool IsPlaying => IsValid && _instance.IsPlaying;
        public bool IsPaused => IsValid && _instance.IsPaused;
        public bool IsVirtual => IsValid && _instance.IsVirtual;
        public AudioPreset Preset => IsValid ? _instance.Preset : null;
        internal AudioInstance Instance => IsValid ? _instance : null;

        public void Stop(float fadeDuration = AudioPlayer.PresetFade)
        {
            if (!IsValid) return;
            _instance.Stop(fadeDuration);
        }

        public void Pause()
        {
            if (!IsValid) return;
            _instance.Pause(PauseReason.User);
        }

        public void Resume()
        {
            if (!IsValid) return;
            _instance.Resume(PauseReason.User);
        }

        public void SetVolume(float value01)
        {
            if (!IsValid) return;
            _instance.SetUserGain(value01);
        }

        public void FadeTo(float value01, float duration)
        {
            if (!IsValid) return;
            _instance.FadeTo(value01, duration);
        }

        public void SetPitch(float pitch)
        {
            if (!IsValid) return;
            _instance.SetPitch(pitch);
        }

        public void Mute(bool mute)
        {
            if (!IsValid) return;
            _instance.SetMute(mute);
        }

        public void SetPosition(Vector3 position)
        {
            if (!IsValid) return;
            _instance.SetPosition(position);
        }

        public void Follow(Transform target)
        {
            if (!IsValid) return;
            _instance.SetFollow(target);
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            if (!IsValid) return;
            _instance.SetParameter(parameter, value);
        }

        public async Awaitable<AudioEndReason> WaitForEndAsync(CancellationToken cancellationToken = default)
        {
            AudioInstance instance = _instance;
            int generation = _generation;
            if (instance == null)
                return AudioEndReason.Stopped;
            while (instance.Generation == generation)
                await Awaitable.NextFrameAsync(cancellationToken);
            if (instance.TryGetEndReason(generation, out AudioEndReason reason))
                return reason;
            return AudioEndReason.Stopped;
        }
    }
}
