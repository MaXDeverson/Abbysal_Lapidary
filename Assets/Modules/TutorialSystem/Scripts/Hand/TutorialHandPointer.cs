using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UI;

namespace Game.TutorialSystem
{
    /// <summary>
    /// The tutorial's hand: taps a control on screen (a button) over and over, showing the player what to press. Lives on
    /// a screen space overlay canvas above the windows and follows its target every frame, so a window that slides or
    /// scales in, or a list that scrolls, keeps the finger on the button.
    /// <list type="bullet">
    /// <item>The finger goes on the control's centre; the hand comes in along its own wrist, presses, and a ring goes off
    /// under the finger at the touch.</item>
    /// <item>The hand is drawn pointing up and to the left, so its body hangs to the right and down of the finger. Near the
    /// right or the bottom edge of the screen it would be cut off there: it is mirrored, side to side and/or upside down,
    /// whichever keeps more of it on screen.</item>
    /// </list>
    /// Registered under its tutorial id; <see cref="Actions.ShowHandPointerAction"/> tells it what to tap for a step.
    /// </summary>
    /// <remarks>
    /// Catches no taps: its canvas has no raycaster and its graphics have raycasts off, so the button under the finger
    /// still gets the player's tap. Everything runs on unscaled time with no tweens, so a pause does not freeze it
    /// halfway and nothing is left running when it is destroyed.
    /// </remarks>
    public sealed class TutorialHandPointer : TutorialEntityBehaviour, ITutorialHandPointer
    {
        [Title("Hand Pointer")]
        [Tooltip("Placed on the touch point and mirrored: holds the hand and the ring. Anchored to the middle of the area.")]
        [SerializeField, Required] private RectTransform _pointer;

        [Tooltip("Fades the hand in and out.")]
        [SerializeField, Required] private CanvasGroup _group;

        [Tooltip("The hand image, with its pivot on the finger tip. Drawn pointing up and to the left.")]
        [SerializeField, Required] private RectTransform _hand;

        [Tooltip("Optional. Goes off under the finger at every touch.")]
        [SerializeField] private Graphic _ring;

        [Tooltip("Covers the whole screen and centred: the hand is placed in it. The root canvas when empty.")]
        [SerializeField] private RectTransform _area;

        [Header("Placement")]
        [Tooltip("From the control's centre to the touch point, in canvas units, for the hand as drawn. Mirrored with it.")]
        [SerializeField] private Vector2 _touchOffset = new Vector2(8f, -12f);

        [Tooltip("Canvas units of the hand kept inside the screen edges before it is mirrored.")]
        [SerializeField, Min(0f)] private float _edgeMargin = 16f;

        [Header("Tap")]
        [Tooltip("Seconds a whole tap takes, the pause after it included.")]
        [SerializeField, Min(0.2f)] private float _period = 1.3f;

        [SerializeField, Min(0.01f)] private float _pressTime = 0.18f;
        [SerializeField, Min(0f)] private float _holdTime = 0.08f;
        [SerializeField, Min(0.01f)] private float _releaseTime = 0.3f;

        [Tooltip("The hand's scale at the deepest point of the press.")]
        [SerializeField, Range(0.5f, 1f)] private float _pressScale = 0.86f;

        [Tooltip("The way the hand comes in from, in canvas units, for the hand as drawn: along its wrist.")]
        [SerializeField] private Vector2 _approach = new Vector2(16f, -26f);

        [Header("Ring")]
        [SerializeField, Min(0.01f)] private float _ringTime = 0.45f;
        [SerializeField, Min(0f)] private float _ringStartScale = 0.3f;
        [SerializeField, Min(0f)] private float _ringEndScale = 1.4f;
        [SerializeField, Range(0f, 1f)] private float _ringAlpha = 0.8f;

        [Header("Show")]
        [SerializeField, Min(0.01f)] private float _fadeTime = 0.2f;

        [Tooltip("The pop the hand comes in with, and again whenever it moves on to another control.")]
        [SerializeField, Min(0f)] private float _popTime = 0.35f;

        private readonly Vector3[] _corners = new Vector3[4];
        private object _owner;
        private IReadOnlyList<ITutorialHandTarget> _targets;
        private ITutorialHandTarget _current;
        private float _tapStart;
        private float _popStart = float.NegativeInfinity;
        private Vector2 _flip = Vector2.one;

        public void Show(object owner, IReadOnlyList<ITutorialHandTarget> targets)
        {
            _owner = owner;
            _targets = targets;
            // Pops in again on the first target found, even when it is the one shown last.
            _current = null;
        }

        public void Hide(object owner)
        {
            if (!ReferenceEquals(owner, _owner))
                return;

            _owner = null;
            _targets = null;
            _current = null;
        }

        protected override void Awake()
        {
            base.Awake();

            if (_area == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>();
                if (canvas != null)
                    _area = (RectTransform)canvas.rootCanvas.transform;
            }

            foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;

            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            SetRing(0f, _ringStartScale);
        }

        private void LateUpdate()
        {
            ITutorialHandTarget target = FindTarget();
            Vector2 position = default;
            bool isPlaced = target != null && TryPlace(target, out position);

            _group.alpha = Mathf.MoveTowards(_group.alpha, isPlaced ? 1f : 0f, Time.unscaledDeltaTime / _fadeTime);
            if (!isPlaced)
                return;

            if (target != _current)
            {
                _current = target;
                _tapStart = Time.unscaledTime;
                _popStart = Time.unscaledTime;
                _flip = ChooseFlip(position, Vector2.one);
            }
            else
            {
                _flip = ChooseFlip(position, _flip);
            }

            float pop = _popTime > 0f ? EaseOutBack(Mathf.Clamp01((Time.unscaledTime - _popStart) / _popTime)) : 1f;
            _pointer.anchoredPosition = position;
            _pointer.localScale = new Vector3(_flip.x * pop, _flip.y * pop, 1f);

            Animate(Mathf.Repeat(Time.unscaledTime - _tapStart, _period));
        }

        private ITutorialHandTarget FindTarget()
        {
            if (_targets == null)
                return null;

            foreach (ITutorialHandTarget target in _targets)
            {
                if (target != null && target.IsAvailable)
                    return target;
            }

            return null;
        }

        /// <summary>The control's centre on the area, from its middle.</summary>
        private bool TryPlace(ITutorialHandTarget target, out Vector2 position)
        {
            position = default;
            RectTransform rect = target.Rect;
            if (_area == null || rect == null)
                return false;

            rect.GetWorldCorners(_corners);
            Vector3 centre = (_corners[0] + _corners[2]) * 0.5f;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(CanvasCamera(rect), centre);
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen, CanvasCamera(_area), out position);
        }

        /// <summary>
        /// Mirrors the hand on an axis when that keeps more of it on screen. <paramref name="current"/> is kept when both
        /// ways fit as well, so the hand does not flicker on a control right at the limit.
        /// </summary>
        private Vector2 ChooseFlip(Vector2 position, Vector2 current)
        {
            // The hand's rect in the pointer's space as drawn: from the touch point, with the way it comes in from.
            Rect hand = _hand.rect;
            Vector2 scale = _hand.localScale;
            Vector2 offset = _touchOffset;
            Vector2 min = offset + Vector2.Min(Vector2.zero, _approach) + Vector2.Scale(hand.min, scale);
            Vector2 max = offset + Vector2.Max(Vector2.zero, _approach) + Vector2.Scale(hand.max, scale);
            Vector2 half = _area.rect.size * 0.5f - Vector2.one * _edgeMargin;

            return new Vector2(
                ChooseAxis(position.x, min.x, max.x, half.x, current.x),
                ChooseAxis(position.y, min.y, max.y, half.y, current.y));
        }

        private static float ChooseAxis(float position, float min, float max, float half, float current)
        {
            float asDrawn = Overflow(position + min, position + max, half);
            float mirrored = Overflow(position - max, position - min, half);
            if (Mathf.Approximately(asDrawn, mirrored))
                return current;

            return mirrored < asDrawn ? -1f : 1f;
        }

        private static float Overflow(float from, float to, float half)
        {
            return Mathf.Max(0f, to - half) + Mathf.Max(0f, -half - from);
        }

        /// <summary>One tap at <paramref name="time"/> seconds into it: in, press, ring, release, rest.</summary>
        private void Animate(float time)
        {
            float press;
            float released = _pressTime + _holdTime;
            if (time < _pressTime)
                press = EaseInQuad(time / _pressTime);
            else if (time < released)
                press = 1f;
            else if (time < released + _releaseTime)
                press = 1f - EaseOutBack((time - released) / _releaseTime);
            else
                press = 0f;

            // Comes in along the wrist as it presses, and goes back out as it lifts.
            _hand.anchoredPosition = _touchOffset + _approach * (1f - Mathf.Clamp01(press));
            _hand.localScale = Vector3.one * Mathf.LerpUnclamped(1f, _pressScale, press);

            float ring = (time - _pressTime) / _ringTime;
            if (ring >= 0f && ring <= 1f)
            {
                float eased = EaseOutQuad(ring);
                SetRing(_ringAlpha * (1f - eased), Mathf.Lerp(_ringStartScale, _ringEndScale, eased));
            }
            else
            {
                SetRing(0f, _ringStartScale);
            }
        }

        private void SetRing(float alpha, float scale)
        {
            if (_ring == null)
                return;

            Color color = _ring.color;
            color.a = alpha;
            _ring.color = color;
            _ring.rectTransform.anchoredPosition = _touchOffset;
            _ring.rectTransform.localScale = Vector3.one * scale;
        }

        private static Camera CanvasCamera(Transform rect)
        {
            Canvas canvas = rect.GetComponentInParent<Canvas>();
            if (canvas == null)
                return null;

            canvas = canvas.rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }

        private static float EaseInQuad(float t) => t * t;

        private static float EaseOutQuad(float t) => 1f - (1f - t) * (1f - t);

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
