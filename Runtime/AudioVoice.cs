using System;
using UnityEngine;

namespace Boomguy
{
    internal sealed class AudioVoice
    {
        internal enum VoiceState { Free, Pending, Playing, Paused, Stopping }

        private const float HalfPi = Mathf.PI * 0.5f;

        private readonly AudioPlayer _player;
        private Transform _follow;
        private Action _onFinished;
        private VoiceState _stateBeforePause;
        private double _scheduledDspTime;
        private bool _isScheduled;
        private float _baseVolume;
        private float _userGain = 1f;
        private float _fadeGain = 1f;
        private float _fadeFrom;
        private float _fadeTarget;
        private float _fadeElapsed;
        private float _fadeDuration;
        private float _dopplerLevel;
        private int _dopplerRestoreFrame = -1;

        internal AudioVoice(AudioPlayer player, Transform transform, AudioSource source)
        {
            _player = player;
            Transform = transform;
            Source = source;
        }

        internal Transform Transform { get; }
        internal AudioSource Source { get; }
        internal int Generation { get; private set; }
        internal VoiceState State { get; private set; }
        internal AudioPreset Preset { get; private set; }
        internal long PlayOrder { get; private set; }
        internal int ActiveIndex { get; set; } = -1;
        internal Transform FollowTarget => _follow;
        internal float Gain => _baseVolume * _fadeGain * _userGain;
        internal bool IsPlaying => State == VoiceState.Pending || State == VoiceState.Playing || State == VoiceState.Stopping;

        internal void Configure(AudioPreset preset, long playOrder, float fadeInDuration, Action onFinished)
        {
            preset.ApplyTo(Source);
            _dopplerLevel = Source.dopplerLevel;
            _dopplerRestoreFrame = Time.frameCount + 1;
            Source.dopplerLevel = 0f;
            Source.pitch = preset.SamplePitch();
            Preset = preset;
            PlayOrder = playOrder;
            _onFinished = onFinished;
            _baseVolume = preset.SampleVolume();
            _userGain = 1f;
            BeginFade(fadeInDuration > 0f ? 0f : 1f, 1f, fadeInDuration);
        }

        internal void Begin(bool scheduled, double dspTime)
        {
            _isScheduled = scheduled;
            _scheduledDspTime = dspTime;
            AudioClip clip = Source.clip;
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
                State = VoiceState.Pending;
                return;
            }
            Launch();
        }

        internal bool Tick(float deltaTime, double dspTime)
        {
            if (_follow != null)
                Transform.position = _follow.position;
            if (_dopplerRestoreFrame >= 0 && Time.frameCount >= _dopplerRestoreFrame)
            {
                Source.dopplerLevel = _dopplerLevel;
                _dopplerRestoreFrame = -1;
            }
            if (State == VoiceState.Pending)
                return TickPending();
            if (State == VoiceState.Paused)
                return false;
            if (_fadeDuration > 0f && AdvanceFade(deltaTime) && State == VoiceState.Stopping)
                return true;
            if (_isScheduled && dspTime < _scheduledDspTime)
                return false;
            if (AudioListener.pause && !Source.ignoreListenerPause)
                return false;
            return !Source.isPlaying;
        }

        internal void Pause()
        {
            if (State == VoiceState.Paused) return;
            _stateBeforePause = State;
            State = VoiceState.Paused;
            Source.Pause();
        }

        internal void Resume()
        {
            if (State != VoiceState.Paused) return;
            State = _stateBeforePause;
            Source.UnPause();
        }

        internal void Stop(float fadeDuration)
        {
            if (fadeDuration > 0f && (State == VoiceState.Playing || State == VoiceState.Stopping))
            {
                State = VoiceState.Stopping;
                BeginFade(_fadeGain, 0f, fadeDuration);
                return;
            }
            _player.Release(this);
        }

        internal void FadeTo(float value01, float duration)
        {
            if (State == VoiceState.Stopping) return;
            BeginFade(_fadeGain, Mathf.Clamp01(value01), duration);
        }

        internal void SetUserGain(float value01)
        {
            _userGain = Mathf.Clamp01(value01);
            ApplyGain();
        }

        internal void SetPitch(float pitch)
        {
            Source.pitch = Mathf.Clamp(pitch, AudioPreset.MinPitch, AudioPreset.MaxPitch);
        }

        internal void SetMute(bool mute)
        {
            Source.mute = mute;
        }

        internal void SetPosition(Vector3 position)
        {
            _follow = null;
            Transform.position = position;
        }

        internal void SetFollow(Transform follow)
        {
            _follow = follow;
            if (follow != null)
                Transform.position = follow.position;
        }

        internal Action Reset()
        {
            Source.Stop();
            Source.resource = null;
            Source.mute = false;
            Action onFinished = _onFinished;
            Discard();
            return onFinished;
        }

        internal void Discard()
        {
            Generation++;
            State = VoiceState.Free;
            Preset = null;
            _follow = null;
            _onFinished = null;
            _isScheduled = false;
            _fadeDuration = 0f;
        }

        private bool TickPending()
        {
            AudioClip clip = Source.clip;
            if (clip == null || clip.loadState == AudioDataLoadState.Loaded)
            {
                Launch();
                return false;
            }
            return clip.loadState == AudioDataLoadState.Failed;
        }

        private void Launch()
        {
            if (_isScheduled)
                Source.PlayScheduled(_scheduledDspTime);
            else
                Source.Play();
            AudioClip clip = Source.clip;
            if (Preset.RandomStartTime && Preset.Loop && clip != null)
                Source.timeSamples = UnityEngine.Random.Range(0, clip.samples);
            State = VoiceState.Playing;
        }

        private void BeginFade(float from, float target, float duration)
        {
            _fadeFrom = from;
            _fadeTarget = target;
            _fadeElapsed = 0f;
            _fadeDuration = Mathf.Max(duration, 0f);
            _fadeGain = _fadeDuration > 0f ? from : target;
            ApplyGain();
        }

        private bool AdvanceFade(float deltaTime)
        {
            _fadeElapsed += deltaTime;
            float t = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            if (_fadeTarget >= _fadeFrom)
                _fadeGain = _fadeFrom + (_fadeTarget - _fadeFrom) * Mathf.Sin(t * HalfPi);
            else
                _fadeGain = _fadeTarget + (_fadeFrom - _fadeTarget) * Mathf.Cos(t * HalfPi);
            ApplyGain();
            if (t < 1f)
                return false;
            _fadeDuration = 0f;
            return true;
        }

        private void ApplyGain()
        {
            Source.volume = _baseVolume * _fadeGain * _userGain;
        }
    }
}
