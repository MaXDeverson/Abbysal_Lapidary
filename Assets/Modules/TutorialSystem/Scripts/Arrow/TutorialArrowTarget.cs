using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// A place the tutorial arrow points at, registered under its tutorial id. Point it at an object of the scene (a
    /// table, the water, the cash pile) with an offset to where the tip should be, or at a control of a screen space
    /// canvas (a button): the tip then goes on top of the control.
    /// </summary>
    /// <remarks>
    /// The target lives apart from what it points at, so the object pointed at needs no tutorial code of its own and the
    /// spot can be moved without touching it.
    /// </remarks>
    public sealed class TutorialArrowTarget : TutorialEntityBehaviour, ITutorialArrowTarget
    {
        [Title("Arrow Target")]
        [Tooltip("What the arrow points at. Empty: this object. A RectTransform under a screen space canvas is a control on " +
                 "screen: the arrow then stands on top of it, pointing down.")]
        [SerializeField] private Transform _point;

        [Tooltip("From the point to the arrow's tip, in metres, turned with the point but not scaled with it. For a control " +
                 "on screen: canvas units above its top edge.")]
        [SerializeField] private Vector3 _offset;

        [Tooltip("Pointed at only while this object is active: the hero's controls, say, for a spot the player has to " +
                 "walk to. Empty: whenever the point is active.")]
        [SerializeField] private GameObject _onlyWhileActive;

        [Tooltip("Metres along the ground: the arrow is hidden while the camera is closer to the spot, the player has " +
                 "arrived. 0 keeps it shown. Spots in the world only.")]
        [SerializeField, Min(0f)] private float _hideWithin;

        private readonly Vector3[] _corners = new Vector3[4];
        private RectTransform _screenRect;
        private Canvas _screenCanvas;

        public bool IsAvailable
        {
            get
            {
                if (this == null || !isActiveAndEnabled)
                    return false;

                Transform point = PointTransform;
                if (point == null || !point.gameObject.activeInHierarchy)
                    return false;

                return _onlyWhileActive == null || _onlyWhileActive.activeInHierarchy;
            }
        }

        public bool IsOnScreen => _screenRect != null;

        public float HideWithin => _hideWithin;

        public Vector3 Point
        {
            get
            {
                if (_screenRect == null)
                {
                    Transform point = PointTransform;
                    return point.position + point.rotation * _offset;
                }

                // The middle of the top edge, then up by the offset in canvas units.
                _screenRect.GetWorldCorners(_corners);
                Vector3 top = (_corners[1] + _corners[2]) * 0.5f;
                Camera eventCamera = _screenCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _screenCanvas.worldCamera;
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(eventCamera, top);
                return screen + (Vector2)_offset * _screenCanvas.scaleFactor;
            }
        }

        private Transform PointTransform => _point != null ? _point : transform;

        protected override void Awake()
        {
            base.Awake();

            if (PointTransform is RectTransform rect)
            {
                Canvas canvas = rect.GetComponentInParent<Canvas>(true);
                if (canvas != null && canvas.renderMode != RenderMode.WorldSpace)
                {
                    _screenRect = rect;
                    _screenCanvas = canvas.rootCanvas;
                }
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (PointTransform is RectTransform)
                return;

            Transform point = PointTransform;
            Vector3 tip = point.position + point.rotation * _offset;
            Gizmos.color = new Color(0.3f, 0.9f, 0.35f);
            Gizmos.DrawLine(tip, tip + Vector3.up * 0.8f);
            Gizmos.DrawWireSphere(tip, 0.08f);
            if (_hideWithin > 0f)
                UnityEditor.Handles.DrawWireDisc(new Vector3(tip.x, point.position.y, tip.z), Vector3.up, _hideWithin);
        }
#endif
    }
}
