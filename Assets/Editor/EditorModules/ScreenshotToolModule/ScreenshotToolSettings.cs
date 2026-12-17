using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.ScreenshotTool
{
    internal enum ScreenshotSource
    {
        Game,
        Scene
    }

    /// <summary>One device resolution the Game view is switched to while shooting.</summary>
    [Serializable]
    internal sealed class ScreenshotResolution
    {
        public const int MinSize = 16;
        public const int MaxSize = 8192;

        public bool enabled = true;
        public string name = string.Empty;
        public int width = 1080;
        public int height = 1920;

        public bool IsValid => width >= MinSize && width <= MaxSize && height >= MinSize && height <= MaxSize;

        /// <summary>Name of this resolution's subfolder: "1170x2532" or "iPhone 14 (1170x2532)".</summary>
        public string FolderName()
        {
            string size = $"{width}x{height}";
            string label = Sanitize(name);
            return label.Length == 0 ? size : $"{label} ({size})";
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var builder = new StringBuilder(value.Trim());
            foreach (char invalid in Path.GetInvalidFileNameChars())
                builder.Replace(invalid, '_');

            return builder.ToString().TrimEnd('.', ' ');
        }
    }

    /// <summary>
    /// Everything the Screenshot Tool remembers. Lives in its own asset, <see cref="AssetPath"/>, so the resolutions,
    /// the folder and the hotkey survive restarts and can be committed.
    /// </summary>
    internal sealed class ScreenshotToolSettings : ScriptableObject
    {
        private const string SettingsFolder = "Assets/Settings/EditorSettings";
        public const string AssetPath = SettingsFolder + "/ScreenshotToolSettings.asset";

        private const EventModifiers HotkeyModifierMask =
            EventModifiers.Control | EventModifiers.Shift | EventModifiers.Alt | EventModifiers.Command;

        public ScreenshotSource source = ScreenshotSource.Game;
        public KeyCode hotkey = KeyCode.None;
        public EventModifiers hotkeyModifiers = EventModifiers.None;

        /// <summary>Every shot is saved twice: as it is, and once more with all UI canvases hidden ("_NoUI").</summary>
        public bool duplicateWithoutUI;

        // A path inside the project is stored relative to the project folder, so the asset is not tied to one machine.
        [SerializeField] private string outputFolder = string.Empty;

        public List<ScreenshotResolution> resolutions = new List<ScreenshotResolution>();

        private static ScreenshotToolSettings _instance;

        /// <summary>The settings, created with defaults the first time they are needed.</summary>
        public static ScreenshotToolSettings Instance
        {
            get
            {
                if (_instance != null)
                    return _instance;

                _instance = Existing;
                if (_instance == null)
                    _instance = CreateAsset();

                return _instance;
            }
        }

        /// <summary>The settings if the asset exists; never creates one (safe to call on every key press).</summary>
        public static ScreenshotToolSettings Existing
        {
            get
            {
                if (_instance == null)
                    _instance = AssetDatabase.LoadAssetAtPath<ScreenshotToolSettings>(AssetPath);

                return _instance;
            }
        }

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        /// <summary>The screenshot folder as an absolute path.</summary>
        public string OutputFolderFullPath
        {
            get
            {
                if (string.IsNullOrWhiteSpace(outputFolder))
                    return DefaultOutputFolder();

                return Path.IsPathRooted(outputFolder)
                    ? Path.GetFullPath(outputFolder)
                    : Path.GetFullPath(Path.Combine(ProjectRoot, outputFolder));
            }
        }

        public void SetOutputFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                outputFolder = string.Empty;
                return;
            }

            string full = Path.GetFullPath(path);
            string root = ProjectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            outputFolder = full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                ? full.Substring(root.Length).Replace('\\', '/')
                : full;
        }

        /// <summary>Enabled resolutions with a usable size, in list order.</summary>
        public List<ScreenshotResolution> ActiveResolutions()
        {
            var result = new List<ScreenshotResolution>();
            foreach (ScreenshotResolution resolution in resolutions)
            {
                if (resolution.enabled && resolution.IsValid)
                    result.Add(resolution);
            }

            return result;
        }

        public void SetHotkey(KeyCode key, EventModifiers modifiers)
        {
            hotkey = key;
            hotkeyModifiers = key == KeyCode.None ? EventModifiers.None : modifiers & HotkeyModifierMask;
        }

        public bool MatchesHotkey(Event e)
        {
            return hotkey != KeyCode.None
                   && e.keyCode == hotkey
                   && (e.modifiers & HotkeyModifierMask) == hotkeyModifiers;
        }

        public string HotkeyLabel()
        {
            if (hotkey == KeyCode.None)
                return "None";

            var label = new StringBuilder();
            if ((hotkeyModifiers & EventModifiers.Control) != 0) label.Append("Ctrl+");
            if ((hotkeyModifiers & EventModifiers.Shift) != 0) label.Append("Shift+");
            if ((hotkeyModifiers & EventModifiers.Alt) != 0) label.Append("Alt+");
            if ((hotkeyModifiers & EventModifiers.Command) != 0) label.Append("Cmd+");
            label.Append(hotkey);
            return label.ToString();
        }

        public void Save()
        {
            if (!AssetDatabase.Contains(this))
                return;

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
        }

        private static string DefaultOutputFolder()
        {
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            string folder = string.IsNullOrEmpty(pictures)
                ? Path.Combine(ProjectRoot, "Screenshots")
                : Path.Combine(pictures, PlayerSettings.productName + " Screenshots");

            return Path.GetFullPath(folder);
        }

        private static ScreenshotToolSettings CreateAsset()
        {
            // The file is there but did not load (not imported yet): never overwrite it with defaults.
            if (File.Exists(AssetPath))
            {
                AssetDatabase.ImportAsset(AssetPath);
                var loaded = AssetDatabase.LoadAssetAtPath<ScreenshotToolSettings>(AssetPath);
                if (loaded != null)
                    return loaded;

                Debug.LogWarning($"[ScreenshotTool] Could not load {AssetPath}; using settings that are not saved.");
                return CreateInstance<ScreenshotToolSettings>();
            }

            if (!AssetDatabase.IsValidFolder(SettingsFolder))
                AssetDatabase.CreateFolder("Assets/Settings", "EditorSettings");

            var created = CreateInstance<ScreenshotToolSettings>();
            AssetDatabase.CreateAsset(created, AssetPath);
            AssetDatabase.SaveAssetIfDirty(created);
            return created;
        }
    }
}
