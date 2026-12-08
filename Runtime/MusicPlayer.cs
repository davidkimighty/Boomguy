using System;
using UnityEngine;

namespace Boomguy
{
    public class MusicPlayer
    {
        private const double ScheduleLeadTime = 0.1d;
        private const string IntroClipRequiredMessage = "The intro preset must use an AudioClip so its length is known.";

        private readonly AudioPlayer _player;
        private AudioHandle _intro;
        private AudioHandle _current;
        private AudioPreset _currentTrack;

        public MusicPlayer(AudioPlayer player)
        {
            _player = player;
        }

        public AudioHandle Current => _current;
        public AudioPreset CurrentTrack => _current.IsValid ? _currentTrack : null;

        public AudioHandle Play(AudioPreset track, float crossfadeDuration = 0f)
        {
            if (track == _currentTrack && _current.IsValid)
                return _current;
            StopTracks(crossfadeDuration);
            _currentTrack = track;
            _current = _player.Play(track, crossfadeDuration);
            return _current;
        }

        public AudioHandle PlayWithIntro(AudioPreset intro, AudioPreset loop, float crossfadeDuration = 0f)
        {
            if (intro.Resource is not AudioClip introClip)
                throw new ArgumentException(IntroClipRequiredMessage, nameof(intro));
            StopTracks(crossfadeDuration);
            double startTime = AudioSettings.dspTime + ScheduleLeadTime;
            double introLength = (double)introClip.samples / introClip.frequency;
            _intro = _player.PlayScheduled(intro, startTime);
            _current = _player.PlayScheduled(loop, startTime + introLength);
            _currentTrack = loop;
            return _current;
        }

        public void Stop(float fadeDuration = 0f)
        {
            StopTracks(fadeDuration);
            _currentTrack = null;
        }

        public void Pause()
        {
            _intro.Pause();
            _current.Pause();
        }

        public void Resume()
        {
            _intro.Resume();
            _current.Resume();
        }

        private void StopTracks(float fadeDuration)
        {
            _intro.Stop(fadeDuration);
            _current.Stop(fadeDuration);
            _intro = default;
            _current = default;
        }
    }
}
