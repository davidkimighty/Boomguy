using System;
using UnityEngine;

namespace Boomguy
{
    public sealed partial class AudioPlayer
    {
        private AudioHandle PlayInternal(AudioPreset preset, ref PlayRequest request)
        {
            if (_disposed || preset == null || preset.Resource == null)
                return default;
            PlayMarker.Begin();
            AudioHandle handle = PlayCore(preset, ref request);
            PlayMarker.End();
            FlushCallbacks();
            return handle;
        }

        private AudioHandle PlayCore(AudioPreset preset, ref PlayRequest request)
        {
            _stats.Plays++;
            preset.GetConcurrency(out UnityEngine.Object key, out int maxInstances, out VoiceStealMode stealMode, out float minRetriggerInterval);
            ConcurrencyState concurrency = GetConcurrencyState(key);
            double now = Time.unscaledTimeAsDouble;
            if (now - concurrency.LastPlayTime < minRetriggerInterval)
            {
                _stats.RejectedByRetrigger++;
                return default;
            }
            RefreshListener();
            float audibility = preset.Volume * Attenuation(preset, request.Position);
            bool audible = audibility >= CullThreshold;
            bool virtualizes = !request.Pinned && preset.Virtualizes;
            if (!audible && !virtualizes && !preset.Loop && !request.Pinned)
            {
                _stats.Culled++;
                return default;
            }
            if (maxInstances > 0 && concurrency.Count >= maxInstances && !TryStealInstance(concurrency, stealMode, request.Position, audibility))
            {
                _stats.RejectedByLimit++;
                return default;
            }
            AudioBus presetBus = preset.Bus;
            BusState bus = presetBus != null ? GetBusState(presetBus) : null;
            bool startVirtual = !audible && virtualizes;
            AudioVoice voice = null;
            if (!startVirtual)
            {
                if (ReserveBus(bus, preset.Priority, audibility, 1f))
                    voice = AcquireVoice(preset.Priority, audibility, 1f);
                startVirtual = voice == null && virtualizes;
            }
            if (voice == null && !startVirtual)
            {
                _stats.RejectedByLimit++;
                return default;
            }
            if (_freeInstances.Count == 0 || (startVirtual && _virtualCount >= MaxVirtualVoices))
            {
                if (voice != null)
                    _freeVoices.Push(voice);
                _stats.Culled++;
                return default;
            }
            AudioInstance instance = _freeInstances.Pop();
            instance.Configure(preset, ref request, _playOrder++, concurrency, bus, ref _random);
            instance.ActiveIndex = _active.Count;
            _active.Add(instance);
            concurrency.Count++;
            concurrency.LastPlayTime = now;
            if (voice != null)
            {
                AddRealCount(bus, 1);
            }
            else
            {
                _virtualCount++;
                _stats.Virtualized++;
            }
            instance.Begin(voice);
            return new AudioHandle(instance);
        }

        private bool TryStealInstance(ConcurrencyState concurrency, VoiceStealMode stealMode, Vector3 position, float audibility)
        {
            if (stealMode == VoiceStealMode.Reject)
                return false;
            if (stealMode == VoiceStealMode.Farthest && !_hasListener)
                stealMode = VoiceStealMode.Oldest;
            AudioInstance victim = FindVictim(concurrency, null, stealMode, false, false, out float victimScore);
            if (victim == null)
                return false;
            if (victim.State != AudioInstance.InstanceState.Stopping)
            {
                if (stealMode == VoiceStealMode.Farthest && -(position - _listenerPosition).sqrMagnitude < victimScore)
                    return false;
                if (stealMode == VoiceStealMode.Quietest && audibility < victimScore)
                    return false;
            }
            _stats.Stolen++;
            End(victim, AudioEndReason.Stolen);
            return true;
        }

        private bool ReserveBus(BusState bus, int priority, float audibility, float margin)
        {
            BusState state = bus;
            for (int depth = 0; state != null && depth < AudioBus.MaxDepth; depth++)
            {
                int maxVoices = state.Bus.MaxVoices;
                if (maxVoices > 0 && state.RealCount >= maxVoices)
                {
                    AudioInstance victim = FindVictim(null, state, VoiceStealMode.Quietest, true, true, out float victimScore);
                    if (victim == null || !CanSteal(victim, victimScore, priority, audibility, margin))
                        return false;
                    Evict(victim);
                }
                state = state.Parent;
            }
            return true;
        }

        private AudioVoice AcquireVoice(int priority, float audibility, float margin)
        {
            if (_realCount >= MaxVoices)
            {
                AudioInstance victim = FindVictim(null, null, VoiceStealMode.Quietest, true, true, out float victimScore);
                if (victim == null || !CanSteal(victim, victimScore, priority, audibility, margin))
                    return null;
                Evict(victim);
            }
            if (_freeVoices.Count > 0)
                return _freeVoices.Pop();
            int last = _draining.Count - 1;
            if (last < 0) return null;
            AudioVoice voice = _draining[last];
            _draining.RemoveAt(last);
            voice.Reset();
            return voice;
        }

        private bool CanSteal(AudioInstance victim, float victimScore, int priority, float audibility, float margin)
        {
            if (victim.State == AudioInstance.InstanceState.Stopping)
                return true;
            int victimPriority = victim.Preset.Priority;
            if (victimPriority != priority)
                return victimPriority > priority;
            return victimScore <= audibility * margin;
        }

        private void Evict(AudioInstance victim)
        {
            bool canDemote = !victim.Pinned && victim.State != AudioInstance.InstanceState.Stopping && victim.Preset.Virtualizes;
            if (canDemote && _virtualCount < MaxVirtualVoices)
            {
                Demote(victim);
                return;
            }
            _stats.Stolen++;
            End(victim, AudioEndReason.Stolen);
        }

        private void Demote(AudioInstance instance)
        {
            AddRealCount(instance.Bus, -1);
            ReturnVoice(instance.Detach(), true);
            _virtualCount++;
            _stats.Virtualized++;
        }

        private void Promote(AudioInstance instance, float audibility)
        {
            int priority = instance.Preset.Priority;
            if (!ReserveBus(instance.Bus, priority, audibility, PromoteStealMargin)) return;
            AudioVoice voice = AcquireVoice(priority, audibility, PromoteStealMargin);
            if (voice == null) return;
            _virtualCount--;
            _stats.Promoted++;
            AddRealCount(instance.Bus, 1);
            instance.Attach(voice);
        }

        private void EvaluateVirtualization(float deltaTime)
        {
            int budget = Mathf.Min(_active.Count, Mathf.CeilToInt(_active.Count * deltaTime * EvaluationRate));
            for (int n = 0; n < budget; n++)
            {
                if (_active.Count == 0) return;
                if (_evaluationCursor >= _active.Count)
                    _evaluationCursor = 0;
                AudioInstance instance = _active[_evaluationCursor++];
                if (instance.Pinned || instance.IsPaused || !instance.IsStarted || instance.State != AudioInstance.InstanceState.Playing) continue;
                AudioPreset preset = instance.Preset;
                if (!preset.Virtualizes) continue;
                float audibility = instance.BaseVolume * Attenuation(preset, instance.Position);
                if (instance.IsVirtual)
                {
                    if (audibility >= PromoteThreshold)
                        Promote(instance, audibility);
                }
                else if (audibility < CullThreshold && _virtualCount < MaxVirtualVoices)
                {
                    Demote(instance);
                }
            }
        }

        private AudioInstance FindVictim(ConcurrencyState concurrency, BusState bus, VoiceStealMode stealMode, bool byPriority,
            bool realOnly, out float victimScore)
        {
            AudioInstance victim = null;
            victimScore = 0f;
            for (int i = 0; i < _active.Count; i++)
            {
                AudioInstance candidate = _active[i];
                if (realOnly && candidate.IsVirtual) continue;
                if (concurrency != null && candidate.Concurrency != concurrency) continue;
                if (bus != null && !IsInBus(candidate.Bus, bus.Bus)) continue;
                float score = Score(candidate, stealMode);
                if (victim != null && !IsPreferredVictim(candidate, score, victim, victimScore, byPriority)) continue;
                victim = candidate;
                victimScore = score;
            }
            return victim;
        }

        private float Score(AudioInstance instance, VoiceStealMode stealMode)
        {
            if (stealMode == VoiceStealMode.Farthest)
                return -(instance.Position - _listenerPosition).sqrMagnitude;
            if (stealMode == VoiceStealMode.Quietest)
                return instance.Gain * Attenuation(instance.Preset, instance.Position);
            return 0f;
        }

        private bool IsPreferredVictim(AudioInstance candidate, float candidateScore, AudioInstance current, float currentScore, bool byPriority)
        {
            bool candidateStopping = candidate.State == AudioInstance.InstanceState.Stopping;
            if (candidateStopping != (current.State == AudioInstance.InstanceState.Stopping))
                return candidateStopping;
            int candidatePriority = candidate.Preset.Priority;
            int currentPriority = current.Preset.Priority;
            if (byPriority && candidatePriority != currentPriority)
                return candidatePriority > currentPriority;
            if (candidateScore != currentScore)
                return candidateScore < currentScore;
            if (candidate.Loop != current.Loop)
                return current.Loop;
            return candidate.PlayOrder < current.PlayOrder;
        }

        private float Attenuation(AudioPreset preset, Vector3 position)
        {
            if (!_hasListener || preset.SpatialBlend <= 0f)
                return 1f;
            return preset.Attenuation(Vector3.Distance(position, _listenerPosition));
        }

        private void RefreshListener()
        {
            _hasListener = _listener != null;
            if (_hasListener)
                _listenerPosition = _listener.position;
        }

        private void End(AudioInstance instance, AudioEndReason reason)
        {
            if (instance.State == AudioInstance.InstanceState.Free) return;
            RemoveActive(instance);
            instance.Concurrency.Count--;
            BusState bus = instance.Bus;
            Action<AudioEndReason> onEnded = instance.Reset(reason, out AudioVoice voice);
            if (voice != null)
            {
                AddRealCount(bus, -1);
                ReturnVoice(voice, reason == AudioEndReason.Stopped || reason == AudioEndReason.Stolen);
            }
            else
            {
                _virtualCount--;
            }
            _freeInstances.Push(instance);
            if (onEnded != null)
                _ended.Add(new EndedCallback(onEnded, reason));
        }

        private void ReturnVoice(AudioVoice voice, bool drain)
        {
            if (drain)
            {
                voice.Drain(AudioSettings.dspTime + DrainDuration);
                _draining.Add(voice);
            }
            else
            {
                voice.Reset();
                _freeVoices.Push(voice);
            }
        }

        private void AddRealCount(BusState bus, int delta)
        {
            _realCount += delta;
            if (_realCount > _stats.PeakVoices)
                _stats.PeakVoices = _realCount;
            BusState state = bus;
            for (int depth = 0; state != null && depth < AudioBus.MaxDepth; depth++)
            {
                state.RealCount += delta;
                state = state.Parent;
            }
        }

        private void RemoveActive(AudioInstance instance)
        {
            int index = instance.ActiveIndex;
            int last = _active.Count - 1;
            AudioInstance moved = _active[last];
            _active[index] = moved;
            moved.ActiveIndex = index;
            _active.RemoveAt(last);
            instance.ActiveIndex = -1;
        }

        private void FlushCallbacks()
        {
            if (_flushing || _callbackHold > 0 || _ended.Count == 0) return;
            _flushing = true;
            try
            {
                for (int i = 0; i < _ended.Count; i++)
                    _ended[i].Callback(_ended[i].Reason);
            }
            finally
            {
                _ended.Clear();
                _flushing = false;
            }
        }
    }
}
