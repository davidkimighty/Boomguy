using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Boomguy
{
    [CustomEditor(typeof(AudioPlayerRunner))]
    internal sealed class AudioPlayerRunnerEditor : Editor
    {
        private const string InactiveMessage = "Active voices are listed here while an AudioPlayer is running in Play Mode.";
        private const string NoListenerMessage = "No listener is set. Distance culling, virtualization and distance-based stealing are off until SetListener is called.";
        private const string VoicesLabel = "Voices";
        private const string VirtualLabel = "Virtual";
        private const string PeakLabel = "Peak Voices";
        private const string PlaysLabel = "Plays";
        private const string CulledLabel = "Culled";
        private const string RetriggerLabel = "Rejected By Retrigger";
        private const string LimitLabel = "Rejected By Limit";
        private const string StolenLabel = "Stolen";
        private const string VirtualizedLabel = "Virtualized";
        private const string PromotedLabel = "Promoted";
        private const string ResetLabel = "Reset Counters";
        private const string VirtualState = "Virtual";
        private const string PausedState = "Paused";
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
            if (!player.HasListener)
                EditorGUILayout.HelpBox(NoListenerMessage, MessageType.Warning);
            AudioPlayerStats stats = player.Stats;
            EditorGUILayout.LabelField(VoicesLabel, $"{player.ActiveVoiceCount} / {player.MaxVoices}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(VirtualLabel, $"{player.VirtualVoiceCount} / {player.MaxVirtualVoices}");
            EditorGUILayout.LabelField(PeakLabel, stats.PeakVoices.ToString());
            EditorGUILayout.LabelField(PlaysLabel, stats.Plays.ToString());
            EditorGUILayout.LabelField(CulledLabel, stats.Culled.ToString());
            EditorGUILayout.LabelField(RetriggerLabel, stats.RejectedByRetrigger.ToString());
            EditorGUILayout.LabelField(LimitLabel, stats.RejectedByLimit.ToString());
            EditorGUILayout.LabelField(StolenLabel, stats.Stolen.ToString());
            EditorGUILayout.LabelField(VirtualizedLabel, stats.Virtualized.ToString());
            EditorGUILayout.LabelField(PromotedLabel, stats.Promoted.ToString());
            if (GUILayout.Button(ResetLabel))
                player.ResetStats();
            EditorGUILayout.Space();
            IReadOnlyList<AudioInstance> instances = player.ActiveInstances;
            for (int i = 0; i < instances.Count; i++)
                DrawInstance(instances[i]);
        }

        private static void DrawInstance(AudioInstance instance)
        {
            AudioVoice voice = instance.Voice;
            string state = instance.State.ToString();
            if (instance.IsPaused)
                state = PausedState;
            else if (voice == null)
                state = VirtualState;
            string time = NoFollowLabel;
            if (voice != null)
            {
                AudioSource source = voice.Source;
                AudioClip clip = source.clip;
                time = source.time.ToString(TimeFormat);
                if (clip != null)
                    time = $"{time} / {clip.length.ToString(TimeFormat)}";
            }
            Transform follow = instance.FollowTarget;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(instance.Preset, typeof(AudioPreset), false);
                EditorGUILayout.LabelField(state, GUILayout.Width(StateWidth));
                EditorGUILayout.LabelField(instance.Gain.ToString(GainFormat), GUILayout.Width(GainWidth));
                EditorGUILayout.LabelField(time, GUILayout.Width(TimeWidth));
                EditorGUILayout.LabelField(follow != null ? follow.name : NoFollowLabel);
            }
        }
    }
}
