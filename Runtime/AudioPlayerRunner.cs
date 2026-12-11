using System.Collections.Generic;
using UnityEngine;

namespace Boomguy
{
    [AddComponentMenu("")]
    internal sealed class AudioPlayerRunner : MonoBehaviour
    {
#if UNITY_EDITOR
        private static readonly Color MinDistanceColor = new Color(0.3f, 0.9f, 0.5f, 0.8f);
        private static readonly Color MaxDistanceColor = new Color(0.3f, 0.6f, 1f, 0.35f);
        private static readonly Color VirtualColor = new Color(1f, 0.6f, 0.2f, 0.5f);
#endif

        private bool _paused;
        private bool _unfocused;

        internal AudioPlayer Player { get; set; }

        private void LateUpdate()
        {
            Player?.Tick(Time.unscaledDeltaTime);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            ApplySuspended();
        }

        private void OnApplicationFocus(bool focused)
        {
            _unfocused = !focused;
            ApplySuspended();
        }

        private void OnDestroy()
        {
            Player?.HandleRootDestroyed();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (Player == null || Player.IsDisposed) return;
            IReadOnlyList<AudioInstance> instances = Player.ActiveInstances;
            for (int i = 0; i < instances.Count; i++)
            {
                AudioInstance instance = instances[i];
                AudioPreset preset = instance.Preset;
                if (preset.SpatialBlend <= 0f) continue;
                Gizmos.color = instance.IsVirtual ? VirtualColor : MinDistanceColor;
                Gizmos.DrawWireSphere(instance.Position, preset.MinDistance);
                Gizmos.color = instance.IsVirtual ? VirtualColor : MaxDistanceColor;
                Gizmos.DrawWireSphere(instance.Position, preset.MaxDistance);
            }
        }
#endif

        private void ApplySuspended()
        {
            Player?.SetSuspended(_paused || (_unfocused && !Application.runInBackground));
        }
    }
}
