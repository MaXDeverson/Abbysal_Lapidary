using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.ScreenshotTool
{
    /// <summary>Tools > ScreenshotTool: shoots the Game view (at every saved resolution) or the Scene view into a folder.</summary>
    internal sealed class ScreenshotToolWindow : EditorWindow
    {
        private const float RemoveButtonWidth = 22f;
        private const float SizeFieldWidth = 56f;

        [SerializeField] private Vector2 _scroll;

        private bool _binding;

        [MenuItem("Tools/ScreenshotTool", priority = 2)]
        public static void Open()
        {
            var window = GetWindow<ScreenshotToolWindow>();
            window.titleContent = new GUIContent("Screenshot Tool", EditorGUIUtility.IconContent("Camera Icon").image);
            window.minSize = new Vector2(380f, 320f);
            window.Show();
        }

        private void OnEnable()
        {
            ScreenshotService.Changed += Repaint;
        }

        private void OnDisable()
        {
            ScreenshotService.Changed -= Repaint;
            StopBinding();
            ScreenshotToolSettings.Existing?.Save();
        }

        private void OnLostFocus()
        {
            StopBinding();
        }

        private void OnGUI()
        {
            ScreenshotToolSettings settings = ScreenshotToolSettings.Instance;
            bool changed = false;

            if (_binding)
                HandleBinding(settings);

            changed |= DrawSourceToolbar(settings);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            changed |= DrawOutputFolder(settings);
            changed |= DrawHotkey(settings);
            changed |= DrawOptions(settings);
            if (settings.source == ScreenshotSource.Game)
                changed |= DrawResolutions(settings);
            EditorGUILayout.EndScrollView();

            DrawFooter(settings);

            if (changed)
                settings.Save();
        }

        private static bool DrawSourceToolbar(ScreenshotToolSettings settings)
        {
            ScreenshotSource before = settings.source;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Shoot from", EditorStyles.miniLabel, GUILayout.Width(66f));
                settings.source = (ScreenshotSource)GUILayout.Toolbar((int)settings.source,
                    new[] { "Game view", "Scene view" }, EditorStyles.toolbarButton);
                GUILayout.FlexibleSpace();
            }

            return before != settings.source;
        }

        private static bool DrawOutputFolder(ScreenshotToolSettings settings)
        {
            bool changed = false;
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Folder", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                string current = settings.OutputFolderFullPath;
                string typed = EditorGUILayout.DelayedTextField(current);
                if (typed != current)
                {
                    settings.SetOutputFolder(typed);
                    changed = true;
                }

                if (GUILayout.Button("Browse", GUILayout.Width(58f)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Screenshot folder", Directory.Exists(current) ? current : ScreenshotToolSettings.ProjectRoot, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        settings.SetOutputFolder(picked);
                        changed = true;
                    }
                }

                if (GUILayout.Button("Open", GUILayout.Width(48f)))
                    OpenFolder(settings.OutputFolderFullPath);
            }

            return changed;
        }

        private bool DrawHotkey(ScreenshotToolSettings settings)
        {
            bool changed = false;
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Hotkey", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                string label = _binding ? "Press a key... (Esc cancels)" : settings.HotkeyLabel();
                if (GUILayout.Button(label))
                {
                    if (_binding)
                        StopBinding();
                    else
                        StartBinding();
                }

                using (new EditorGUI.DisabledScope(settings.hotkey == KeyCode.None))
                {
                    if (GUILayout.Button("Clear", GUILayout.Width(48f)))
                    {
                        settings.SetHotkey(KeyCode.None, EventModifiers.None);
                        StopBinding();
                        changed = true;
                    }
                }
            }

            EditorGUILayout.LabelField("Works in every editor window, also with this window closed.", EditorStyles.miniLabel);
            return changed;
        }

        private static bool DrawOptions(ScreenshotToolSettings settings)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Options", EditorStyles.boldLabel);

            bool before = settings.duplicateWithoutUI;
            settings.duplicateWithoutUI = EditorGUILayout.ToggleLeft(new GUIContent("Duplicate without UI",
                "Saves every shot twice: as it is and with all UI canvases hidden (file name ends with _NoUI)."), settings.duplicateWithoutUI);

            return before != settings.duplicateWithoutUI;
        }

        private static bool DrawResolutions(ScreenshotToolSettings settings)
        {
            bool changed = false;
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Resolutions", EditorStyles.boldLabel);

            if (settings.resolutions.Count == 0)
            {
                EditorGUILayout.HelpBox("No resolutions yet: Shoot takes the Game view at its current size.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(20f);
                    GUILayout.Label("Name", EditorStyles.miniLabel);
                    GUILayout.Label("Width", EditorStyles.miniLabel, GUILayout.Width(SizeFieldWidth));
                    GUILayout.Space(12f);
                    GUILayout.Label("Height", EditorStyles.miniLabel, GUILayout.Width(SizeFieldWidth));
                    GUILayout.Space(RemoveButtonWidth + 4f);
                }
            }

            int remove = -1;
            for (int i = 0; i < settings.resolutions.Count; i++)
            {
                ScreenshotResolution resolution = settings.resolutions[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    resolution.enabled = EditorGUILayout.Toggle(resolution.enabled, GUILayout.Width(16f));
                    resolution.name = EditorGUILayout.DelayedTextField(resolution.name);
                    resolution.width = ClampSize(EditorGUILayout.DelayedIntField(resolution.width, GUILayout.Width(SizeFieldWidth)));
                    GUILayout.Label("x", GUILayout.Width(12f));
                    resolution.height = ClampSize(EditorGUILayout.DelayedIntField(resolution.height, GUILayout.Width(SizeFieldWidth)));
                    changed |= EditorGUI.EndChangeCheck();

                    if (GUILayout.Button("X", GUILayout.Width(RemoveButtonWidth)))
                        remove = i;
                }
            }

            if (remove >= 0)
            {
                settings.resolutions.RemoveAt(remove);
                changed = true;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add resolution"))
                {
                    settings.resolutions.Add(new ScreenshotResolution());
                    changed = true;
                }

                using (new EditorGUI.DisabledScope(settings.resolutions.Count == 0))
                {
                    if (GUILayout.Button(new GUIContent("Generate Resolution Folders",
                            "Creates a subfolder per resolution in the screenshot folder. Shots go into their resolution's folder when it exists.")))
                        ScreenshotService.GenerateResolutionFolders(settings);
                }
            }

            return changed;
        }

        private static void DrawFooter(ScreenshotToolSettings settings)
        {
            EditorGUILayout.Space(4f);

            if (ScreenshotService.IsBusy)
                EditorGUILayout.HelpBox(ScreenshotService.Progress, MessageType.None);
            else if (ScreenshotService.LastMessage.Length > 0)
                EditorGUILayout.HelpBox(ScreenshotService.LastMessage, ScreenshotService.LastMessageType);

            using (new EditorGUI.DisabledScope(ScreenshotService.IsBusy))
            {
                if (GUILayout.Button(ShootLabel(settings), GUILayout.Height(30f)))
                    ScreenshotService.Shoot();
            }

            EditorGUILayout.Space(4f);
        }

        private static string ShootLabel(ScreenshotToolSettings settings)
        {
            string text = "Shoot";
            if (settings.source == ScreenshotSource.Game)
            {
                int count = settings.ActiveResolutions().Count;
                if (count > 0)
                    text += count == 1 ? " (1 resolution)" : $" ({count} resolutions)";
            }

            if (settings.hotkey != KeyCode.None)
                text += $"   [{settings.HotkeyLabel()}]";

            return text;
        }

        private void StartBinding()
        {
            _binding = true;
            ScreenshotHotkey.Capturing = true;
            Repaint();
        }

        private void StopBinding()
        {
            _binding = false;
            ScreenshotHotkey.Capturing = false;
            Repaint();
        }

        private void HandleBinding(ScreenshotToolSettings settings)
        {
            Event e = Event.current;
            if (e.type != EventType.KeyDown || e.keyCode == KeyCode.None || IsModifierKey(e.keyCode))
                return;

            if (e.keyCode != KeyCode.Escape)
            {
                settings.SetHotkey(e.keyCode, e.modifiers);
                settings.Save();
            }

            e.Use();
            StopBinding();
        }

        private static bool IsModifierKey(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.LeftShift:
                case KeyCode.RightShift:
                case KeyCode.LeftControl:
                case KeyCode.RightControl:
                case KeyCode.LeftAlt:
                case KeyCode.RightAlt:
                case KeyCode.AltGr:
                case KeyCode.LeftCommand:
                case KeyCode.RightCommand:
                case KeyCode.LeftWindows:
                case KeyCode.RightWindows:
                case KeyCode.CapsLock:
                case KeyCode.Numlock:
                case KeyCode.ScrollLock:
                    return true;
                default:
                    return false;
            }
        }

        private static int ClampSize(int value)
        {
            return Mathf.Clamp(value, ScreenshotResolution.MinSize, ScreenshotResolution.MaxSize);
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Application.OpenURL(new Uri(path).AbsoluteUri);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[ScreenshotTool] Could not open {path}: {exception.Message}");
            }
        }
    }
}
