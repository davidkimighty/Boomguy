using System;
using UnityEngine;

namespace Boomguy
{
    internal struct PlayRequest
    {
        internal Vector3 Position;
        internal Transform Follow;
        internal Action<AudioEndReason> OnEnded;
        internal double DspTime;
        internal float FadeIn;
        internal float Delay;
        internal bool Pinned;
        internal bool PlayOnce;
    }
}
