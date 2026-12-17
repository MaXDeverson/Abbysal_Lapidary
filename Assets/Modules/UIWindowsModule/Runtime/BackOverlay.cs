using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIWindows
{
    /// <summary>
    /// The dimmed background behind a window, the same in every window: it covers the whole screen, past the safe area
    /// the window's content keeps to, and a tap on it closes the window. Put the BackOverlay prefab under the window's
    /// root, beside the content and before it, stretched over the whole canvas, and drag it into the window's
    /// <c>Back Overlay</c>: <see cref="BaseUIWindow"/> shows, fades and hides it with the content and tells it the taps.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class BackOverlay : MonoBehaviour
    {
        private Button _button;
        private CanvasGroup _group;

        /// <summary>The overlay was tapped.</summary>
        public event Action Clicked;

        /// <summary>Faded and switched on and off with the window's content.</summary>
        public CanvasGroup Group
        {
            get
            {
                Init();
                return _group;
            }
        }

        // Not in Awake: the window hides the overlay before it was ever active, and Awake has not run then.
        private void Init()
        {
            if (_group != null)
                return;

            _group = GetComponent<CanvasGroup>();
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() => Clicked?.Invoke());
        }

        private void Awake()
        {
            Init();
        }
    }
}
