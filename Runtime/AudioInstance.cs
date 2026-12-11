using System;
using UnityEngine;

namespace Boomguy
{
    internal sealed class AudioInstance
    {
        internal enum InstanceState { Free, Pending, Playing, Stopping }

        private const float HalfPi = Mathf.PI * 0.5f;
        private const float MinCutoff = 10f;
        private const float MaxCutoff = 22000f;
        private const int SilentTicksToComplete = 2;
        private const int StaleParameterVersion = -1;

        private readonly AudioPlayer _player;
        private readonly AudioPlayer.ParameterState[] _bindingStates = new AudioPlayer.ParameterState[AudioPreset.MaxParameterBindings];
        private readonly float[] _localValues = new float[AudioPreset.MaxParameterBindings];
        private Transform _follow;
        private Action<AudioEndReason> _onEnded;
        private PauseReason _pause;
        private double _startDspTime;
        private double _endDspTime;
        private double _pausedDspTime;
        private double _elapsed;
        private float _length;
        private float _userGain = 1f;
        private float _fadeGain = 1f;
        private float _fadeFrom;
        private float _fadeTarget;
        private float _fadeElapsed;
        private float _fadeDuration;
        private float _parameterVolume = 1f;
        private float _parameterPitch = 1f;
        private int _bindingCount;
        private int _localMask;
        private int _parameterVersion;
        private int _silentTicks;
        private int _endedGeneration = -1;
        private AudioEndReason _endReason;
        private bool _hasFollow;
        private bool _mute;

        internal AudioInstance(AudioPlayer player)
        {
            _player = player;
        }

        internal int Generation { get; private set; }
        internal InstanceState State { get; private set; }
        internal AudioPreset Preset { get; private set; }
        internal AudioVoice Voice { get; private set; }
        internal AudioPlayer.ConcurrencyState Concurrency { get; private set; }
        internal AudioPlayer.BusState Bus { get; private set; }
        internal Vector3 Position { get; private set; }
        internal long PlayOrder { get; private set; }
        internal float BaseVolume { get; private set; }
        internal float Pitch { get; private set; }
        internal bool Loop { get; private set; }
        internal bool Pinned { get; private set; }
        internal int ActiveIndex { get; set; } = -1;
        internal Transform FollowTarget => _hasFollow ? _follow : null;
        internal float Gain => BaseVolume * _fadeGain * _userGain * _parameterVolume;
        internal bool IsVirtual => Voice == null;
        internal bool IsPaused => _pause != PauseReason.None;
        internal bool IsStarted => _startDspTime <= 0d;
        internal bool IsPlaying => State != InstanceState.Free && _pause == PauseReason.None;

        internal void Configure(AudioPreset preset, ref PlayRequest request, long playOrder,
            AudioPlayer.ConcurrencyState concurrency, AudioPlayer.BusState bus, ref AudioRandom random)
        {
            Preset = preset;
            PlayOrder = playOrder;
            Concurrency = concurrency;
            Bus = bus;
            Pinned = request.Pinned;
            Loop = preset.Loop && !request.PlayOnce;
            BaseVolume = preset.SampleVolume(ref random);
            Pitch = preset.SamplePitch(ref random);
            Position = request.Position;
            _follow = request.Follow;
            _hasFollow = request.Follow != null;
            _onEnded = request.OnEnded;
            _pause = PauseReason.None;
            _userGain = 1f;
            _parameterVolume = 1f;
            _parameterPitch = 1f;
            _localMask = 0;
            _silentTicks = 0;
            _mute = false;
            _endDspTime = 0d;
            _elapsed = 0d;
            _length = 0f;
            AudioClip clip = preset.Clip;
            if (clip != null && Loop && preset.RandomStartTime)
                _elapsed = random.NextFloat() * clip.length;
            if (clip != null && !Loop && preset.Virtualizes)
                _length = clip.length;
            float delay = preset.StartDelay + request.Delay;
            if (request.DspTime > 0d)
                _startDspTime = request.DspTime;
            else if (delay > 0f)
                _startDspTime = AudioSettings.dspTime + delay;
            else
                _startDspTime = 0d;
            float fadeIn = request.FadeIn < 0f ? preset.FadeInDuration : request.FadeIn;
            SetFade(fadeIn > 0f ? 0f : 1f, 1f, fadeIn);
            _bindingCount = preset.BindingCount;
            for (int i = 0; i < _bindingCount; i++)
            {
                AudioParameter parameter = preset.GetBindingParameter(i);
                _bindingStates[i] = parameter != null ? _player.GetParameterState(parameter) : null;
            }
            _parameterVersion = StaleParameterVersion;
        }

        internal void Begin(AudioVoice voice)
        {
            State = InstanceState.Playing;
            if (voice != null)
                Attach(voice);
            else if (_bindingCount > 0)
                UpdateParameters();
        }

        internal void Attach(AudioVoice voice)
        {
            Voice = voice;
            voice.Apply(Preset);
            voice.Transform.position = Position;
            AudioSource source = voice.Source;
            source.loop = Loop;
            if (_mute)
                source.mute = true;
            if (_bindingCount > 0)
                UpdateParameters();
            ApplyGain();
            ApplyPitch();
            AudioClip clip = Preset.Clip;
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
            {
                if (clip.loadState == AudioDataLoadState.Unloaded)
                    clip.LoadAudioData();
                State = InstanceState.Pending;
                return;
            }
            Launch();
        }

        internal AudioVoice Detach()
        {
            AudioVoice voice = Voice;
            if (State == InstanceState.Pending)
                State = InstanceState.Playing;
            else if (Preset.Clip != null && IsStarted)
                _elapsed = voice.Source.time;
            Voice = null;
            _silentTicks = 0;
            return voice;
        }

        internal bool Tick(float deltaTime, double dspTime, bool listenerPaused, bool suspended, int frame, out AudioEndReason reason)
        {
            reason = AudioEndReason.Completed;
            if (_hasFollow)
            {
                if (_follow != null)
                    Position = _follow.position;
                else
                    _hasFollow = false;
            }
            AudioVoice voice = Voice;
            if (voice != null)
            {
                if (_hasFollow)
                    voice.Transform.position = Position;
                voice.RestoreDoppler(frame);
            }
            if (_pause != PauseReason.None)
                return false;
            if (State == InstanceState.Pending)
            {
                AudioDataLoadState loadState = Preset.Clip.loadState;
                if (loadState == AudioDataLoadState.Loaded)
                    Launch();
                reason = AudioEndReason.Failed;
                return loadState == AudioDataLoadState.Failed;
            }
            if (_startDspTime > 0d)
            {
                if (dspTime < _startDspTime)
                    return false;
                _startDspTime = 0d;
            }
            if (_bindingCount > 0 && _parameterVersion != _player.ParameterVersion)
                UpdateParameters();
            if (_fadeDuration > 0f && AdvanceFade(deltaTime) && State == InstanceState.Stopping)
            {
                reason = AudioEndReason.Stopped;
                return true;
            }
            bool frozen = listenerPaused && !Preset.IgnoreListenerPause;
            if (voice == null)
            {
                if (frozen)
                    return false;
                _elapsed += deltaTime * Pitch * _parameterPitch;
                return !Loop && _elapsed >= _length;
            }
            if (frozen || suspended)
                return false;
            if (voice.Source.isPlaying)
            {
                _silentTicks = 0;
                return false;
            }
            _silentTicks++;
            return _silentTicks >= SilentTicksToComplete;
        }

        internal void Pause(PauseReason reason)
        {
            bool wasPaused = _pause != PauseReason.None;
            _pause |= reason;
            if (wasPaused) return;
            _pausedDspTime = AudioSettings.dspTime;
            if (Voice == null || State == InstanceState.Pending) return;
            if (_startDspTime > 0d)
                Voice.Source.Stop();
            else
                Voice.Source.Pause();
        }

        internal void Resume(PauseReason reason)
        {
            if ((_pause & reason) == PauseReason.None) return;
            _pause &= ~reason;
            if (_pause != PauseReason.None) return;
            double pausedFor = AudioSettings.dspTime - _pausedDspTime;
            if (_startDspTime > 0d)
                _startDspTime += pausedFor;
            if (_endDspTime > 0d)
                _endDspTime += pausedFor;
            if (Voice == null || State == InstanceState.Pending) return;
            if (_startDspTime > 0d)
            {
                Launch();
                return;
            }
            Voice.Source.UnPause();
            if (_endDspTime > 0d)
                Voice.Source.SetScheduledEndTime(_endDspTime);
        }

        internal void Stop(float fadeDuration)
        {
            if (fadeDuration < 0f)
                fadeDuration = Preset.FadeOutDuration;
            bool canFade = _pause == PauseReason.None && _startDspTime <= 0d && (State == InstanceState.Playing || State == InstanceState.Stopping);
            if (fadeDuration > 0f && canFade)
            {
                State = InstanceState.Stopping;
                SetFade(_fadeGain, 0f, fadeDuration);
                ApplyGain();
                return;
            }
            _player.Release(this, AudioEndReason.Stopped);
        }

        internal void StopScheduled(double dspTime)
        {
            _endDspTime = dspTime;
            if (Voice == null || State == InstanceState.Pending || _pause != PauseReason.None) return;
            Voice.Source.SetScheduledEndTime(dspTime);
        }

        internal void FadeTo(float value01, float duration)
        {
            if (State == InstanceState.Stopping) return;
            SetFade(_fadeGain, Mathf.Clamp01(value01), duration);
            ApplyGain();
        }

        internal void SetUserGain(float value01)
        {
            _userGain = Mathf.Clamp01(value01);
            ApplyGain();
        }

        internal void SetPitch(float pitch)
        {
            Pitch = Mathf.Clamp(pitch, AudioPreset.MinPitch, AudioPreset.MaxPitch);
            ApplyPitch();
        }

        internal void SetMute(bool mute)
        {
            _mute = mute;
            if (Voice != null)
                Voice.Source.mute = mute;
        }

        internal void SetPosition(Vector3 position)
        {
            _follow = null;
            _hasFollow = false;
            Position = position;
            if (Voice != null)
                Voice.Transform.position = position;
        }

        internal void SetFollow(Transform follow)
        {
            _follow = follow;
            _hasFollow = follow != null;
            if (_hasFollow)
                SetFollowedPosition(follow.position);
        }

        internal void SetParameter(AudioParameter parameter, float value)
        {
            for (int i = 0; i < _bindingCount; i++)
            {
                if (!ReferenceEquals(Preset.GetBindingParameter(i), parameter)) continue;
                _localValues[i] = value;
                _localMask |= 1 << i;
            }
            if (_bindingCount > 0)
                UpdateParameters();
        }

        internal bool TryGetEndReason(int generation, out AudioEndReason reason)
        {
            reason = _endReason;
            return _endedGeneration == generation;
        }

        internal Action<AudioEndReason> Reset(AudioEndReason reason, out AudioVoice voice)
        {
            voice = Voice;
            Action<AudioEndReason> onEnded = _onEnded;
            _endReason = reason;
            _endedGeneration = Generation;
            Discard();
            return onEnded;
        }

        internal void Discard()
        {
            Generation++;
            State = InstanceState.Free;
            Voice = null;
            Preset = null;
            Concurrency = null;
            Bus = null;
            _follow = null;
            _hasFollow = false;
            _onEnded = null;
            _fadeDuration = 0f;
            _bindingCount = 0;
        }

        private void Launch()
        {
            AudioSource source = Voice.Source;
            if (_startDspTime > 0d)
                source.PlayScheduled(_startDspTime);
            else
                source.Play();
            AudioClip clip = Preset.Clip;
            if (_elapsed > 0d && clip != null)
                source.timeSamples = (int)(_elapsed * clip.frequency % clip.samples);
            if (_endDspTime > 0d)
                source.SetScheduledEndTime(_endDspTime);
            State = InstanceState.Playing;
        }

        private void SetFollowedPosition(Vector3 position)
        {
            Position = position;
            if (Voice != null)
                Voice.Transform.position = position;
        }

        private void UpdateParameters()
        {
            _parameterVersion = _player.ParameterVersion;
            float volume = 1f;
            float pitch = 1f;
            float cutoff = 1f;
            bool hasCutoff = false;
            for (int i = 0; i < _bindingCount; i++)
            {
                AudioPlayer.ParameterState state = _bindingStates[i];
                if (state == null) continue;
                float value = (_localMask & (1 << i)) != 0 ? _localValues[i] : state.Value;
                float result = Preset.EvaluateBinding(i, value, out AudioParameterTarget target);
                if (target == AudioParameterTarget.Volume)
                {
                    volume *= Mathf.Clamp01(result);
                }
                else if (target == AudioParameterTarget.Pitch)
                {
                    pitch *= result;
                }
                else
                {
                    cutoff = Mathf.Min(cutoff, Mathf.Clamp01(result));
                    hasCutoff = true;
                }
            }
            _parameterVolume = volume;
            _parameterPitch = pitch;
            if (Voice == null) return;
            ApplyGain();
            ApplyPitch();
            if (hasCutoff)
                Voice.SetCutoff(MinCutoff * Mathf.Pow(MaxCutoff / MinCutoff, cutoff));
        }

        private void SetFade(float from, float target, float duration)
        {
            _fadeFrom = from;
            _fadeTarget = target;
            _fadeElapsed = 0f;
            _fadeDuration = Mathf.Max(duration, 0f);
            _fadeGain = _fadeDuration > 0f ? from : target;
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
            if (Voice != null)
                Voice.Source.volume = BaseVolume * _fadeGain * _userGain * _parameterVolume;
        }

        private void ApplyPitch()
        {
            if (Voice != null)
                Voice.Source.pitch = Mathf.Clamp(Pitch * _parameterPitch, AudioPreset.MinPitch, AudioPreset.MaxPitch);
        }
    }
}
