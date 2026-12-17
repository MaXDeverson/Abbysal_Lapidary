using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Scene-placed registry mapping string ids to <see cref="RectTransform"/> targets. Static bindings are wired
    /// in the inspector; dynamic/spawned objects (e.g. pooled list items) can register themselves at runtime via
    /// <see cref="Register"/>/<see cref="Unregister"/>.
    /// </summary>
    public class TutorialSceneRegistry : MonoBehaviour, ITutorialSceneRegistry
    {
        [Serializable]
        private struct Entry
        {
            [HorizontalGroup("Row"), LabelText("Id"), LabelWidth(80)]
            public string Id;

            [HorizontalGroup("Row"), LabelText("Target"), LabelWidth(50)]
            public RectTransform Target;
        }

        [Title("Static Bindings")]
        [SerializeField, ListDrawerSettings(ShowIndexLabels = true)]
        private List<Entry> _entries = new();

        private readonly Dictionary<string, RectTransform> _map = new();

        private void Awake()
        {
            foreach (var entry in _entries)
                Register(entry.Id, entry.Target);
        }

        /// <inheritdoc />
        public RectTransform Resolve(string id)
        {
            if (TryResolve(id, out var target))
                return target;

            throw new KeyNotFoundException($"[TutorialSceneRegistry] No scene object registered for id '{id}'.");
        }

        /// <inheritdoc />
        public bool TryResolve(string id, out RectTransform target)
        {
            if (!string.IsNullOrEmpty(id) && _map.TryGetValue(id, out target) && target != null)
                return true;

            target = null;
            return false;
        }

        /// <inheritdoc />
        public void Register(string id, RectTransform target)
        {
            if (string.IsNullOrEmpty(id) || target == null)
                return;

            _map[id] = target;
        }

        /// <inheritdoc />
        public void Unregister(string id)
        {
            if (!string.IsNullOrEmpty(id))
                _map.Remove(id);
        }
    }
}
