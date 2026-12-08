using UnityEngine;

namespace Boomguy
{
    [AddComponentMenu("")]
    internal sealed class AudioPlayerRunner : MonoBehaviour
    {
        internal AudioPlayer Player { get; set; }

        private void LateUpdate()
        {
            Player?.Tick(Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            Player?.HandleRootDestroyed();
        }
    }
}
