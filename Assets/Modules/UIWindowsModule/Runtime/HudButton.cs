using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UIWindows
{
    /// <summary>
    /// A button of the HUD that opens a window, like Settings opening <c>SettingsUI</c>. It only says which window: the
    /// <see cref="HudUIController"/> above it registers it and opens the window on a tap. The window lives on its own
    /// canvas, the button stays on the HUD while it is open.
    /// </summary>
    /// <remarks>
    /// Two things decide whether the button is on screen: the state of the game (<see cref="SetShown"/>: the bench has no
    /// use for it) and a lock (<see cref="SetLocked"/>: a feature the player has not got to yet). A locked button stays
    /// hidden whatever the state asks for, and comes back as the state has it once the lock is taken off.
    /// A pin (<see cref="SetPinned"/>) overrides both for a moment, so something can be seen flying into the button: a
    /// pinned button is on screen but takes taps only when the state and the lock would show it anyway.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button), typeof(CanvasGroup))]
    public sealed class HudButton : MonoBehaviour
    {
        [Tooltip("The window a tap opens.")]
        [SerializeField] private BaseUIWindow _window;

        [Tooltip("How long SetShown takes to fade the button, in seconds.")]
        [SerializeField, Min(0f)] private float _fadeDuration = 0.2f;

        private CanvasGroup _group;
        private bool _hasShownRequest;
        private bool _isShownRequested;
        private bool _isLocked;
        private bool _isPinned;

        public BaseUIWindow Window => _window;

        public Button Button => GetComponent<Button>();

        /// <summary>Hidden by <see cref="SetLocked"/>, whatever <see cref="SetShown"/> asks for.</summary>
        public bool IsLocked => _isLocked;

        /// <summary>Kept on screen by <see cref="SetPinned"/>.</summary>
        public bool IsPinned => _isPinned;

        public RectTransform RectTransform => (RectTransform)transform;

        private CanvasGroup Group => _group != null ? _group : _group = GetComponent<CanvasGroup>();

        /// <summary>
        /// Fades the button in or out, as a state of the game does with the buttons it has no use for. A button fading
        /// out takes no taps. Unscaled: an ad holds the time at zero. A locked button stays hidden.
        /// </summary>
        public void SetShown(bool isShown)
        {
            _hasShownRequest = true;
            _isShownRequested = isShown;
            Apply(_fadeDuration);
        }

        /// <summary>
        /// Hides the button until it is unlocked, whatever <see cref="SetShown"/> asks for meanwhile; unlocked, it comes
        /// back as the state of the game has it. <paramref name="instantly"/> skips the fade.
        /// </summary>
        public void SetLocked(bool isLocked, bool instantly = false)
        {
            // Until a state has said anything, the button is as the scene left it.
            if (!_hasShownRequest)
            {
                _hasShownRequest = true;
                _isShownRequested = gameObject.activeSelf;
            }

            if (_isLocked == isLocked)
                return;

            _isLocked = isLocked;
            Apply(instantly ? 0f : _fadeDuration);
        }

        /// <summary>
        /// Keeps the button on screen whatever the state and the lock ask for, like while an item flies into it; unpinned,
        /// it goes back to what they ask for. Fades like <see cref="SetShown"/>. A pin alone takes no taps.
        /// </summary>
        public void SetPinned(bool isPinned)
        {
            if (!_hasShownRequest)
            {
                _hasShownRequest = true;
                _isShownRequested = gameObject.activeSelf;
            }

            if (_isPinned == isPinned)
                return;

            _isPinned = isPinned;
            Apply(_fadeDuration);
        }

        private void Apply(float duration)
        {
            bool takesTaps = _isShownRequested && !_isLocked;
            bool isShown = takesTaps || _isPinned;
            CanvasGroup group = Group;
            DOTween.Kill(group);

            if (isShown)
                gameObject.SetActive(true);
            group.blocksRaycasts = takesTaps;

            if (duration <= 0f)
            {
                group.alpha = isShown ? 1f : 0f;
                if (!isShown)
                    gameObject.SetActive(false);
                return;
            }

            DOTween.To(() => group.alpha, value => group.alpha = value, isShown ? 1f : 0f, duration)
                .SetTarget(group)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (!isShown)
                        gameObject.SetActive(false);
                });
        }
    }
}
