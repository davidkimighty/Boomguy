using System;
using UnityEngine;

namespace Boomguy
{
    [Serializable]
    public struct AudioParameterBinding
    {
        [SerializeField] private AudioParameter _parameter;
        [SerializeField] private AudioParameterTarget _target;
        [SerializeField] private AnimationCurve _curve;

        public AudioParameter Parameter => _parameter;
        public AudioParameterTarget Target => _target;

        internal float Evaluate(float value)
        {
            return _curve.Evaluate(_parameter.Normalize(value));
        }
    }
}
