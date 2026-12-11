using UnityEngine;

namespace Boomguy
{
    [CreateAssetMenu(fileName = "AudioParameter", menuName = "Boomguy/Audio Parameter")]
    public sealed class AudioParameter : ScriptableObject
    {
        [SerializeField] private float _min;
        [SerializeField] private float _max = 1f;
        [SerializeField] private float _defaultValue;

        public float Min => _min;
        public float Max => _max;
        public float DefaultValue => _defaultValue;

        private void OnValidate()
        {
            _max = Mathf.Max(_max, _min);
            _defaultValue = Mathf.Clamp(_defaultValue, _min, _max);
        }

        internal float Normalize(float value)
        {
            return Mathf.InverseLerp(_min, _max, value);
        }
    }
}
