using System;
using UnityEngine;

namespace Boomguy
{
    public sealed class MusicPlayer : IDisposable
    {
        private struct Request
        {
            internal AudioPreset Intro;
            internal AudioPreset Loop;
            internal MusicTrack Track;
            internal MusicSync Sync;
            internal double Boundary;
            internal double Deadline;
            internal float Crossfade;
            internal bool PlayOnce;
        }

        private const double ScheduleLeadTime = 0.1d;
        private const double PlaylistLeadTime = 1d;
        private const double PreloadTimeout = 2d;
        private const double SecondsPerMinute = 60d;
        private const int PlaylistEnded = -1;
        private const string IntroClipRequiredMessage = "The intro preset must use an AudioClip so its length is known.";

        private readonly AudioPlayer _player;
        private readonly AudioHandle[] _stems = new AudioHandle[MusicTrack.MaxStems];
        private readonly Action _onTicked;
        private AudioHandle _intro;
        private AudioHandle _current;
        private AudioPreset _currentPreset;
        private MusicTrack _currentTrack;
        private MusicTrack[] _playlist;
        private AudioRandom _random;
        private Request _pending;
        private double _originDspTime;
        private double _beatDuration;
        private double _barDuration;
        private double _nextTrackDspTime;
        private double _pausedDspTime;
        private int _playlistIndex;
        private bool _playlistShuffle;
        private bool _playlistLoop;
        private bool _hasPending;
        private bool _paused;

        public MusicPlayer(AudioPlayer player)
        {
            _player = player;
            _random = new AudioRandom((uint)Environment.TickCount);
            _onTicked = OnTicked;
            _player.Ticked += _onTicked;
        }

        public AudioHandle Current => _current;
        public AudioPreset CurrentTrack => _current.IsValid ? _currentPreset : null;
        public MusicTrack CurrentMusicTrack => _current.IsValid ? _currentTrack : null;
        public bool IsPaused => _paused;

        public void Dispose()
        {
            _player.Ticked -= _onTicked;
            _playlist = null;
            _hasPending = false;
        }

        public AudioHandle Play(AudioPreset track, float crossfadeDuration = 0f)
        {
            if (track == _currentPreset && _current.IsValid && !_hasPending)
                return _current;
            StopTracks(crossfadeDuration);
            ClearSchedule();
            _currentPreset = track;
            _current = _player.Play(track, crossfadeDuration);
            _originDspTime = AudioSettings.dspTime;
            return _current;
        }

        public AudioHandle PlayWithIntro(AudioPreset intro, AudioPreset loop, float crossfadeDuration = 0f)
        {
            if (intro.Resource is not AudioClip)
                throw new ArgumentException(IntroClipRequiredMessage, nameof(intro));
            _playlist = null;
            return Submit(new Request { Intro = intro, Loop = loop, Crossfade = crossfadeDuration });
        }

        public AudioHandle Play(MusicTrack track, MusicSync sync = MusicSync.Immediate, float crossfadeDuration = 0f)
        {
            if (_hasPending && ReferenceEquals(_pending.Track, track))
                return _current;
            if (!_hasPending && ReferenceEquals(_currentTrack, track) && _current.IsValid)
                return _current;
            _playlist = null;
            return Submit(new Request { Intro = track.Intro, Loop = track.Loop, Track = track, Sync = sync, Crossfade = crossfadeDuration });
        }

        public AudioHandle PlayPlaylist(MusicTrack[] tracks, bool shuffle = false, bool loop = true, float crossfadeDuration = 0f)
        {
            if (tracks == null || tracks.Length == 0)
                return default;
            _playlist = tracks;
            _playlistShuffle = shuffle;
            _playlistLoop = loop;
            _playlistIndex = shuffle ? _random.Range(tracks.Length) : 0;
            MusicTrack first = tracks[_playlistIndex];
            return Submit(new Request { Intro = first.Intro, Loop = first.Loop, Track = first, Crossfade = crossfadeDuration, PlayOnce = true });
        }

        public AudioHandle PlayStinger(AudioPreset stinger, MusicSync sync = MusicSync.Immediate)
        {
            if (sync == MusicSync.Immediate || !_current.IsValid || _barDuration <= 0d)
                return _player.Play(stinger);
            return _player.PlayScheduled(stinger, NextBoundary(AudioSettings.dspTime + ScheduleLeadTime, sync));
        }

        public AudioHandle GetStem(int index)
        {
            return _stems[index];
        }

        public void SetStemVolume(int index, float value01, float fadeDuration = 0f)
        {
            _stems[index].FadeTo(value01, fadeDuration);
        }

        public void Stop(float fadeDuration = 0f)
        {
            StopTracks(fadeDuration);
            ClearSchedule();
            _currentPreset = null;
        }

        public void Pause()
        {
            if (_paused) return;
            _paused = true;
            _pausedDspTime = AudioSettings.dspTime;
            _intro.Pause();
            _current.Pause();
            for (int i = 0; i < _stems.Length; i++)
                _stems[i].Pause();
        }

        public void Resume()
        {
            if (!_paused) return;
            _paused = false;
            double pausedFor = AudioSettings.dspTime - _pausedDspTime;
            _originDspTime += pausedFor;
            if (_nextTrackDspTime > 0d)
                _nextTrackDspTime += pausedFor;
            _intro.Resume();
            _current.Resume();
            for (int i = 0; i < _stems.Length; i++)
                _stems[i].Resume();
        }

        private AudioHandle Submit(Request request)
        {
            _pending = request;
            _hasPending = true;
            Preload(request.Intro, request.Loop, request.Track);
            if (IsLoaded(request.Intro, request.Loop, request.Track))
                Start();
            else
                _pending.Deadline = Time.unscaledTimeAsDouble + PreloadTimeout;
            return _current;
        }

        private void OnTicked()
        {
            if (_hasPending)
            {
                if (IsLoaded(_pending.Intro, _pending.Loop, _pending.Track) || Time.unscaledTimeAsDouble >= _pending.Deadline)
                    Start();
                return;
            }
            if (_playlist == null || _paused || _nextTrackDspTime <= 0d) return;
            if (AudioSettings.dspTime < _nextTrackDspTime - PlaylistLeadTime) return;
            int nextIndex = NextPlaylistIndex();
            if (nextIndex == PlaylistEnded)
            {
                _playlist = null;
                return;
            }
            _playlistIndex = nextIndex;
            MusicTrack next = _playlist[nextIndex];
            _pending = new Request { Intro = next.Intro, Loop = next.Loop, Track = next, Boundary = _nextTrackDspTime, PlayOnce = true };
            _hasPending = true;
            Start();
        }

        private void Start()
        {
            Request request = _pending;
            _pending = default;
            _hasPending = false;
            double earliest = AudioSettings.dspTime + ScheduleLeadTime;
            bool synced = request.Sync != MusicSync.Immediate && _current.IsValid && _barDuration > 0d;
            bool cut = synced || request.Boundary > 0d;
            double boundary = earliest;
            if (request.Boundary > 0d)
                boundary = request.Boundary;
            else if (synced)
                boundary = NextBoundary(earliest, request.Sync);
            if (cut)
                EndTracksAt(boundary);
            else
                StopTracks(request.Crossfade);
            _intro = default;
            float fadeIn = cut ? 0f : request.Crossfade;
            double loopStart = boundary;
            AudioPreset intro = request.Intro;
            if (intro != null)
            {
                _intro = _player.PlayPinned(intro, boundary, fadeIn, true);
                AudioInstance introInstance = _intro.Instance;
                AudioClip introClip = intro.Clip;
                if (introInstance != null && introClip != null)
                {
                    loopStart = boundary + (double)introClip.samples / introClip.frequency / introInstance.Pitch;
                    fadeIn = 0f;
                }
            }
            _current = _player.PlayPinned(request.Loop, loopStart, fadeIn, request.PlayOnce);
            AudioInstance loopInstance = _current.Instance;
            double pitch = loopInstance != null ? loopInstance.Pitch : 1d;
            MusicTrack track = request.Track;
            int stemCount = track != null ? track.StemCount : 0;
            for (int i = 0; i < _stems.Length; i++)
                _stems[i] = i < stemCount ? _player.PlayPinned(track.GetStem(i), loopStart, fadeIn, request.PlayOnce) : default;
            _currentTrack = track;
            _currentPreset = request.Loop;
            _originDspTime = boundary;
            _beatDuration = track != null && track.BeatsPerMinute > 0f ? SecondsPerMinute / track.BeatsPerMinute / pitch : 0d;
            _barDuration = track != null ? _beatDuration * track.BeatsPerBar : 0d;
            _nextTrackDspTime = 0d;
            if (_playlist == null) return;
            AudioClip loopClip = request.Loop.Clip;
            if (loopClip != null)
                _nextTrackDspTime = loopStart + (double)loopClip.samples / loopClip.frequency / pitch;
            int nextIndex = NextPlaylistIndex();
            if (nextIndex == PlaylistEnded) return;
            MusicTrack next = _playlist[nextIndex];
            Preload(next.Intro, next.Loop, next);
        }

        private int NextPlaylistIndex()
        {
            int count = _playlist.Length;
            if (_playlistShuffle && count > 1)
                return (_playlistIndex + 1 + _random.Range(count - 1)) % count;
            int next = _playlistIndex + 1;
            if (next < count)
                return next;
            return _playlistLoop ? 0 : PlaylistEnded;
        }

        private double NextBoundary(double earliest, MusicSync sync)
        {
            double unit = sync == MusicSync.NextBeat ? _beatDuration : _barDuration;
            if (unit <= 0d)
                return earliest;
            return _originDspTime + Math.Ceiling((earliest - _originDspTime) / unit) * unit;
        }

        private void Preload(AudioPreset intro, AudioPreset loop, MusicTrack track)
        {
            if (intro != null)
                _player.Preload(intro);
            if (loop != null)
                _player.Preload(loop);
            int stemCount = track != null ? track.StemCount : 0;
            for (int i = 0; i < stemCount; i++)
                _player.Preload(track.GetStem(i));
        }

        private bool IsLoaded(AudioPreset intro, AudioPreset loop, MusicTrack track)
        {
            if (!IsLoaded(intro) || !IsLoaded(loop))
                return false;
            int stemCount = track != null ? track.StemCount : 0;
            for (int i = 0; i < stemCount; i++)
            {
                if (!IsLoaded(track.GetStem(i)))
                    return false;
            }
            return true;
        }

        private bool IsLoaded(AudioPreset preset)
        {
            if (preset == null)
                return true;
            AudioClip clip = preset.Clip;
            return clip == null || clip.loadState != AudioDataLoadState.Loading;
        }

        private void EndTracksAt(double dspTime)
        {
            _intro.Instance?.StopScheduled(dspTime);
            _current.Instance?.StopScheduled(dspTime);
            for (int i = 0; i < _stems.Length; i++)
                _stems[i].Instance?.StopScheduled(dspTime);
        }

        private void StopTracks(float fadeDuration)
        {
            _intro.Stop(fadeDuration);
            _current.Stop(fadeDuration);
            _intro = default;
            _current = default;
            for (int i = 0; i < _stems.Length; i++)
            {
                _stems[i].Stop(fadeDuration);
                _stems[i] = default;
            }
        }

        private void ClearSchedule()
        {
            _playlist = null;
            _pending = default;
            _hasPending = false;
            _currentTrack = null;
            _nextTrackDspTime = 0d;
            _beatDuration = 0d;
            _barDuration = 0d;
        }
    }
}
