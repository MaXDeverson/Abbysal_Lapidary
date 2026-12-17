using System;
using UnityEngine;
using Zenject;

namespace Game.Orientation
{
    /// <summary>
    /// Looks at the size of the screen every frame: Unity announces neither a turned phone nor a resized window.
    /// </summary>
    /// <remarks>
    /// The size is read, not <c>Screen.orientation</c>: that one knows nothing of a browser or a desktop window, and on a
    /// phone it changes before the canvases get their new size. Which ways a phone may be turned at all is in
    /// Player Settings → Resolution and Presentation.
    /// </remarks>
    public sealed class OrientationService : IOrientationService, IInitializable, ITickable
    {
        private readonly Func<Vector2Int> _screenSize;

        public OrientationService() : this(() => new Vector2Int(Screen.width, Screen.height))
        {
        }

        internal OrientationService(Func<Vector2Int> screenSize)
        {
            _screenSize = screenSize;
            Current = Read(_screenSize());
        }

        public ScreenLayout Current { get; private set; }

        public event Action<ScreenLayout> Changed;

        public void Initialize() => Tick();

        public void Tick()
        {
            Vector2Int size = _screenSize();

            // Minimised, the window has no size: it is not turned.
            if (size.x <= 0 || size.y <= 0)
                return;

            ScreenLayout layout = Read(size);
            if (layout == Current)
                return;

            Current = layout;
            Changed?.Invoke(layout);
        }

        /// <summary>The shape of a screen of this size.</summary>
        public static ScreenLayout Read(Vector2Int size) =>
            size.y > size.x ? ScreenLayout.Portrait : ScreenLayout.Landscape;
    }
}
