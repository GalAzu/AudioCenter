using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>Writes down what plays and when, so the whole session can be laid out in REAPER.</summary>
    internal static class SpottingRecorder
    {
        public static readonly List<ReaperLink.Spotted> Heard = new List<ReaperLink.Spotted>();
        public static bool Recording { get; private set; }
        static AudioRunner runner;
        static int read;
        static double began;

        public static void Start()
        {
            Stop();
            Heard.Clear();
            runner = null;
            Recording = true;
            EditorApplication.update += Read;
        }

        public static void Stop()
        {
            if (Recording) Read();
            Recording = false;
            EditorApplication.update -= Read;
        }

        static void Read()
        {
            var now = GameAudio.RunnerOrNull;
            if (now == null) { if (runner is not null) { Recording = false; EditorApplication.update -= Read; } return; }
            if (runner != now) { runner = now; read = now.RecordCount; began = Time.unscaledTimeAsDouble; }
            read = Mathf.Max(read, now.RecordCount - now.Records.Length);
            for (; read < now.RecordCount; read++)
            {
                var r = now.Records[read % now.Records.Length];
                if (r.sound == null || r.result != PlayResult.Played && r.result != PlayResult.PlayedAfterSteal) continue;
                string path = r.clip == null ? "" : AssetDatabase.GetAssetPath(r.clip);
                Heard.Add(new ReaperLink.Spotted
                {
                    time = System.Math.Max(0, r.time - began), name = r.sound.name, bus = r.sound.bus == null ? "" : r.sound.bus.name,
                    clip = path.Length == 0 ? "" : Path.GetFullPath(path).Replace('\\', '/')
                });
            }
        }
    }
}
