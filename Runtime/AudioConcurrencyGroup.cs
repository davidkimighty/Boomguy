using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioConcurrencyGroup", menuName = "Boomguy/Audio Concurrency Group")]
    public sealed class AudioConcurrencyGroup : ScriptableObject
    {
        [SerializeField, Min(0)] private int _maxInstances;
        [SerializeField] private VoiceStealMode _stealMode = VoiceStealMode.Oldest;
        [SerializeField, Min(0f)] private float _minRetriggerInterval;

        public int MaxInstances => _maxInstances;
        public VoiceStealMode StealMode => _stealMode;
        public float MinRetriggerInterval => _minRetriggerInterval;
    }
}
