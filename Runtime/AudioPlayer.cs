using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Boomguy
{
    public class AudioPlayer : IDisposable
    {
        private struct PresetStats
        {
            public int Count;
            public float LastPlayTime;
        }

        private const string RootName = "Boomguy";
        private const string VoiceName = "Voice";

        private readonly AudioMixer _mixer;
        private readonly GameObject _root;
        private readonly Stack<AudioVoice> _free;
        private readonly List<AudioVoice> _active;
        private readonly Dictionary<AudioPreset, PresetStats> _stats = new Dictionary<AudioPreset, PresetStats>();
        private Transform _listener;
        private long _playOrder;
        private bool _disposed;

        public AudioPlayer(AudioMixer mixer, int maxVoices)
        {
            if (maxVoices <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxVoices));
            _mixer = mixer;
            MaxVoices = maxVoices;
            _free = new Stack<AudioVoice>(maxVoices);
            _active = new List<AudioVoice>(maxVoices);
            HideFlags hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            _root = new GameObject(RootName) { hideFlags = hideFlags };
            if (Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(_root);
            AudioPlayerRunner runner = _root.AddComponent<AudioPlayerRunner>();
            runner.Player = this;
            Transform rootTransform = _root.transform;
            for (int i = maxVoices - 1; i >= 0; i--)
            {
                GameObject voiceObject = new GameObject($"{VoiceName} {i}") { hideFlags = hideFlags };
                voiceObject.transform.SetParent(rootTransform, false);
                AudioSource source = voiceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                _free.Push(new AudioVoice(this, voiceObject.transform, source));
            }
        }

        public int MaxVoices { get; }
        public int ActiveVoiceCount => _active.Count;
        public bool IsDisposed => _disposed;
        internal int FreeVoiceCount => _free.Count;
        internal IReadOnlyList<AudioVoice> ActiveVoices => _active;
        internal GameObject Root => _root;

        public void Dispose()
        {
            if (_disposed) return;
            for (int i = 0; i < _active.Count; i++)
                _active[i].Source.Stop();
            Invalidate();
            if (_root == null) return;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(_root);
            else
                UnityEngine.Object.DestroyImmediate(_root);
        }

        public void SetListener(Transform listener)
        {
            _listener = listener;
        }

        public AudioHandle Play(AudioPreset preset, float fadeInDuration = 0f, Action onFinished = null)
        {
            return PlayInternal(preset, Vector3.zero, null, fadeInDuration, onFinished, false, 0d);
        }

        public AudioHandle Play(AudioPreset preset, Vector3 position, float fadeInDuration = 0f, Action onFinished = null)
        {
            return PlayInternal(preset, position, null, fadeInDuration, onFinished, false, 0d);
        }

        public AudioHandle Play(AudioPreset preset, Transform follow, float fadeInDuration = 0f, Action onFinished = null)
        {
            return PlayInternal(preset, follow.position, follow, fadeInDuration, onFinished, false, 0d);
        }

        public AudioHandle PlayScheduled(AudioPreset preset, double dspTime, Action onFinished = null)
        {
            return PlayInternal(preset, Vector3.zero, null, 0f, onFinished, true, dspTime);
        }

        public void StopAll(float fadeDuration = 0f, AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (i >= _active.Count) continue;
                AudioVoice voice = _active[i];
                if (allGroups || voice.Preset.MixerGroup == group)
                    voice.Stop(fadeDuration);
            }
        }

        public void PauseAll(AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i];
                if (allGroups || voice.Preset.MixerGroup == group)
                    voice.Pause();
            }
        }

        public void ResumeAll(AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i];
                if (allGroups || voice.Preset.MixerGroup == group)
                    voice.Resume();
            }
        }

        public bool SetVolume(string exposedParameter, float value01)
        {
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

        public void TransitionToSnapshot(AudioMixerSnapshot snapshot, float duration)
        {
            snapshot.TransitionTo(duration);
        }

        public void TransitionToSnapshots(AudioMixerSnapshot[] snapshots, float[] weights, float duration)
        {
            if (_mixer == null) return;
            _mixer.TransitionToSnapshots(snapshots, weights, duration);
        }

        internal void Tick(float deltaTime)
        {
            double dspTime = AudioSettings.dspTime;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (i >= _active.Count) continue;
                AudioVoice voice = _active[i];
                if (voice.Tick(deltaTime, dspTime))
                    Release(voice);
            }
        }

        internal void Release(AudioVoice voice)
        {
            if (voice.State == AudioVoice.VoiceState.Free) return;
            RemoveActive(voice);
            DecrementStats(voice.Preset);
            Action onFinished = voice.Reset();
            _free.Push(voice);
            onFinished?.Invoke();
        }

        internal void HandleRootDestroyed()
        {
            if (_disposed) return;
            Invalidate();
        }

        private AudioHandle PlayInternal(AudioPreset preset, Vector3 position, Transform follow, float fadeInDuration,
            Action onFinished, bool scheduled, double dspTime)
        {
            if (_disposed || preset == null || preset.Resource == null)
                return default;
            float now = Time.unscaledTime;
            bool tracked = _stats.TryGetValue(preset, out PresetStats stats);
            if (tracked && now - stats.LastPlayTime < preset.MinRetriggerInterval)
                return default;
            if (IsOutOfRange(preset, position))
                return default;
            if (preset.MaxInstances > 0 && stats.Count >= preset.MaxInstances && !TryStealInstance(preset, position))
                return default;
            if (_free.Count == 0)
                StealVoice(preset.Priority);
            if (_disposed || _free.Count == 0)
                return default;
            AudioVoice voice = _free.Pop();
            voice.Configure(preset, _playOrder++, fadeInDuration, onFinished);
            if (follow != null)
                voice.SetFollow(follow);
            else
                voice.SetPosition(position);
            voice.ActiveIndex = _active.Count;
            _active.Add(voice);
            _stats.TryGetValue(preset, out stats);
            stats.Count++;
            stats.LastPlayTime = now;
            _stats[preset] = stats;
            voice.Begin(scheduled, dspTime);
            return new AudioHandle(voice);
        }

        private bool IsOutOfRange(AudioPreset preset, Vector3 position)
        {
            if (_listener == null || preset.Loop || preset.SpatialBlend < 1f)
                return false;
            float maxDistance = preset.MaxDistance;
            return SqrDistanceToListener(position) > maxDistance * maxDistance;
        }

        private bool TryStealInstance(AudioPreset preset, Vector3 position)
        {
            if (preset.StealMode == VoiceStealMode.Reject)
                return false;
            bool byDistance = preset.StealMode == VoiceStealMode.Farthest && _listener != null;
            AudioVoice victim = FindVictim(preset, false, byDistance);
            if (victim == null)
                return false;
            if (byDistance && victim.State != AudioVoice.VoiceState.Stopping && !IsCloser(position, victim.Transform.position))
                return false;
            Release(victim);
            return true;
        }

        private void StealVoice(int priority)
        {
            AudioVoice victim = FindVictim(null, true, false);
            if (victim == null) return;
            if (victim.State == AudioVoice.VoiceState.Stopping || victim.Preset.Priority >= priority)
                Release(victim);
        }

        private AudioVoice FindVictim(AudioPreset preset, bool byPriority, bool byDistance)
        {
            bool anyPreset = preset == null;
            AudioVoice victim = null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i];
                if (!anyPreset && voice.Preset != preset) continue;
                if (victim == null || IsPreferredVictim(voice, victim, byPriority, byDistance))
                    victim = voice;
            }
            return victim;
        }

        private bool IsPreferredVictim(AudioVoice candidate, AudioVoice current, bool byPriority, bool byDistance)
        {
            bool candidateStopping = candidate.State == AudioVoice.VoiceState.Stopping;
            if (candidateStopping != (current.State == AudioVoice.VoiceState.Stopping))
                return candidateStopping;
            int candidatePriority = candidate.Preset.Priority;
            int currentPriority = current.Preset.Priority;
            if (byPriority && candidatePriority != currentPriority)
                return candidatePriority > currentPriority;
            if (byDistance)
                return IsCloser(current.Transform.position, candidate.Transform.position);
            return candidate.PlayOrder < current.PlayOrder;
        }

        private bool IsCloser(Vector3 position, Vector3 other)
        {
            return SqrDistanceToListener(position) < SqrDistanceToListener(other);
        }

        private float SqrDistanceToListener(Vector3 position)
        {
            return (position - _listener.position).sqrMagnitude;
        }

        private void RemoveActive(AudioVoice voice)
        {
            int index = voice.ActiveIndex;
            int last = _active.Count - 1;
            AudioVoice moved = _active[last];
            _active[index] = moved;
            moved.ActiveIndex = index;
            _active.RemoveAt(last);
            voice.ActiveIndex = -1;
        }

        private void DecrementStats(AudioPreset preset)
        {
            if (!_stats.TryGetValue(preset, out PresetStats stats)) return;
            stats.Count--;
            if (stats.Count <= 0 && preset.MinRetriggerInterval <= 0f)
                _stats.Remove(preset);
            else
                _stats[preset] = stats;
        }

        private void Invalidate()
        {
            _disposed = true;
            for (int i = 0; i < _active.Count; i++)
                _active[i].Discard();
            _active.Clear();
            _free.Clear();
            _stats.Clear();
        }
    }
}
