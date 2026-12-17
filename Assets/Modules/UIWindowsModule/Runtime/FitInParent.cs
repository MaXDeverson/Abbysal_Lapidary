using UnityEngine;

namespace Game.UIWindows
{
    /// <summary>
    /// Shrinks a window's panel evenly when it does not fit its parent (the safe area, usually), so a panel laid out for
    /// one screen shape still shows whole on a wider or a lower one. Never grows it past its own size. Works by the
    /// panel's scale, so nothing else may animate that scale; animate a child instead.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class FitInParent : MonoBehaviour
    {
        [Tooltip("Share of the parent the panel may take up at most, each way: room left around it.")]
        [SerializeField, Range(0.5f, 1f)] private float _maxShare = 0.95f;

        [Tooltip("Smallest the panel gets, however little room there is; below that it is cut instead of unreadable.")]
        [SerializeField, Range(0.1f, 1f)] private float _minScale = 0.5f;

        private RectTransform _rect;

        private void Awake()
        {
            _rect = (RectTransform)transform;
        }

        // Late: layout groups and content size fitters have sized the panel this frame.
        private void LateUpdate()
        {
            var parent = _rect.parent as RectTransform;
            if (parent == null)
                return;

            Vector2 size = _rect.rect.size;
            Vector2 room = parent.rect.size * _maxShare;
            if (size.x <= 0f || size.y <= 0f)
                return;

            float scale = Mathf.Clamp(Mathf.Min(room.x / size.x, room.y / size.y), _minScale, 1f);
            if (Mathf.Abs(_rect.localScale.x - scale) > 1e-4f)
                _rect.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
