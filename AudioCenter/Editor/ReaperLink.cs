using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AudioCenter.Editing
{
    /// <summary>REAPER on this computer: where it is, whether it is listening, and what Unity asks of it.</summary>
    internal static class ReaperLink
    {
        const string FolderKey = "AudioCenter.ReaperFolder", Mark = "-- Audio Center: listen for Unity", ListenFile = "Audio Center - Listen for Unity.lua";

        /// <summary>Scripts of earlier versions. Connect takes them out of REAPER's folder.</summary>
        static readonly string[] Retired = { "Audio Center - Make variations of selected items.lua" };

        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath).Replace('\\', '/');

        /// <summary>REAPER's resource folder. Portable installs are chosen by hand.</summary>
        public static string Folder
        {
            get
            {
                string chosen = EditorPrefs.GetString(FolderKey, "");
                if (chosen.Length > 0) return chosen;
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Application.platform switch
                {
                    RuntimePlatform.OSXEditor => home + "/Library/Application Support/REAPER",
                    RuntimePlatform.WindowsEditor => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData).Replace('\\', '/') + "/REAPER",
                    _ => home + "/.config/REAPER"
                };
            }
            set => EditorPrefs.SetString(FolderKey, value.Replace('\\', '/').TrimEnd('/'));
        }

        static string Data => Folder + "/Data/AudioCenter";
        static string Scripts => Folder + "/Scripts/AudioCenter";
        static string Startup => Folder + "/Scripts/__startup.lua";

        public static bool Found => Directory.Exists(Folder);
        public static bool Installed => File.Exists(Scripts + "/" + ListenFile);

        /// <summary>The scripts inside this package.</summary>
        static string Source => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ReaperLink).Assembly)?.resolvedPath + "/Reaper~/AudioCenter";

        public static bool NeedsUpdate => Installed && Directory.Exists(Source) && Directory.GetFiles(Source, "*.lua").Any(f =>
        {
            string there = Scripts + "/" + Path.GetFileName(f);
            return !File.Exists(there) || File.ReadAllText(there) != File.ReadAllText(f);
        });

        /// <summary>True while the listener in REAPER is running. It writes a file twice a second.</summary>
        public static bool Listening
        {
            get
            {
                var file = new FileInfo(Data + "/listening.txt");
                return file.Exists && (DateTime.UtcNow - file.LastWriteTimeUtc).TotalSeconds < 6;
            }
        }

        /// <summary>Copies the scripts and tells REAPER about this project. Returns what went wrong, or null.</summary>
        public static string Install()
        {
            if (!Found) return "REAPER's folder was not found. Start REAPER once, or choose the folder.";
            if (!Directory.Exists(Source)) return "The scripts are missing from the Audio Center package. Install the package again.";
            try
            {
                Directory.CreateDirectory(Scripts);
                foreach (string f in Directory.GetFiles(Source, "*.lua")) File.Copy(f, Scripts + "/" + Path.GetFileName(f), true);
                foreach (string f in Retired) File.Delete(Scripts + "/" + f);
                Register();
                string text = File.Exists(Startup) ? File.ReadAllText(Startup) : "";
                if (!text.Contains(Mark) && EditorUtility.DisplayDialog("Start with REAPER",
                        "Let REAPER listen for Unity every time it starts?\n\nThis adds one line to Scripts/__startup.lua in REAPER's folder. The rest of that file stays as it is.",
                        "Add the line", "Not now"))
                    File.AppendAllText(Startup, (text.Length > 0 && !text.EndsWith("\n") ? "\n" : "") +
                        $"pcall(dofile, reaper.GetResourcePath() .. \"/Scripts/AudioCenter/{ListenFile}\") {Mark}\n");
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return e.Message; }
        }

        /// <summary>Adds this Unity project to the list REAPER offers.</summary>
        public static void Register()
        {
            Directory.CreateDirectory(Data + "/requests");
            string file = Data + "/unity-projects.txt", root = ProjectRoot;
            var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();
            string mine = root + "\t" + Clean(Application.productName);
            if (lines.Contains(mine)) return;
            lines.RemoveAll(l => l.Split('\t')[0] == root);
            lines.Add(mine);
            File.WriteAllLines(file, lines);
        }

        static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        static void Ask(string text)
        {
            Directory.CreateDirectory(Data + "/requests");
            string path = $"{Data}/requests/{DateTime.UtcNow.Ticks}";
            File.WriteAllText(path + ".tmp", text);
            File.Move(path + ".tmp", path + ".tsv");
            Focus();
        }

        static void Focus()
        {
            if (Application.platform != RuntimePlatform.OSXEditor) return;
            using var open = Process.Start(new ProcessStartInfo("/usr/bin/open", "-a REAPER") { UseShellExecute = false });
        }

        /// <summary>Opens the session a clip came from, at its region.</summary>
        public static void Edit(AudioClip clip)
        {
            var origin = ReaperOrigin.Of(clip);
            if (origin == null) return;
            string session = origin.Session;
            if (!File.Exists(session))
            {
                EditorUtility.DisplayDialog("Session not found", $"{clip.name} came from this session, which is not on this computer:\n\n{session}", "OK");
                return;
            }
            if (Listening) Ask($"open\t{Clean(session)}\t{Clean(origin.region)}\n");
            else EditorUtility.OpenWithDefaultApp(session); // Opens at the place it was saved, not at the region.
        }

        public static void AskFor(IEnumerable<SoundEvent> sounds)
        {
            var text = new StringBuilder();
            foreach (var s in sounds)
                text.Append("todo\t").Append(RegionName(s.name)).Append('\t').Append(KindOf(s)).Append('\t')
                    .Append(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(s))).Append('\n');
            Ask(text.ToString());
        }

        public static void AskToSpot(IEnumerable<Spotted> heard)
        {
            var text = new StringBuilder();
            foreach (var h in heard)
                text.Append("spot\t").Append(h.time.ToString("0.000", CultureInfo.InvariantCulture)).Append('\t').Append(Clean(h.name))
                    .Append('\t').Append(Clean(h.bus)).Append('\t').Append(Clean(h.clip)).Append('\n');
            Ask(text.ToString());
        }

        static string RegionName(string asset) => Clean(asset).Trim().Replace(' ', '_').ToLowerInvariant();

        public static string KindOf(SoundEvent sound)
        {
            string bus = sound.bus == null ? "" : sound.bus.name.ToLowerInvariant();
            if (bus == "ui" || bus.Contains("interface")) return "ui";
            if (bus.Contains("dialog") || bus.Contains("voice")) return "voice";
            return bus.Contains("ambien") ? "ambience" : "effects";
        }

        internal struct Spotted { public double time; public string name, bus, clip; }
    }

    /// <summary>Where a clip came from. Kept in the clip's .meta file, so it travels with version control.</summary>
    [Serializable]
    internal sealed class ReaperOrigin
    {
        const string Prefix = "audiocenter-reaper:";

        public string rpp, region, part, name;
        /// <summary>The tempo and cues last sent, so a resend does not undo changes made in Unity.</summary>
        public string timing;

        public string Session => Path.IsPathRooted(rpp) ? rpp : Path.GetFullPath(Path.Combine(ReaperLink.ProjectRoot, rpp));

        public static ReaperOrigin Of(AudioClip clip) => clip == null ? null : At(AssetDatabase.GetAssetPath(clip));

        public static ReaperOrigin At(string path)
        {
            var importer = AssetImporter.GetAtPath(path);
            if (importer == null || importer.userData == null || !importer.userData.StartsWith(Prefix, StringComparison.Ordinal)) return null;
            try { return JsonUtility.FromJson<ReaperOrigin>(importer.userData.Substring(Prefix.Length)); }
            catch (ArgumentException) { return null; }
        }

        public string Write() => Prefix + JsonUtility.ToJson(this);
    }
}
