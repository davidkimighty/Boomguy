using UnityEngine;

namespace Boomguy
{
    public struct AudioEventHandle
    {
        private AudioHandle _layer0;
        private AudioHandle _layer1;
        private AudioHandle _layer2;
        private AudioHandle _layer3;

        public bool IsValid => _layer0.IsValid || _layer1.IsValid || _layer2.IsValid || _layer3.IsValid;
        public bool IsPlaying => _layer0.IsPlaying || _layer1.IsPlaying || _layer2.IsPlaying || _layer3.IsPlaying;

        public AudioHandle GetLayer(int index)
        {
            if (index == 0)
                return _layer0;
            if (index == 1)
                return _layer1;
            if (index == 2)
                return _layer2;
            return _layer3;
        }

        public void Stop(float fadeDuration = AudioPlayer.PresetFade)
        {
            _layer0.Stop(fadeDuration);
            _layer1.Stop(fadeDuration);
            _layer2.Stop(fadeDuration);
            _layer3.Stop(fadeDuration);
        }

        public void Pause()
        {
            _layer0.Pause();
            _layer1.Pause();
            _layer2.Pause();
            _layer3.Pause();
        }

        public void Resume()
        {
            _layer0.Resume();
            _layer1.Resume();
            _layer2.Resume();
            _layer3.Resume();
        }

        public void SetVolume(float value01)
        {
            _layer0.SetVolume(value01);
            _layer1.SetVolume(value01);
            _layer2.SetVolume(value01);
            _layer3.SetVolume(value01);
        }

        public void FadeTo(float value01, float duration)
        {
            _layer0.FadeTo(value01, duration);
            _layer1.FadeTo(value01, duration);
            _layer2.FadeTo(value01, duration);
            _layer3.FadeTo(value01, duration);
        }

        public void SetPosition(Vector3 position)
        {
            _layer0.SetPosition(position);
            _layer1.SetPosition(position);
            _layer2.SetPosition(position);
            _layer3.SetPosition(position);
        }

        public void Follow(Transform target)
        {
            _layer0.Follow(target);
            _layer1.Follow(target);
            _layer2.Follow(target);
            _layer3.Follow(target);
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            _layer0.SetParameter(parameter, value);
            _layer1.SetParameter(parameter, value);
            _layer2.SetParameter(parameter, value);
            _layer3.SetParameter(parameter, value);
        }

        internal void Set(int index, AudioHandle handle)
        {
            if (index == 0)
                _layer0 = handle;
            else if (index == 1)
                _layer1 = handle;
            else if (index == 2)
                _layer2 = handle;
            else
                _layer3 = handle;
        }
    }
}
