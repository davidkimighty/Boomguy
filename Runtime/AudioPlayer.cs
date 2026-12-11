using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Audio;

namespace Boomguy
{
    public sealed partial class AudioPlayer : IDisposable
    {
        internal sealed class ConcurrencyState
        {
            internal double LastPlayTime = double.NegativeInfinity;
            internal int Count;
        }

        internal sealed class BusState
        {
            internal AudioBus Bus;
            internal BusState Parent;
            internal BusState Trigger;
            internal float UserVolume = 1f;
            internal float DuckGain = 1f;
            internal int RealCount;
        }

        internal sealed class ParameterState
        {
            internal float Value;
        }

        private readonly struct EndedCallback
        {
            internal readonly Action<AudioEndReason> Callback;
            internal readonly AudioEndReason Reason;

            internal EndedCallback(Action<AudioEndReason> callback, AudioEndReason reason)
            {
                Callback = callback;
                Reason = reason;
            }
        }

        private sealed class ReferenceComparer : IEqualityComparer<UnityEngine.Object>
        {
            public bool Equals(UnityEngine.Object x, UnityEngine.Object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(UnityEngine.Object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }

        public const float PresetFade = -1f;
        public const int DefaultMaxVirtualVoices = 64;
        private const string RootName = "Boomguy";
        private const string VoiceName = "Voice";
        private const string TickMarkerName = "Boomguy.Tick";
        private const string PlayMarkerName = "Boomguy.Play";
        private const string VolumeKeyPrefix = "Boomguy.Volume.";
        private const int StealHeadroom = 4;
        private const double DrainDuration = 0.03d;
        private const float CullThreshold = 0.001f;
        private const float PromoteThreshold = 0.002f;
        private const float PromoteStealMargin = 0.5f;
        private const float EvaluationRate = 10f;

        private static readonly ProfilerMarker TickMarker = new ProfilerMarker(TickMarkerName);
        private static readonly ProfilerMarker PlayMarker = new ProfilerMarker(PlayMarkerName);
        private static readonly ReferenceComparer Comparer = new ReferenceComparer();

        internal event Action Ticked;

        private readonly AudioMixer _mixer;
        private readonly GameObject _root;
        private readonly Stack<AudioVoice> _freeVoices;
        private readonly List<AudioVoice> _draining;
        private readonly Stack<AudioInstance> _freeInstances;
        private readonly List<AudioInstance> _active;
        private readonly List<EndedCallback> _ended;
        private readonly List<BusState> _duckers = new List<BusState>();
        private readonly Dictionary<UnityEngine.Object, ConcurrencyState> _concurrency;
        private readonly Dictionary<UnityEngine.Object, BusState> _buses;
        private readonly Dictionary<UnityEngine.Object, ParameterState> _parameters;
        private readonly Dictionary<UnityEngine.Object, int> _switches;
        private readonly Dictionary<string, float> _volumes = new Dictionary<string, float>();
        private Transform _listener;
        private Vector3 _listenerPosition;
        private AudioPlayerStats _stats;
        private AudioRandom _random;
        private long _playOrder;
        private int _realCount;
        private int _virtualCount;
        private int _evaluationCursor;
        private int _parameterVersion;
        private int _callbackHold;
        private bool _hasListener;
        private bool _suspended;
        private bool _flushing;
        private bool _disposed;

        public AudioPlayer(AudioMixer mixer, int maxVoices, int maxVirtualVoices = DefaultMaxVirtualVoices)
        {
            if (maxVoices <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxVoices));
            if (maxVirtualVoices < 0)
                throw new ArgumentOutOfRangeException(nameof(maxVirtualVoices));
            _mixer = mixer;
            MaxVoices = maxVoices;
            MaxVirtualVoices = maxVirtualVoices;
            _random = new AudioRandom((uint)Environment.TickCount);
            int voiceCount = maxVoices + StealHeadroom;
            int instanceCount = maxVoices + maxVirtualVoices;
            _freeVoices = new Stack<AudioVoice>(voiceCount);
            _draining = new List<AudioVoice>(voiceCount);
            _freeInstances = new Stack<AudioInstance>(instanceCount);
            _active = new List<AudioInstance>(instanceCount);
            _ended = new List<EndedCallback>(instanceCount);
            _concurrency = new Dictionary<UnityEngine.Object, ConcurrencyState>(Comparer);
            _buses = new Dictionary<UnityEngine.Object, BusState>(Comparer);
            _parameters = new Dictionary<UnityEngine.Object, ParameterState>(Comparer);
            _switches = new Dictionary<UnityEngine.Object, int>(Comparer);
            HideFlags hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            _root = new GameObject(RootName) { hideFlags = hideFlags };
            if (Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(_root);
            AudioPlayerRunner runner = _root.AddComponent<AudioPlayerRunner>();
            runner.Player = this;
            Transform rootTransform = _root.transform;
            for (int i = voiceCount - 1; i >= 0; i--)
            {
                GameObject voiceObject = new GameObject($"{VoiceName} {i}") { hideFlags = hideFlags };
                voiceObject.transform.SetParent(rootTransform, false);
                AudioSource source = voiceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                AudioLowPassFilter lowPass = voiceObject.AddComponent<AudioLowPassFilter>();
                lowPass.enabled = false;
                _freeVoices.Push(new AudioVoice(voiceObject.transform, source, lowPass));
            }
            for (int i = 0; i < instanceCount; i++)
                _freeInstances.Push(new AudioInstance(this));
        }

        public int MaxVoices { get; }
        public int MaxVirtualVoices { get; }
        public int ActiveVoiceCount => _realCount;
        public int VirtualVoiceCount => _virtualCount;
        public bool HasListener => _listener != null;
        public bool IsDisposed => _disposed;
        public AudioPlayerStats Stats => _stats;
        internal IReadOnlyList<AudioInstance> ActiveInstances => _active;
        internal GameObject Root => _root;
        internal int ParameterVersion => _parameterVersion;

        public void Dispose()
        {
            if (_disposed) return;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioVoice voice = _active[i].Voice;
                if (voice != null)
                    voice.Source.Stop();
            }
            for (int i = 0; i < _draining.Count; i++)
                _draining[i].Source.Stop();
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
            RefreshListener();
        }

        public void ResetStats()
        {
            _stats = default;
            _stats.PeakVoices = _realCount;
        }

        public AudioHandle Play(AudioPreset preset, float fadeInDuration = PresetFade, Action<AudioEndReason> onEnded = null)
        {
            PlayRequest request = new PlayRequest { FadeIn = fadeInDuration, OnEnded = onEnded };
            return PlayInternal(preset, ref request);
        }

        public AudioHandle Play(AudioPreset preset, Vector3 position, float fadeInDuration = PresetFade, Action<AudioEndReason> onEnded = null)
        {
            PlayRequest request = new PlayRequest { Position = position, FadeIn = fadeInDuration, OnEnded = onEnded };
            return PlayInternal(preset, ref request);
        }

        public AudioHandle Play(AudioPreset preset, Transform follow, float fadeInDuration = PresetFade, Action<AudioEndReason> onEnded = null)
        {
            if (follow == null)
                return default;
            PlayRequest request = new PlayRequest { Position = follow.position, Follow = follow, FadeIn = fadeInDuration, OnEnded = onEnded };
            return PlayInternal(preset, ref request);
        }

        public AudioHandle PlayScheduled(AudioPreset preset, double dspTime, Action<AudioEndReason> onEnded = null)
        {
            PlayRequest request = new PlayRequest { DspTime = dspTime, OnEnded = onEnded, Pinned = true };
            return PlayInternal(preset, ref request);
        }

        public AudioEventHandle Play(AudioEvent audioEvent, Action<AudioEndReason> onEnded = null)
        {
            return PlayEvent(audioEvent, Vector3.zero, null, onEnded);
        }

        public AudioEventHandle Play(AudioEvent audioEvent, Vector3 position, Action<AudioEndReason> onEnded = null)
        {
            return PlayEvent(audioEvent, position, null, onEnded);
        }

        public AudioEventHandle Play(AudioEvent audioEvent, Transform follow, Action<AudioEndReason> onEnded = null)
        {
            if (follow == null)
                return default;
            return PlayEvent(audioEvent, follow.position, follow, onEnded);
        }

        public void SetSwitch(AudioEvent audioEvent, int variant)
        {
            _switches[audioEvent] = variant;
        }

        public void StopAll(float fadeDuration = 0f, AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            _callbackHold++;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                AudioInstance instance = _active[i];
                if (allGroups || ReferenceEquals(instance.Preset.MixerGroup, group))
                    instance.Stop(fadeDuration);
            }
            _callbackHold--;
            FlushCallbacks();
        }

        public void PauseAll(AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioInstance instance = _active[i];
                if (allGroups || ReferenceEquals(instance.Preset.MixerGroup, group))
                    instance.Pause(PauseReason.Group);
            }
        }

        public void ResumeAll(AudioMixerGroup group = null)
        {
            bool allGroups = group == null;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioInstance instance = _active[i];
                if (allGroups || ReferenceEquals(instance.Preset.MixerGroup, group))
                    instance.Resume(PauseReason.Group);
            }
        }

        public void StopBus(AudioBus bus, float fadeDuration = PresetFade)
        {
            _callbackHold++;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                AudioInstance instance = _active[i];
                if (IsInBus(instance.Bus, bus))
                    instance.Stop(fadeDuration);
            }
            _callbackHold--;
            FlushCallbacks();
        }

        public void PauseBus(AudioBus bus)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                AudioInstance instance = _active[i];
                if (IsInBus(instance.Bus, bus))
                    instance.Pause(PauseReason.Group);
            }
        }

        public void ResumeBus(AudioBus bus)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                AudioInstance instance = _active[i];
                if (IsInBus(instance.Bus, bus))
                    instance.Resume(PauseReason.Group);
            }
        }

        internal AudioHandle PlayPinned(AudioPreset preset, double dspTime, float fadeInDuration, bool playOnce)
        {
            PlayRequest request = new PlayRequest { DspTime = dspTime, FadeIn = fadeInDuration, Pinned = true, PlayOnce = playOnce };
            return PlayInternal(preset, ref request);
        }

        internal void SetSuspended(bool suspended)
        {
            _suspended = suspended;
        }

        internal void Tick(float deltaTime)
        {
            if (_disposed) return;
            TickMarker.Begin();
            double dspTime = AudioSettings.dspTime;
            for (int i = _draining.Count - 1; i >= 0; i--)
            {
                AudioVoice voice = _draining[i];
                if (dspTime < voice.DrainEndDspTime) continue;
                _draining.RemoveAt(i);
                voice.Reset();
                _freeVoices.Push(voice);
            }
            bool listenerPaused = AudioListener.pause;
            bool suspended = _suspended;
#if UNITY_EDITOR
            suspended |= UnityEditor.EditorApplication.isPaused;
#endif
            int frame = Time.frameCount;
            RefreshListener();
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                AudioInstance instance = _active[i];
                if (instance.Tick(deltaTime, dspTime, listenerPaused, suspended, frame, out AudioEndReason reason))
                    End(instance, reason);
            }
            EvaluateVirtualization(deltaTime);
            TickDucking(deltaTime);
            TickMarker.End();
            FlushCallbacks();
            Ticked?.Invoke();
        }

        internal void Release(AudioInstance instance, AudioEndReason reason)
        {
            End(instance, reason);
            FlushCallbacks();
        }

        internal void HandleRootDestroyed()
        {
            if (_disposed) return;
            Invalidate();
        }

        private AudioEventHandle PlayEvent(AudioEvent audioEvent, Vector3 position, Transform follow, Action<AudioEndReason> onEnded)
        {
            if (_disposed || audioEvent == null)
                return default;
            int variant = 0;
            if (_switches.Count > 0)
                _switches.TryGetValue(audioEvent, out variant);
            int layerCount = audioEvent.GetLayerCount(variant);
            AudioEventHandle handle = default;
            for (int i = 0; i < layerCount; i++)
            {
                PlayRequest request = new PlayRequest { Position = position, Follow = follow, FadeIn = PresetFade };
                request.Delay = audioEvent.GetLayerDelay(variant, i);
                if (i == 0)
                    request.OnEnded = onEnded;
                handle.Set(i, PlayInternal(audioEvent.GetLayerPreset(variant, i), ref request));
            }
            return handle;
        }

        private void Invalidate()
        {
            _disposed = true;
            for (int i = 0; i < _active.Count; i++)
                _active[i].Discard();
            _active.Clear();
            _freeInstances.Clear();
            _freeVoices.Clear();
            _draining.Clear();
            _ended.Clear();
            _duckers.Clear();
            _concurrency.Clear();
            _buses.Clear();
            _parameters.Clear();
            _switches.Clear();
            _realCount = 0;
            _virtualCount = 0;
            Ticked = null;
        }
    }
}
