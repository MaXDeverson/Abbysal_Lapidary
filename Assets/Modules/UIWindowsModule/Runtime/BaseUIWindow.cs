using DG.Tweening;
using UnityEngine;

namespace Game.UIWindows
{
    /// <summary>
    /// A window of the UI. It comes and goes through its content, a <see cref="CanvasGroup"/> that holds everything on
    /// screen: <see cref="Show"/> and <see cref="Hide"/> fade it, <see cref="ShowImmediately"/> and
    /// <see cref="HideImmediately"/> do it at once. While the window is hidden the content is switched off.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Put this on an object that stays on, above the content: the window keeps following the game while it is hidden.
    /// </para>
    /// <para>
    /// A window may have a <see cref="BackOverlay"/>: the dimmed background over the whole screen, beside the content,
    /// which keeps to the safe area. It comes and goes with the content, and a tap on it calls
    /// <see cref="OnBackOverlayClicked"/>, which hides the window.
    /// </para>
    /// <para>
    /// Every method starts by killing the fade under way, so the last call wins: a <see cref="Hide"/> cut short by a
    /// <see cref="Show"/> never switches the content off later. An override calls the base method first for the same
    /// reason. A window fading out takes no taps. The fades run on unscaled time: an ad holds <c>Time.timeScale</c> at
    /// zero.
    /// </para>
    /// </remarks>
    public abstract class BaseUIWindow : MonoBehaviour
    {
        [Header("UI Window")]
        [SerializeField]
        [Tooltip("Holds everything the window shows: faded by Show and Hide, switched off while the window is hidden.")]
        private CanvasGroup _content;

        [SerializeField]
        [Tooltip("Optional. The dimmed background over the whole screen, beside the content: comes and goes with it, " +
                 "and a tap on it closes the window.")]
        private BackOverlay _backOverlay;

        [SerializeField, Min(0f)]
        [Tooltip("How long Show and Hide take, in seconds.")]
        private float _fadeDuration = 0.2f;

        private bool _isOverlayBound;

        /// <summary>Holds everything the window shows.</summary>
        protected CanvasGroup Content => _content;

        /// <summary>On screen or coming in: not hidden, nor fading out.</summary>
        public bool IsShown => _content.gameObject.activeSelf && _content.blocksRaycasts;

        /// <summary>
        /// Has a <see cref="BackOverlay"/>: a window over the game that the player opens and closes, not a part of the HUD
        /// or of the world.
        /// </summary>
        public bool HasBackOverlay => _backOverlay != null;

        /// <summary>Switches the content on and fades it in, from the alpha it has now.</summary>
        public virtual void Show()
        {
            KillFade();
            SetActive(true);
            SetBlocksRaycasts(true);
            Fade(1f);
        }

        /// <summary>Fades the content out, from the alpha it has now, and switches it off.</summary>
        public virtual void Hide()
        {
            KillFade();
            SetBlocksRaycasts(false);
            Fade(0f).OnComplete(() => SetActive(false));
        }

        /// <summary>Switches the content on at full alpha.</summary>
        public virtual void ShowImmediately()
        {
            KillFade();
            SetActive(true);
            SetBlocksRaycasts(true);
            SetAlpha(1f);
        }

        /// <summary>Switches the content off at zero alpha.</summary>
        public virtual void HideImmediately()
        {
            KillFade();
            SetAlpha(0f);
            SetActive(false);
        }

        /// <summary>The back overlay was tapped. Hides the window.</summary>
        protected virtual void OnBackOverlayClicked()
        {
            Hide();
        }

        private void SetActive(bool isActive)
        {
            _content.gameObject.SetActive(isActive);

            if (_backOverlay == null)
                return;

            BindOverlay();
            _backOverlay.gameObject.SetActive(isActive);
        }

        private void SetBlocksRaycasts(bool blocksRaycasts)
        {
            _content.blocksRaycasts = blocksRaycasts;
            if (_backOverlay != null)
                _backOverlay.Group.blocksRaycasts = blocksRaycasts;
        }

        private void SetAlpha(float alpha)
        {
            _content.alpha = alpha;
            if (_backOverlay != null)
                _backOverlay.Group.alpha = alpha;
        }

        // Not in Awake, which would be hidden by the Awake of a window that has its own.
        private void BindOverlay()
        {
            if (_isOverlayBound)
                return;

            _isOverlayBound = true;
            _backOverlay.Clicked += OnBackOverlayClicked;
        }

        private Tween Fade(float alpha)
        {
            return DOTween.To(() => _content.alpha, SetAlpha, alpha, _fadeDuration)
                .SetTarget(_content)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        private void KillFade()
        {
            DOTween.Kill(_content);
        }
    }
}
