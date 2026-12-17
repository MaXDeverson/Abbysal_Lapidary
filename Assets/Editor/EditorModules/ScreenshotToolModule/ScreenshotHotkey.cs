using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Game.ScreenshotTool
{
    /// <summary>
    /// Listens for the shoot hotkey in every editor window, also while the Screenshot Tool is closed. The shortcut
    /// system only knows keys fixed in code, and this one is chosen in the tool, so the editor's global event hook is used.
    /// </summary>
    [InitializeOnLoad]
    internal static class ScreenshotHotkey
    {
        /// <summary>Set by the tool window while it waits for the key to bind, so that key does not shoot.</summary>
        public static bool Capturing;

        static ScreenshotHotkey()
        {
            FieldInfo hook = typeof(EditorApplication).GetField("globalEventHandler", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (hook == null)
            {
                Debug.LogWarning("[ScreenshotTool] This Unity version has no global event hook, so the shoot hotkey is off. The Shoot button still works.");
                return;
            }

            var handler = (EditorApplication.CallbackFunction)hook.GetValue(null);
            handler -= OnGlobalEvent;
            handler += OnGlobalEvent;
            hook.SetValue(null, handler);

            // An earlier shot that was cut short (editor closed or crashed) may have left its size in the Game view's list.
            EditorApplication.delayCall += GameViewAccess.RemoveLeftovers;
        }

        private static void OnGlobalEvent()
        {
            Event e = Event.current;
            if (e == null || e.type != EventType.KeyDown || Capturing)
                return;

            ScreenshotToolSettings settings = ScreenshotToolSettings.Existing;
            if (settings == null || !settings.MatchesHotkey(e))
                return;

            // A key typed into a text field is text, not a command.
            if (EditorGUIUtility.editingTextField)
                return;

            e.Use();
            if (!ScreenshotService.IsBusy && !ScreenshotService.IsCoolingDown)
                ScreenshotService.Shoot();
        }
    }
}
