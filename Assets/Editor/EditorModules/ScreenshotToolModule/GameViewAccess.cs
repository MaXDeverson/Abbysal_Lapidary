using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Game.ScreenshotTool
{
    /// <summary>
    /// Reaches the Game view through reflection: Unity has no public API to change its resolution or to read the image
    /// it renders. Everything is looked up once; if a Unity version renames something, <see cref="TryAcquire"/> says so
    /// instead of throwing in the middle of a shot.
    /// </summary>
    internal sealed class GameViewAccess
    {
        /// <summary>Marks the sizes the tool adds to the Game view's list, so leftovers can be found and removed.</summary>
        private const string TempSizePrefix = "ScreenshotTool_";

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static bool _resolved;
        private static string _resolveError;

        private static Type _gameViewType;
        private static Type _sizeType;
        private static Type _sizeTypeEnum;
        private static PropertyInfo _selectedSizeIndex;
        private static PropertyInfo _targetRenderSize;
        private static MethodInfo _sizeSelectionCallback;
        private static FieldInfo _targetTexture;
        private static PropertyInfo _sizesInstance;
        private static PropertyInfo _currentGroup;
        private static PropertyInfo _baseText;
        private static MethodInfo _totalCount;
        private static MethodInfo _getSize;
        private static MethodInfo _addCustomSize;
        private static MethodInfo _removeCustomSize;

        private bool _sizeChanged;

        private GameViewAccess(EditorWindow window)
        {
            Window = window;
        }

        public EditorWindow Window { get; }

        public int SelectedIndex => (int)_selectedSizeIndex.GetValue(Window);

        public void Repaint()
        {
            Window.Repaint();
        }

        /// <summary>The image the Game view rendered last. Its size lags behind a size change until the view repaints.</summary>
        public RenderTexture TargetTexture => (RenderTexture)_targetTexture.GetValue(Window);

        /// <summary>The resolution the Game view renders at right now (for Free Aspect, the size of the window).</summary>
        public Vector2Int TargetRenderSize
        {
            get
            {
                var size = (Vector2)_targetRenderSize.GetValue(Window);
                return new Vector2Int(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
            }
        }

        /// <summary>Finds the Game view, opening one if there is none, and brings it to the front so it keeps rendering.</summary>
        public static bool TryAcquire(out GameViewAccess access, out string error)
        {
            access = null;
            if (!Resolve(out error))
                return false;

            EditorWindow window = null;
            foreach (UnityEngine.Object candidate in Resources.FindObjectsOfTypeAll(_gameViewType))
            {
                window = (EditorWindow)candidate;
                break;
            }

            if (window == null)
                window = EditorWindow.GetWindow(_gameViewType);

            window.Show();
            window.Focus();
            access = new GameViewAccess(window);
            return true;
        }

        /// <summary>Switches the Game view to a fixed resolution by adding a temporary entry to its size list.</summary>
        public void SelectTemporarySize(int width, int height)
        {
            object group = CurrentGroup();

            // Remove first: dropping an entry below the selected one would shift the selection onto the wrong size.
            RemoveTemporarySizes(group);

            object size = Activator.CreateInstance(_sizeType, Enum.Parse(_sizeTypeEnum, "FixedResolution"), width, height,
                $"{TempSizePrefix}{width}x{height}");
            _addCustomSize.Invoke(group, new[] { size });

            _sizeChanged = true;
            Select((int)_totalCount.Invoke(group, null) - 1);
        }

        /// <summary>Puts the Game view back on the size it had and removes the tool's temporary entries.</summary>
        public void Restore(int originalIndex)
        {
            if (Window == null)
                return;

            object group = CurrentGroup();
            if (_sizeChanged)
            {
                int total = (int)_totalCount.Invoke(group, null);
                Select(originalIndex < total ? originalIndex : 0);
            }

            RemoveTemporarySizes(group);
            _sizeChanged = false;
            Window.Repaint();
        }

        /// <summary>Removes temporary entries an interrupted shot (crash, editor closed) left in the Game view's list.</summary>
        public static void RemoveLeftovers()
        {
            if (!Resolve(out _))
                return;

            RemoveTemporarySizes(CurrentGroup());
        }

        private void Select(int index)
        {
            _sizeSelectionCallback.Invoke(Window, new object[] { index, null });
        }

        private static object CurrentGroup()
        {
            return _currentGroup.GetValue(_sizesInstance.GetValue(null));
        }

        private static void RemoveTemporarySizes(object group)
        {
            for (int i = (int)_totalCount.Invoke(group, null) - 1; i >= 0; i--)
            {
                object size = _getSize.Invoke(group, new object[] { i });
                var text = (string)_baseText.GetValue(size);
                if (text != null && text.StartsWith(TempSizePrefix, StringComparison.Ordinal))
                    _removeCustomSize.Invoke(group, new object[] { i });
            }
        }

        private static bool Resolve(out string error)
        {
            if (!_resolved)
            {
                _resolved = true;
                _resolveError = TryResolve();
            }

            error = _resolveError;
            return _resolveError == null;
        }

        private static string TryResolve()
        {
            Assembly editor = typeof(UnityEditor.Editor).Assembly;
            _gameViewType = editor.GetType("UnityEditor.GameView");
            Type playModeView = editor.GetType("UnityEditor.PlayModeView");
            Type sizes = editor.GetType("UnityEditor.GameViewSizes");
            Type group = editor.GetType("UnityEditor.GameViewSizeGroup");
            _sizeType = editor.GetType("UnityEditor.GameViewSize");
            _sizeTypeEnum = editor.GetType("UnityEditor.GameViewSizeType");

            if (_gameViewType == null || playModeView == null || sizes == null || group == null || _sizeType == null || _sizeTypeEnum == null)
                return "this Unity version has no GameView / GameViewSizes types the tool can use";

            _selectedSizeIndex = _gameViewType.GetProperty("selectedSizeIndex", Any);
            _targetRenderSize = _gameViewType.GetProperty("targetRenderSize", Any);
            _sizeSelectionCallback = _gameViewType.GetMethod("SizeSelectionCallback", Any);
            _targetTexture = playModeView.GetField("m_TargetTexture", Any);
            _sizesInstance = sizes.BaseType?.GetProperty("instance", BindingFlags.Static | BindingFlags.Public);
            _currentGroup = sizes.GetProperty("currentGroup", Any);
            _baseText = _sizeType.GetProperty("baseText", Any);
            _totalCount = group.GetMethod("GetTotalCount", Any);
            _getSize = group.GetMethod("GetGameViewSize", Any);
            _addCustomSize = group.GetMethod("AddCustomSize", Any);
            _removeCustomSize = group.GetMethod("RemoveCustomSize", Any);

            if (_selectedSizeIndex == null || _targetRenderSize == null || _sizeSelectionCallback == null || _targetTexture == null
                || _sizesInstance == null || _currentGroup == null || _baseText == null || _totalCount == null
                || _getSize == null || _addCustomSize == null || _removeCustomSize == null)
                return "this Unity version changed the Game view internals the tool relies on";

            return null;
        }
    }
}
