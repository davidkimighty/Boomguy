using UnityEditor;
using UnityEngine;

namespace Boomguy
{
    [CustomEditor(typeof(AudioPreset))]
    [CanEditMultipleObjects]
    internal sealed class AudioPresetEditor : Editor
    {
        private const string PreviewObjectName = "Boomguy Preview";
        private const string PreviewLabel = "Preview";
        private const string StopLabel = "Stop";
        private const string SourceLabel = "Source";
        private const string LevelLabel = "Level";
        private const string SpatialLabel = "Spatial";
        private const string MixingLabel = "Mixing";
        private const string ConcurrencyLabel = "Concurrency";
        private const string ParametersLabel = "Parameters";
        private const string GroupOverridesMessage = "Instance limit, steal mode and retrigger interval come from the concurrency group.";
        private const uint PreviewSeed = 0x2545F491u;

        private static readonly string[] SourceFields = { "_resource", "_mixerGroup", "_bus", "_loop", "_randomStartTime", "_startDelay" };
        private static readonly string[] LevelFields = { "_volume", "_volumeVariation", "_pitch", "_pitchVariation", "_panStereo", "_fadeInDuration", "_fadeOutDuration" };
        private static readonly string[] SpatialFields = { "_minDistance", "_maxDistance", "_rolloffMode" };
        private static readonly string[] SpatialDetailFields = { "_spread", "_dopplerLevel", "_reverbZoneMix", "_spatialize", "_spatializePostEffects" };
        private static readonly string[] MixingFields = { "_priority", "_ignoreListenerPause", "_bypassEffects", "_bypassListenerEffects", "_bypassReverbZones" };
        private static readonly string[] LimitFields = { "_maxInstances", "_stealMode", "_minRetriggerInterval" };

        private AudioSource _previewSource;
        private AudioRandom _previewRandom = new AudioRandom(PreviewSeed);
        private SerializedProperty _spatialBlend;
        private SerializedProperty _rolloffMode;
        private SerializedProperty _rolloffCurve;
        private SerializedProperty _concurrencyGroup;
        private SerializedProperty _virtualMode;
        private SerializedProperty _parameterBindings;

        private void OnEnable()
        {
            _spatialBlend = serializedObject.FindProperty("_spatialBlend");
            _rolloffMode = serializedObject.FindProperty("_rolloffMode");
            _rolloffCurve = serializedObject.FindProperty("_rolloffCurve");
            _concurrencyGroup = serializedObject.FindProperty("_concurrencyGroup");
            _virtualMode = serializedObject.FindProperty("_virtualMode");
            _parameterBindings = serializedObject.FindProperty("_parameterBindings");
        }

        private void OnDisable()
        {
            if (_previewSource != null)
                DestroyImmediate(_previewSource.gameObject);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawSection(SourceLabel, SourceFields);
            DrawSection(LevelLabel, LevelFields);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(SpatialLabel, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_spatialBlend);
            if (_spatialBlend.hasMultipleDifferentValues || _spatialBlend.floatValue > 0f)
            {
                DrawFields(SpatialFields);
                if (_rolloffMode.hasMultipleDifferentValues || _rolloffMode.enumValueIndex == (int)AudioRolloffMode.Custom)
                    EditorGUILayout.PropertyField(_rolloffCurve);
                DrawFields(SpatialDetailFields);
            }
            DrawSection(MixingLabel, MixingFields);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(ConcurrencyLabel, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_concurrencyGroup);
            if (_concurrencyGroup.hasMultipleDifferentValues || _concurrencyGroup.objectReferenceValue == null)
                DrawFields(LimitFields);
            else
                EditorGUILayout.HelpBox(GroupOverridesMessage, MessageType.Info);
            EditorGUILayout.PropertyField(_virtualMode);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(ParametersLabel, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_parameterBindings, true);
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(targets.Length > 1))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(PreviewLabel))
                    Preview();
                if (GUILayout.Button(StopLabel) && _previewSource != null)
                    _previewSource.Stop();
            }
        }

        private void DrawSection(string label, string[] fields)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            DrawFields(fields);
        }

        private void DrawFields(string[] fields)
        {
            for (int i = 0; i < fields.Length; i++)
                EditorGUILayout.PropertyField(serializedObject.FindProperty(fields[i]));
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
            _previewSource.volume = preset.SampleVolume(ref _previewRandom);
            _previewSource.pitch = preset.SamplePitch(ref _previewRandom);
            _previewSource.Play();
        }
    }
}
