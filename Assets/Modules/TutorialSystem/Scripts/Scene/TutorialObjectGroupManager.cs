using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Maps designer string ids to lists of scene <see cref="GameObject"/>s so that tutorial actions can toggle whole
    /// groups of objects by id without ever holding a scene reference. Registers itself into
    /// <see cref="ITutorialContext"/> once injected, so an action reaches it purely through the context
    /// (see <see cref="Actions.ActivateObjectsAction"/> and <see cref="Actions.DeactivateObjectsAction"/>).
    /// </summary>
    public class TutorialObjectGroupManager : MonoBehaviour
    {
        [Serializable]
        private class ObjectGroup
        {
            public string Id;
            public List<GameObject> Objects = new();
        }

        [SerializeField] private List<ObjectGroup> _groups = new();

        [InjectOptional] private ITutorialContext _tutorialContext;

        private readonly Dictionary<string, List<GameObject>> _objectsById = new();

        private void Awake()
        {
            _tutorialContext?.RegisterObjectGroups(this);

            foreach (var group in _groups)
            {
                if (string.IsNullOrEmpty(group.Id))
                    continue;

                _objectsById[group.Id] = group.Objects;
            }
        }

        /// <summary>Enables/disables every object registered under <paramref name="id"/>. Unknown ids are ignored.</summary>
        public void SetActive(string id, bool active)
        {
            if (string.IsNullOrEmpty(id) || !_objectsById.TryGetValue(id, out var objects))
                return;

            foreach (var obj in objects)
            {
                if (obj != null)
                    obj.SetActive(active);
            }
        }

        /// <summary>Disables every object registered under <paramref name="id"/>.</summary>
        public void Deactivate(string id) => SetActive(id, false);

        /// <summary>Enables every object registered under <paramref name="id"/>.</summary>
        public void Activate(string id) => SetActive(id, true);
    }
}
