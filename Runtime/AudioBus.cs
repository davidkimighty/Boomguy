using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioBus", menuName = "Boomguy/Audio Bus")]
    public sealed class AudioBus : ScriptableObject
    {
        internal const int MaxDepth = 8;
        private const float DefaultDuckGain = 0.35f;
        private const float DefaultDuckAttack = 0.05f;
        private const float DefaultDuckRelease = 0.4f;

        [SerializeField] private AudioBus _parent;
        [SerializeField, Min(0)] private int _maxVoices;
        [SerializeField] private string _volumeParameter;
        [SerializeField] private AudioBus _duckTrigger;
        [SerializeField, Range(0f, 1f)] private float _duckGain = DefaultDuckGain;
        [SerializeField, Min(0f)] private float _duckAttack = DefaultDuckAttack;
        [SerializeField, Min(0f)] private float _duckRelease = DefaultDuckRelease;

        public AudioBus Parent => _parent;
        public int MaxVoices => _maxVoices;
        public string VolumeParameter => _volumeParameter;
        public AudioBus DuckTrigger => _duckTrigger;
        public float DuckGain => _duckGain;
        public float DuckAttack => _duckAttack;
        public float DuckRelease => _duckRelease;

        private void OnValidate()
        {
            AudioBus ancestor = _parent;
            for (int depth = 0; ancestor != null && depth < MaxDepth; depth++)
            {
                if (ancestor == this)
                {
                    _parent = null;
                    return;
                }
                ancestor = ancestor._parent;
            }
        }
    }
}
