using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// The tutorial's green arrow: shows the player what to use and where to go. Lives on a screen space overlay canvas
    /// and follows its target every frame, bobbing toward it.
    /// <list type="bullet">
    /// <item>A spot in the world that is on screen: the arrow stands over it, pointing down.</item>
    /// <item>A spot off screen, behind the player included: the arrow waits on an ellipse about the middle of the screen,
    /// on the side to turn to, pointing that way.</item>
    /// <item>A control on screen (a button): the arrow stands on top of it.</item>
    /// </list>
    /// Registered under its tutorial id; <see cref="Actions.ShowArrowTipAction"/> tells it what to point at for a step.
    /// </summary>
    /// <remarks>
    /// Drawn over the world, never hidden behind a wall, and catching no taps: it has no raycaster and its graphics have
    /// raycasts off. Everything runs on unscaled time, so a pause does not freeze it halfway.
    /// </remarks>
    public sealed class TutorialArrowTip : TutorialEntityBehaviour, ITutorialArrowTip
    {
        [Title("Arrow Tip")]
        [Tooltip("The arrow, drawn pointing down, with its pivot on the tip and anchored to the middle of the screen.")]
        [SerializeField, Required] private RectTransform _arrow;

        [Tooltip("Fades the arrow in and out.")]
        [SerializeField, Required] private CanvasGroup _group;

        [Tooltip("Covers the whole screen and centred: the arrow is placed in it. The root canvas when empty.")]
        [SerializeField] private RectTransform _area;

        [Header("Bob")]
        [Tooltip("How far the arrow moves back from its target and in again, in canvas units.")]
        [SerializeField, Min(0f)] private float _bobDistance = 24f;

        [Tooltip("Bobs a second.")]
        [SerializeField, Min(0.01f)] private float _bobRate = 1.4f;

        [Tooltip("How much it swells and shrinks with the bob: 0.06 is 6%.")]
        [SerializeField, Min(0f)] private float _pulse = 0.06f;

        [Header("Off screen")]
        [Tooltip("While its target is off screen the arrow goes round an ellipse about the middle of the screen, pointing " +
                 "the way to turn: canvas units it keeps from the left and right edges, clear of the corner HUD.")]
        [SerializeField, Min(0f)] private float _sideMargin = 300f;

        [Tooltip("Canvas units the ellipse keeps from the top and bottom edges.")]
        [SerializeField, Min(0f)] private float _topBottomMargin = 190f;

        [Tooltip("Canvas units from the edge where a target still counts as on screen.")]
        [SerializeField, Min(0f)] private float _onScreenMargin = 30f;

        [Tooltip("Degrees a second the arrow turns at, going round the edge or onto the target.")]
        [SerializeField, Min(1f)] private float _turnSpeed = 900f;

        [Header("Show")]
        [SerializeField, Min(0.01f)] private float _fadeTime = 0.2f;

        [Tooltip("The pop the arrow comes in with, and again whenever it moves on to another target.")]
        [SerializeField, Min(0f)] private float _popTime = 0.4f;

        private object _owner;
        private IReadOnlyList<ITutorialArrowTarget> _targets;
        private ITutorialArrowTarget _current;
        private Camera _camera;
        private float _angle;
        private float _popScale = 1f;
        private Tween _pop;

        public void Show(object owner, IReadOnlyList<ITutorialArrowTarget> targets)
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

            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
        }

        protected override void OnDestroy()
        {
            _pop?.Kill();
            base.OnDestroy();
        }

        private void LateUpdate()
        {
            ITutorialArrowTarget target = FindTarget();
            Vector2 position = default;
            Vector2 direction = Vector2.down;
            bool isPlaced = target != null && TryPlace(target, out position, out direction);

            float alpha = Mathf.MoveTowards(_group.alpha, isPlaced ? 1f : 0f, Time.unscaledDeltaTime / _fadeTime);
            _group.alpha = alpha;
            if (!isPlaced)
                return;

            float pointing = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
            if (target != _current)
            {
                _current = target;
                _angle = pointing;
                Pop();
            }
            else
            {
                _angle = Mathf.MoveTowardsAngle(_angle, pointing, _turnSpeed * Time.unscaledDeltaTime);
            }

            // 0 at the target, out to the full distance and back.
            float wave = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * _bobRate * 2f * Mathf.PI);
            Vector2 drawn = Quaternion.Euler(0f, 0f, _angle) * Vector2.down;
            _arrow.anchoredPosition = position - drawn * (wave * _bobDistance);
            _arrow.localRotation = Quaternion.Euler(0f, 0f, _angle);
            _arrow.localScale = Vector3.one * (_popScale * (1f + _pulse * (0.5f - wave)));
        }

        private ITutorialArrowTarget FindTarget()
        {
            if (_targets == null)
                return null;

            foreach (ITutorialArrowTarget target in _targets)
            {
                if (target != null && target.IsAvailable)
                    return target;
            }

            return null;
        }

        /// <summary>Where the tip goes on the canvas, from its middle, and the way the arrow points there.</summary>
        private bool TryPlace(ITutorialArrowTarget target, out Vector2 position, out Vector2 direction)
        {
            position = default;
            direction = Vector2.down;
            if (_area == null)
                return false;

            if (target.IsOnScreen)
                return RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, target.Point, null, out position);

            if (_camera == null || !_camera.isActiveAndEnabled)
                _camera = Camera.main;
            if (_camera == null)
                return false;

            Vector3 world = target.Point;
            if (target.HideWithin > 0f)
            {
                Vector3 away = world - _camera.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < target.HideWithin * target.HideWithin)
                    return false;
            }

            Vector3 screen = _camera.WorldToScreenPoint(world);
            bool isBehind = screen.z < 0f;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, screen, null, out Vector2 local))
                return false;

            // A point behind the camera projects mirrored through the middle of the screen.
            if (isBehind)
                local = -local;

            Vector2 half = _area.rect.size * 0.5f;
            Vector2 inner = half - Vector2.one * _onScreenMargin;
            if (!isBehind && Mathf.Abs(local.x) <= inner.x && Mathf.Abs(local.y) <= inner.y)
            {
                position = local;
                return true;
            }

            // Off screen: on the ellipse, on the line from the middle of the screen out to the target.
            direction = local.sqrMagnitude > 1f ? local.normalized : Vector2.down;
            Vector2 radii = Vector2.Max(half - new Vector2(_sideMargin, _topBottomMargin), Vector2.one);
            float scale = 1f / Mathf.Sqrt(direction.x * direction.x / (radii.x * radii.x) +
                                          direction.y * direction.y / (radii.y * radii.y));
            position = direction * scale;
            return true;
        }

        private void Pop()
        {
            _pop?.Kill();
            if (_popTime <= 0f)
            {
                _popScale = 1f;
                return;
            }

            _popScale = 0f;
            _pop = DOTween.To(() => _popScale, value => _popScale = value, 1f, _popTime)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetTarget(this);
        }
    }
}
