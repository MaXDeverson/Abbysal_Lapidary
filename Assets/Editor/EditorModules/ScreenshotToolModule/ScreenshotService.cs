using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.ScreenshotTool
{
    /// <summary>
    /// Takes the screenshots. A shot is a small routine driven by the editor's update loop: changing the Game view's
    /// resolution takes a few frames to show up, so the routine waits for each size before it reads the image.
    /// </summary>
    internal static class ScreenshotService
    {
        // After a resize the Game view needs the new render texture and, in Play Mode, a rebuilt UI layout.
        private const int SettleTicks = 3;
        private const double SettleSeconds = 0.3;
        private const double TimeoutSeconds = 5.0;
        private const double CooldownSeconds = 0.5;

        private static IEnumerator _routine;
        private static double _finishedAt = double.NegativeInfinity;

        public static event Action Changed;

        public static bool IsBusy => _routine != null;

        /// <summary>True for a moment after a shot, so a held hotkey does not fire a second batch.</summary>
        public static bool IsCoolingDown => EditorApplication.timeSinceStartup - _finishedAt < CooldownSeconds;

        public static string Progress { get; private set; } = string.Empty;
        public static string LastMessage { get; private set; } = string.Empty;
        public static MessageType LastMessageType { get; private set; } = MessageType.None;

        /// <summary>Starts a shot of whatever the settings say (Game or Scene). Does nothing while one is running.</summary>
        public static void Shoot()
        {
            if (IsBusy)
                return;

            ScreenshotToolSettings settings = ScreenshotToolSettings.Instance;
            _routine = settings.source == ScreenshotSource.Game ? ShootGame(settings) : ShootScene(settings);

            AssemblyReloadEvents.beforeAssemblyReload += Abort;
            EditorApplication.update += Tick;
            Progress = "Shooting...";
            Changed?.Invoke();
        }

        /// <summary>Creates a subfolder in the screenshot folder for every resolution in the list.</summary>
        public static void GenerateResolutionFolders(ScreenshotToolSettings settings)
        {
            string root = settings.OutputFolderFullPath;
            int created = 0;
            int existing = 0;

            try
            {
                Directory.CreateDirectory(root);
                foreach (ScreenshotResolution resolution in settings.resolutions)
                {
                    if (!resolution.IsValid)
                        continue;

                    string folder = Path.Combine(root, resolution.FolderName());
                    if (Directory.Exists(folder))
                    {
                        existing++;
                        continue;
                    }

                    Directory.CreateDirectory(folder);
                    created++;
                }
            }
            catch (Exception exception)
            {
                Report(MessageType.Error, $"Could not create the folders in {root}: {exception.Message}");
                return;
            }

            Report(MessageType.Info, $"Resolution folders in {root}: {created} created, {existing} already there.");
        }

        private static IEnumerator ShootGame(ScreenshotToolSettings settings)
        {
            if (!GameViewAccess.TryAcquire(out GameViewAccess view, out string error))
            {
                Report(MessageType.Error, $"Cannot use the Game view: {error}.");
                yield break;
            }

            string root = settings.OutputFolderFullPath;
            var targets = settings.ActiveResolutions();
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            EditorWindow previousFocus = EditorWindow.focusedWindow;
            int originalIndex = view.SelectedIndex;
            int saved = 0;
            string failure = null;

            // With no resolution in the list, the Game view is shot at whatever size it has.
            int shots = Math.Max(1, targets.Count);
            bool withoutUI = settings.duplicateWithoutUI;
            int expectedFiles = withoutUI ? shots * 2 : shots;
            var capture = new GameCapture();
            var hiddenUI = new CanvasHider();

            try
            {
                Directory.CreateDirectory(root);

                for (int i = 0; i < shots && failure == null; i++)
                {
                    ScreenshotResolution target = targets.Count > 0 ? targets[i] : null;
                    Progress = target == null ? "Shooting the Game view..." : $"Shooting {target.width}x{target.height} ({i + 1}/{shots})...";
                    Changed?.Invoke();

                    if (target != null)
                        view.SelectTemporarySize(target.width, target.height);

                    string folder = FolderFor(root, target);

                    for (IEnumerator wait = WaitForGameImage(view, target, capture); wait.MoveNext();)
                        yield return null;
                    if (capture.Failure != null)
                    {
                        failure = capture.Failure;
                        break;
                    }

                    SaveGameImage(capture.Image, folder, $"Game_{stamp}_{capture.Image.width}x{capture.Image.height}.png");
                    saved++;

                    if (!withoutUI)
                        continue;

                    hiddenUI.Hide();
                    try
                    {
                        for (IEnumerator wait = WaitForGameImage(view, target, capture); wait.MoveNext();)
                            yield return null;
                        if (capture.Failure != null)
                        {
                            failure = capture.Failure;
                            break;
                        }

                        SaveGameImage(capture.Image, folder, $"Game_{stamp}_{capture.Image.width}x{capture.Image.height}_NoUI.png");
                        saved++;
                    }
                    finally
                    {
                        hiddenUI.Restore();
                    }
                }
            }
            finally
            {
                hiddenUI.Restore();
                view.Restore(originalIndex);
                if (previousFocus != null && previousFocus != view.Window)
                    previousFocus.Focus();
            }

            ReportResult(saved, expectedFiles, root, failure);
        }

        /// <summary>Repaints the Game view until it shows a settled image of the expected size (or gives up).</summary>
        private static IEnumerator WaitForGameImage(GameViewAccess view, ScreenshotResolution target, GameCapture capture)
        {
            capture.Image = null;
            capture.Failure = null;

            double start = EditorApplication.timeSinceStartup;
            int ticks = 0;

            while (true)
            {
                view.Repaint();
                yield return null;
                ticks++;

                RenderTexture rendered = view.TargetTexture;
                Vector2Int expected = target != null ? new Vector2Int(target.width, target.height) : view.TargetRenderSize;
                double waited = EditorApplication.timeSinceStartup - start;

                if (rendered != null && rendered.width == expected.x && rendered.height == expected.y
                    && ticks >= SettleTicks && waited >= SettleSeconds)
                {
                    capture.Image = rendered;
                    yield break;
                }

                if (waited > TimeoutSeconds)
                {
                    capture.Failure = $"the Game view did not switch to {expected.x}x{expected.y}; keep the Game view visible while shooting";
                    yield break;
                }
            }
        }

        private static void SaveGameImage(RenderTexture image, string folder, string fileName)
        {
            // The Game view keeps its image upside down on graphics APIs where texture rows start at the top.
            ScreenshotWriter.SavePng(image, ScreenshotWriter.UniquePath(folder, fileName), SystemInfo.graphicsUVStartsAtTop);
        }

        private sealed class GameCapture
        {
            public RenderTexture Image;
            public string Failure;
        }

        /// <summary>
        /// Turns off every enabled Canvas in the loaded scenes (screen-space and world-space) and turns exactly those back on.
        /// Only the components' enabled flag changes, so the scene is not marked dirty.
        /// </summary>
        private sealed class CanvasHider
        {
            private readonly List<Canvas> _hidden = new List<Canvas>();

            public void Hide()
            {
                foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!canvas.enabled)
                        continue;

                    canvas.enabled = false;
                    _hidden.Add(canvas);
                }
            }

            public void Restore()
            {
                foreach (Canvas canvas in _hidden)
                {
                    if (canvas != null)
                        canvas.enabled = true;
                }

                _hidden.Clear();
            }
        }

        private static IEnumerator ShootScene(ScreenshotToolSettings settings)
        {
            // Leave the GUI event that started the shot (a button or the hotkey) before rendering a camera.
            yield return null;

            SceneView view = SceneView.lastActiveSceneView;
            if (view == null && SceneView.sceneViews.Count > 0)
                view = (SceneView)SceneView.sceneViews[0];

            if (view == null || view.camera == null)
            {
                Report(MessageType.Error, "No Scene view is open.");
                yield break;
            }

            Camera camera = view.camera;
            int width = camera.pixelWidth;
            int height = camera.pixelHeight;
            if (width < 1 || height < 1)
            {
                Report(MessageType.Error, "The Scene view has no visible area to shoot.");
                yield break;
            }

            string root = settings.OutputFolderFullPath;
            // No multisampling here: URP cannot resolve a multisampled target for the Scene view's camera and renders black.
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousTarget = camera.targetTexture;
            bool withoutUI = settings.duplicateWithoutUI;
            var hiddenUI = new CanvasHider();

            try
            {
                Directory.CreateDirectory(root);
                string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");

                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = previousTarget;
                ScreenshotWriter.SavePng(target, ScreenshotWriter.UniquePath(root, $"Scene_{stamp}_{width}x{height}.png"), false);

                if (withoutUI)
                {
                    hiddenUI.Hide();
                    camera.targetTexture = target;
                    camera.Render();
                    camera.targetTexture = previousTarget;
                    hiddenUI.Restore();
                    ScreenshotWriter.SavePng(target, ScreenshotWriter.UniquePath(root, $"Scene_{stamp}_{width}x{height}_NoUI.png"), false);
                }
            }
            finally
            {
                hiddenUI.Restore();
                camera.targetTexture = previousTarget;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            int files = withoutUI ? 2 : 1;
            ReportResult(files, files, root, null);
        }

        /// <summary>A resolution's own folder if it has been generated, otherwise the screenshot folder itself.</summary>
        private static string FolderFor(string root, ScreenshotResolution target)
        {
            if (target == null)
                return root;

            string folder = Path.Combine(root, target.FolderName());
            return Directory.Exists(folder) ? folder : root;
        }

        private static void ReportResult(int saved, int expected, string root, string failure)
        {
            if (failure != null)
                Report(MessageType.Error, $"Saved {saved} of {expected}, then stopped: {failure}.");
            else
                Report(MessageType.Info, saved == 1 ? $"Saved 1 screenshot to {root}" : $"Saved {saved} screenshots to {root}");
        }

        private static void Report(MessageType type, string message)
        {
            LastMessageType = type;
            LastMessage = message;

            if (type == MessageType.Error)
                Debug.LogError($"[ScreenshotTool] {message}");
            else
                Debug.Log($"[ScreenshotTool] {message}");

            Changed?.Invoke();
        }

        private static void Tick()
        {
            try
            {
                if (_routine.MoveNext())
                    return;
            }
            catch (Exception exception)
            {
                // The routine's finally blocks have already put the Game view back.
                Report(MessageType.Error, $"Screenshot failed: {exception.Message}");
                Debug.LogException(exception);
            }

            Finish();
        }

        /// <summary>Stops a running shot and restores the Game view (before a script reload throws the routine away).</summary>
        private static void Abort()
        {
            (_routine as IDisposable)?.Dispose();
            Finish();
        }

        private static void Finish()
        {
            _routine = null;
            _finishedAt = EditorApplication.timeSinceStartup;
            Progress = string.Empty;
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= Abort;
            Changed?.Invoke();
        }
    }
}
