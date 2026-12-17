using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// A control on screen the tutorial hand taps, registered under its tutorial id: a button of the HUD, a button in a
    /// window. Available while the control is active and not faded out (every <see cref="CanvasGroup"/> above it is
    /// mostly opaque), and while none of the blockers is active: the window that covers it, say.
    /// </summary>
    /// <remarks>
    /// The target lives apart from the control, so the control needs no tutorial code of its own. A control made at run
    /// time (a row of a list) needs a target of its own that finds it: implement <see cref="ITutorialHandTarget"/>.
    /// </remarks>
    public sealed class TutorialHandTarget : TutorialEntityBehaviour, ITutorialHandTarget
    {
        [Title("Hand Target")]
        [Tooltip("The control the hand taps. Empty: this object. Must be under a screen space canvas.")]
        [SerializeField] private RectTransform _control;

        [Tooltip("The control is not tapped while any of these is active: the content of a window that covers it.")]
        [SerializeField] private List<GameObject> _blockers = new();

        [Tooltip("A control fading out (a CanvasGroup above it under this alpha) is not tapped.")]
        [SerializeField, Range(0f, 1f)] private float _minAlpha = 0.5f;

        private readonly List<CanvasGroup> _groups = new();

        public RectTransform Rect => _control != null ? _control : (RectTransform)transform;

        public bool IsAvailable
        {
            get
            {
                if (this == null || !isActiveAndEnabled)
                    return false;

                RectTransform rect = Rect;
                if (rect == null || !rect.gameObject.activeInHierarchy)
                    return false;

                foreach (GameObject blocker in _blockers)
                {
                    if (blocker != null && blocker.activeInHierarchy)
                        return false;
                }

                return TutorialHandTargets.IsOpaque(rect, _minAlpha, _groups);
            }
        }
    }

    /// <summary>Shared checks of the hand's targets.</summary>
    public static class TutorialHandTargets
    {
        /// <summary>
        /// Whether <paramref name="rect"/> is drawn at <paramref name="minAlpha"/> or more: the product of the alphas of
        /// the canvas groups above it, up to one that ignores its parents. <paramref name="buffer"/> is reused.
        /// </summary>
        public static bool IsOpaque(Transform rect, float minAlpha, List<CanvasGroup> buffer)
        {
            float alpha = 1f;
            for (Transform node = rect; node != null; node = node.parent)
            {
                buffer.Clear();
                node.GetComponents(buffer);
                bool ignoresParents = false;
                foreach (CanvasGroup group in buffer)
                {
                    if (!group.enabled)
                        continue;

                    alpha *= group.alpha;
                    ignoresParents |= group.ignoreParentGroups;
                }

                if (alpha < minAlpha)
                    return false;
                if (ignoresParents)
                    break;
            }

            return true;
        }
    }
}
