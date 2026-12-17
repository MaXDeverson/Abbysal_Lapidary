using System;
using System.Collections.Generic;
using Game.SaveSystem;
using UnityEngine;

namespace Game.GameResources
{
    /// <summary>
    /// <see cref="IGameResources"/>: one <see cref="GameResource"/> per entry of the config, at its initial amount until
    /// <see cref="BootInitialize"/> loads the save. Changes only mark the data dirty; <see cref="GameResourcesAutoSave"/>
    /// decides when to write it.
    /// </summary>
    public sealed class GameResourcesService : IGameResources, IBootStrapService
    {
        private readonly SaveManager _saveManager;
        private bool _isLoaded;
        private readonly List<GameResource> _resources = new List<GameResource>();
        private readonly Dictionary<GameResourceId, GameResource> _byId = new Dictionary<GameResourceId, GameResource>();

        // Saved amounts of resources the config does not have (any more): written back as they are, so taking a
        // resource out of the config for a version and putting it back does not cost the players what they had.
        private readonly List<GameResourceSaveEntry> _unknown = new List<GameResourceSaveEntry>();

        public GameResourcesService(GameResourcesConfig config, SaveManager saveManager)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            _saveManager = saveManager ?? throw new ArgumentNullException(nameof(saveManager));

            foreach (GameResourceDefinition definition in config.Definitions)
            {
                if (definition == null)
                    continue;
                if (_byId.ContainsKey(definition.Id) || definition.Id.IsEmpty)
                {
                    Debug.LogError($"[GameResources] The id \"{definition.Id}\" is empty or used twice in the config; " +
                                   "the entry is skipped.", config);
                    continue;
                }

                var resource = new GameResource(definition, OnResourceChanged);
                _resources.Add(resource);
                _byId.Add(definition.Id, resource);
            }
        }

        /// <summary>Puts back the saved amounts. Once, at boot.</summary>
        public void BootInitialize()
        {
            if (_isLoaded)
                return;

            _isLoaded = true;
            Load();
        }

        public event Action<GameResourceChange> Changed;

        public IReadOnlyList<GameResource> All => _resources;

        /// <summary>Something changed since the last <see cref="Save"/>.</summary>
        public bool IsDirty { get; private set; }

        public GameResource Get(GameResourceId id)
        {
            if (_byId.TryGetValue(id, out GameResource resource))
                return resource;

            throw new KeyNotFoundException(
                $"[GameResources] There is no resource \"{id}\": add it to the GameResourcesConfig.");
        }

        public bool TryGet(GameResourceId id, out GameResource resource)
        {
            return _byId.TryGetValue(id, out resource);
        }

        public double GetAmount(GameResourceId id) => Get(id).Amount;

        public int GetInt(GameResourceId id) => Get(id).IntAmount;

        public float GetFloat(GameResourceId id) => Get(id).FloatAmount;

        public bool Has(GameResourceId id, double amount) => Get(id).Has(amount);

        public double Add(GameResourceId id, double amount) => Get(id).Add(amount);

        public bool TrySpend(GameResourceId id, double amount) => Get(id).TrySpend(amount);

        public void Set(GameResourceId id, double amount) => Get(id).Set(amount);

        public bool Has(IEnumerable<GameResourceAmount> cost)
        {
            foreach (KeyValuePair<GameResource, double> part in Sum(cost))
            {
                if (!part.Key.Has(part.Value))
                    return false;
            }

            return true;
        }

        public void Add(IEnumerable<GameResourceAmount> reward)
        {
            if (reward == null)
                throw new ArgumentNullException(nameof(reward));

            foreach (GameResourceAmount part in reward)
                Add(part.Id, part.Amount);
        }

        public bool TrySpend(IEnumerable<GameResourceAmount> cost)
        {
            Dictionary<GameResource, double> total = Sum(cost);
            foreach (KeyValuePair<GameResource, double> part in total)
            {
                if (!part.Key.Has(part.Value))
                    return false;
            }

            foreach (KeyValuePair<GameResource, double> part in total)
                part.Key.TrySpend(part.Value);

            return true;
        }

        public void Save()
        {
            var data = new GameResourcesData();
            foreach (GameResource resource in _resources)
                data.Resources.Add(new GameResourceSaveEntry { Id = resource.Id.Value, Amount = resource.Amount });
            data.Resources.AddRange(_unknown);

            _saveManager.Save(data);
            IsDirty = false;
        }

        public void ResetAll()
        {
            foreach (GameResource resource in _resources)
                resource.Set(resource.Definition.InitialAmount);

            Save();
        }

        private void Load()
        {
            GameResourcesData data = _saveManager.Load<GameResourcesData>();
            if (data?.Resources == null)
                return;

            foreach (GameResourceSaveEntry entry in data.Resources)
            {
                if (entry == null || string.IsNullOrEmpty(entry.Id))
                    continue;

                if (_byId.TryGetValue(entry.Id, out GameResource resource))
                    resource.Restore(entry.Amount);
                else
                    _unknown.Add(entry);
            }
        }

        private Dictionary<GameResource, double> Sum(IEnumerable<GameResourceAmount> amounts)
        {
            if (amounts == null)
                throw new ArgumentNullException(nameof(amounts));

            var total = new Dictionary<GameResource, double>();
            foreach (GameResourceAmount part in amounts)
            {
                GameResource resource = Get(part.Id);
                double amount = resource.Definition.NormalizeAmount(part.Amount);
                total[resource] = total.TryGetValue(resource, out double sum) ? sum + amount : amount;
            }

            return total;
        }

        private void OnResourceChanged(GameResourceChange change)
        {
            IsDirty = true;
            Changed?.Invoke(change);
        }
    }
}
