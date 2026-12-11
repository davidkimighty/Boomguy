using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Boomguy
{
    public sealed partial class AudioPlayer
    {
        public bool SetVolume(string exposedParameter, float value01)
        {
            _volumes[exposedParameter] = value01;
            return _mixer != null && _mixer.SetFloat(exposedParameter, SoundUtils.LinearToDecibel(value01));
        }

        public bool TryGetVolume(string exposedParameter, out float value01)
        {
            value01 = 0f;
            if (_mixer == null || !_mixer.GetFloat(exposedParameter, out float decibel))
                return false;
            value01 = SoundUtils.DecibelToLinear(decibel);
            return true;
        }

        public float LoadVolume(string exposedParameter, float defaultValue01 = 1f)
        {
            float value01 = PlayerPrefs.GetFloat(VolumeKeyPrefix + exposedParameter, defaultValue01);
            SetVolume(exposedParameter, value01);
            return value01;
        }

        public void SetBusVolume(AudioBus bus, float value01)
        {
            BusState state = GetBusState(bus);
            state.UserVolume = Mathf.Clamp01(value01);
            if (!string.IsNullOrEmpty(bus.VolumeParameter))
                _volumes[bus.VolumeParameter] = state.UserVolume;
            ApplyBusVolume(state);
        }

        public float GetBusVolume(AudioBus bus)
        {
            return GetBusState(bus).UserVolume;
        }

        public float LoadBusVolume(AudioBus bus, float defaultValue01 = 1f)
        {
            float value01 = PlayerPrefs.GetFloat(VolumeKeyPrefix + bus.VolumeParameter, defaultValue01);
            SetBusVolume(bus, value01);
            return value01;
        }

        public void SaveVolumes()
        {
            foreach (KeyValuePair<string, float> volume in _volumes)
                PlayerPrefs.SetFloat(VolumeKeyPrefix + volume.Key, volume.Value);
            PlayerPrefs.Save();
        }

        public void TransitionToSnapshot(AudioMixerSnapshot snapshot, float duration)
        {
            if (snapshot == null) return;
            snapshot.TransitionTo(duration);
        }

        public void TransitionToSnapshots(AudioMixerSnapshot[] snapshots, float[] weights, float duration)
        {
            if (_mixer == null) return;
            _mixer.TransitionToSnapshots(snapshots, weights, duration);
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            GetParameterState(parameter).Value = Mathf.Clamp(value, parameter.Min, parameter.Max);
            _parameterVersion++;
        }

        public float GetParameter(AudioParameter parameter)
        {
            return GetParameterState(parameter).Value;
        }

        public void Preload(AudioPreset preset)
        {
            AudioClip clip = preset.Clip;
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
        }

        public void Preload(AudioBank bank)
        {
            IReadOnlyList<AudioPreset> presets = bank.Presets;
            for (int i = 0; i < presets.Count; i++)
                Preload(presets[i]);
        }

        public bool IsLoaded(AudioBank bank)
        {
            IReadOnlyList<AudioPreset> presets = bank.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                AudioClip clip = presets[i].Clip;
                if (clip != null && clip.loadState != AudioDataLoadState.Loaded)
                    return false;
            }
            return true;
        }

        public void Unload(AudioBank bank)
        {
            foreach (AudioVoice voice in _freeVoices)
                voice.ClearApplied();
            IReadOnlyList<AudioPreset> presets = bank.Presets;
            for (int i = 0; i < presets.Count; i++)
            {
                AudioPreset preset = presets[i];
                AudioClip clip = preset.Clip;
                if (clip != null && !IsInUse(preset))
                    clip.UnloadAudioData();
            }
        }

        internal ParameterState GetParameterState(AudioParameter parameter)
        {
            if (_parameters.TryGetValue(parameter, out ParameterState state))
                return state;
            state = new ParameterState { Value = parameter.DefaultValue };
            _parameters.Add(parameter, state);
            return state;
        }

        private ConcurrencyState GetConcurrencyState(Object key)
        {
            if (_concurrency.TryGetValue(key, out ConcurrencyState state))
                return state;
            state = new ConcurrencyState();
            _concurrency.Add(key, state);
            return state;
        }

        private BusState GetBusState(AudioBus bus)
        {
            if (_buses.TryGetValue(bus, out BusState state))
                return state;
            state = new BusState { Bus = bus };
            _buses.Add(bus, state);
            AudioBus parent = bus.Parent;
            if (parent != null)
                state.Parent = GetBusState(parent);
            AudioBus trigger = bus.DuckTrigger;
            if (trigger != null && !string.IsNullOrEmpty(bus.VolumeParameter))
            {
                state.Trigger = GetBusState(trigger);
                _duckers.Add(state);
            }
            return state;
        }

        private bool IsInBus(BusState state, AudioBus bus)
        {
            for (int depth = 0; state != null && depth < AudioBus.MaxDepth; depth++)
            {
                if (ReferenceEquals(state.Bus, bus))
                    return true;
                state = state.Parent;
            }
            return false;
        }

        private bool IsInUse(AudioPreset preset)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (ReferenceEquals(_active[i].Preset, preset))
                    return true;
            }
            return false;
        }

        private void TickDucking(float deltaTime)
        {
            for (int i = 0; i < _duckers.Count; i++)
            {
                BusState state = _duckers[i];
                AudioBus bus = state.Bus;
                float target = state.Trigger.RealCount > 0 ? bus.DuckGain : 1f;
                if (state.DuckGain == target) continue;
                float duration = target < state.DuckGain ? bus.DuckAttack : bus.DuckRelease;
                state.DuckGain = duration > 0f ? Mathf.MoveTowards(state.DuckGain, target, deltaTime / duration) : target;
                ApplyBusVolume(state);
            }
        }

        private void ApplyBusVolume(BusState state)
        {
            string parameter = state.Bus.VolumeParameter;
            if (_mixer == null || string.IsNullOrEmpty(parameter)) return;
            _mixer.SetFloat(parameter, SoundUtils.LinearToDecibel(state.UserVolume * state.DuckGain));
        }
    }
}
