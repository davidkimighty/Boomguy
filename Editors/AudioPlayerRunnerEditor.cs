using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Boomguy
{
    [CustomEditor(typeof(AudioPlayerRunner))]
    internal sealed class AudioPlayerRunnerEditor : Editor
    {
        private const string InactiveMessage = "Active voices are listed here while an AudioPlayer is running in Play Mode.";
        private const string VoicesLabel = "Voices";
        private const string NoFollowLabel = "-";
        private const string GainFormat = "0.00";
        private const string TimeFormat = "0.0";
        private const float StateWidth = 64f;
        private const float GainWidth = 40f;
        private const float TimeWidth = 80f;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            AudioPlayer player = ((AudioPlayerRunner)target).Player;
            if (!Application.isPlaying || player == null || player.IsDisposed)
            {
                EditorGUILayout.HelpBox(InactiveMessage, MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField(VoicesLabel, $"{player.ActiveVoiceCount} / {player.MaxVoices}", EditorStyles.boldLabel);
            IReadOnlyList<AudioVoice> voices = player.ActiveVoices;
            for (int i = 0; i < voices.Count; i++)
                DrawVoice(voices[i]);
        }

        private static void DrawVoice(AudioVoice voice)
        {
            AudioSource source = voice.Source;
            AudioClip clip = source.clip;
            string time = source.time.ToString(TimeFormat);
            if (clip != null)
                time = $"{time} / {clip.length.ToString(TimeFormat)}";
            Transform follow = voice.FollowTarget;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(voice.Preset, typeof(AudioPreset), false);
                EditorGUILayout.LabelField(voice.State.ToString(), GUILayout.Width(StateWidth));
                EditorGUILayout.LabelField(voice.Gain.ToString(GainFormat), GUILayout.Width(GainWidth));
                EditorGUILayout.LabelField(time, GUILayout.Width(TimeWidth));
                EditorGUILayout.LabelField(follow != null ? follow.name : NoFollowLabel);
            }
        }
    }
}
