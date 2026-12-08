using UnityEditor;
using UnityEngine;

namespace Boomguy
{
    [CustomEditor(typeof(AudioPreset))]
    public class AudioPresetEditor : Editor
    {
        private const string PreviewObjectName = "Boomguy Preview";
        private const string PreviewLabel = "Preview";
        private const string StopLabel = "Stop";

        private AudioSource _previewSource;

        private void OnDisable()
        {
            if (_previewSource != null)
                DestroyImmediate(_previewSource.gameObject);
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(PreviewLabel))
                    Preview();
                if (GUILayout.Button(StopLabel) && _previewSource != null)
                    _previewSource.Stop();
            }
        }

        private void Preview()
        {
            if (_previewSource == null)
            {
                GameObject previewObject = new GameObject(PreviewObjectName) { hideFlags = HideFlags.HideAndDontSave };
                _previewSource = previewObject.AddComponent<AudioSource>();
            }
            AudioPreset preset = (AudioPreset)target;
            preset.ApplyTo(_previewSource);
            _previewSource.spatialBlend = 0f;
            _previewSource.volume = preset.SampleVolume();
            _previewSource.pitch = preset.SamplePitch();
            _previewSource.Play();
        }
    }
}
