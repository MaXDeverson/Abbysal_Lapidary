using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Zenject;

namespace Game.TutorialSystem
{
    /// <summary>
    /// UGUI-backed implementation of <see cref="ITutorialUIFacade"/>. Resolves target ids through the injected
    /// <see cref="ITutorialSceneRegistry"/> and draws a simple runtime highlight overlay stretched over the
    /// resolved target — the rest of the tutorial system does not need to change.
    /// </summary>
    public class TutorialUGUIFacade : MonoBehaviour, ITutorialUIFacade
    {
        private static readonly Color DefaultHighlightColor = new(1f, 0.92f, 0.2f, 0.35f);

        private struct ClickSubscription
        {
            public string Id;
            public Action Callback;
            public UnityAction Listener;
        }

        [Inject] private ITutorialSceneRegistry _sceneRegistry;

        private readonly Dictionary<string, RectTransform> _activeHighlights = new();
        private readonly List<ClickSubscription> _clickSubscriptions = new();

        /// <inheritdoc />
        public void Highlight(string targetId)
        {
            if (_activeHighlights.ContainsKey(targetId))
                return;

            if (!TryResolveTarget(targetId, out var target))
                return;

            _activeHighlights[targetId] = CreateOverlay(target, DefaultHighlightColor);
        }

        /// <inheritdoc />
        public void ClearHighlight(string targetId)
        {
            if (!_activeHighlights.TryGetValue(targetId, out var visual))
                return;

            if (visual != null)
                Destroy(visual.gameObject);

            _activeHighlights.Remove(targetId);
        }

        /// <inheritdoc />
        public void SubscribeClick(string targetId, Action callback)
        {
            if (!TryResolveTarget(targetId, out var target))
                return;

            var button = target.GetComponent<Button>();
            if (button == null)
            {
                Debug.LogWarning($"[TutorialUGUIFacade] '{targetId}' has no Button component to subscribe clicks to.");
                return;
            }

            UnityAction listener = () => callback();
            button.onClick.AddListener(listener);
            _clickSubscriptions.Add(new ClickSubscription { Id = targetId, Callback = callback, Listener = listener });
        }

        /// <inheritdoc />
        public void UnsubscribeClick(string targetId, Action callback)
        {
            for (var i = _clickSubscriptions.Count - 1; i >= 0; i--)
            {
                var sub = _clickSubscriptions[i];
                if (sub.Id != targetId || sub.Callback != callback)
                    continue;

                if (TryResolveTarget(targetId, out var target))
                {
                    var button = target.GetComponent<Button>();
                    if (button != null)
                        button.onClick.RemoveListener(sub.Listener);
                }

                _clickSubscriptions.RemoveAt(i);
            }
        }

        private void OnDestroy()
        {
            foreach (var visual in _activeHighlights.Values)
                if (visual != null) Destroy(visual.gameObject);

            _activeHighlights.Clear();
            _clickSubscriptions.Clear();
        }

        private bool TryResolveTarget(string targetId, out RectTransform target)
        {
            if (_sceneRegistry != null && _sceneRegistry.TryResolve(targetId, out target))
                return true;

            Debug.LogWarning($"[TutorialUGUIFacade] Could not resolve scene target '{targetId}'.");
            target = null;
            return false;
        }

        private static RectTransform CreateOverlay(RectTransform target, Color color)
        {
            var go = new GameObject("TutorialOverlay", typeof(RectTransform), typeof(Image));
            var visual = (RectTransform)go.transform;
            visual.SetParent(target, false);
            visual.anchorMin = Vector2.zero;
            visual.anchorMax = Vector2.one;
            visual.offsetMin = Vector2.zero;
            visual.offsetMax = Vector2.zero;

            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return visual;
        }
    }
}
