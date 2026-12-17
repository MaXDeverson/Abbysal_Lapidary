using System.Collections.Generic;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Plain (non-scene) implementation of <see cref="ITutorialEntityRegistry"/>, bound as a singleton by
    /// <see cref="TutorialInstaller"/>. There is nothing to wire in the inspector: every
    /// <see cref="TutorialEntityBehaviour"/> registers itself here in its own <c>Awake</c> under the id typed on it,
    /// so ids live on the entities themselves and spawned entities work the same way as scene-placed ones.
    /// </summary>
    public sealed class TutorialEntityRegistry : ITutorialEntityRegistry
    {
        private readonly Dictionary<string, ITutorialEntity> _entitiesById = new();

        /// <inheritdoc />
        public void Register(ITutorialEntity entity)
        {
            if (entity == null || string.IsNullOrEmpty(entity.TutorialId))
                return;

            // Ids are one namespace for every kind of entity: an arrow target named like a table would silently take
            // the table's place, and a task asking for the table would never find it.
            if (_entitiesById.TryGetValue(entity.TutorialId, out var registered) && !ReferenceEquals(registered, entity) &&
                !(registered is Object unityObject && unityObject == null))
            {
                Debug.LogWarning($"[TutorialEntityRegistry] Tutorial id '{entity.TutorialId}' is taken by " +
                                 $"'{registered}' and now by '{entity}': the last one wins. Give each entity its own id.",
                    entity as Object);
            }

            _entitiesById[entity.TutorialId] = entity;
        }

        /// <inheritdoc />
        public void Unregister(ITutorialEntity entity)
        {
            if (entity == null || string.IsNullOrEmpty(entity.TutorialId))
                return;

            // A replacement may already have taken the id (an entity respawned before the old one was destroyed) —
            // only the entity that currently owns the id may drop it.
            if (_entitiesById.TryGetValue(entity.TutorialId, out var registered) && ReferenceEquals(registered, entity))
                _entitiesById.Remove(entity.TutorialId);
        }

        /// <inheritdoc />
        public T Resolve<T>(string id) where T : class
        {
            if (TryResolve<T>(id, out var entity))
                return entity;

            throw new KeyNotFoundException(
                $"[TutorialEntityRegistry] No entity of type '{typeof(T).Name}' registered for id '{id}'.");
        }

        /// <inheritdoc />
        public bool TryResolve<T>(string id, out T entity) where T : class
        {
            entity = null;

            if (string.IsNullOrEmpty(id) || !_entitiesById.TryGetValue(id, out var registered))
                return false;

            // The entity may be a destroyed MonoBehaviour that never got to unregister itself.
            if (registered is Object unityObject && unityObject == null)
            {
                _entitiesById.Remove(id);
                return false;
            }

            entity = registered as T;
            return entity != null;
        }
    }
}
