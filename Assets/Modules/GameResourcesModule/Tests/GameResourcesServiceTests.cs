using System;
using System.Collections.Generic;
using Game.SaveSystem;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.GameResources.Tests
{
    public class GameResourcesServiceTests
    {
        private const string Coins = "Coins";
        private const string Water = "Water";
        private const string Gems = "Gems";

        private MemoryStorage _storage;
        private SaveManager _saveManager;
        private GameResourcesConfig _config;

        [SetUp]
        public void SetUp()
        {
            _storage = new MemoryStorage();
            _saveManager = new SaveManager(new JsonUtilitySerializer(), _storage);
            _saveManager.Register<GameResourcesData>("game_resources_data");

            _config = ScriptableObject.CreateInstance<GameResourcesConfig>();
            _config.Configure(new[]
            {
                new GameResourceDefinition(Coins, GameResourceValueType.Int, initialAmount: 10),
                new GameResourceDefinition(Water, GameResourceValueType.Float),
                new GameResourceDefinition(Gems, GameResourceValueType.Int, max: 5)
            });
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void NewPlayer_StartsWithInitialAmounts()
        {
            var resources = Create();

            Assert.AreEqual(10, resources.GetInt(Coins));
            Assert.AreEqual(0, resources.GetFloat(Water));
        }

        [Test]
        public void IntResource_RoundsAmounts()
        {
            var resources = Create();

            resources.Add(Coins, 2.6);

            Assert.AreEqual(13, resources.GetAmount(Coins));
        }

        [Test]
        public void FloatResource_KeepsFractions()
        {
            var resources = Create();

            resources.Add(Water, 0.1);
            resources.Add(Water, 0.2);

            Assert.IsTrue(resources.TrySpend(Water, 0.3), "0.1 + 0.2 must pay for 0.3");
            Assert.AreEqual(0, resources.GetAmount(Water));
        }

        [Test]
        public void TrySpend_NotEnough_TakesNothing()
        {
            var resources = Create();

            Assert.IsFalse(resources.TrySpend(Coins, 11));
            Assert.AreEqual(10, resources.GetInt(Coins));
        }

        [Test]
        public void Add_StopsAtMax()
        {
            var resources = Create();

            double added = resources.Add(Gems, 8);

            Assert.AreEqual(5, added);
            Assert.AreEqual(5, resources.GetInt(Gems));
            Assert.IsTrue(resources.Get(Gems).IsFull);
        }

        [Test]
        public void NegativeAdd_Throws()
        {
            var resources = Create();

            Assert.Throws<ArgumentOutOfRangeException>(() => resources.Add(Coins, -1));
        }

        [Test]
        public void UnknownId_Throws()
        {
            var resources = Create();

            Assert.Throws<KeyNotFoundException>(() => resources.Add("Unknown", 1));
            Assert.IsFalse(resources.TryGet("Unknown", out _));
        }

        [Test]
        public void TrySpendCost_PaysAllOrNothing()
        {
            var resources = Create();
            resources.Add(Gems, 2);

            var tooExpensive = new[] { new GameResourceAmount(Coins, 5), new GameResourceAmount(Gems, 3) };
            Assert.IsFalse(resources.TrySpend(tooExpensive));
            Assert.AreEqual(10, resources.GetInt(Coins));
            Assert.AreEqual(2, resources.GetInt(Gems));

            var affordable = new[] { new GameResourceAmount(Coins, 5), new GameResourceAmount(Gems, 2) };
            Assert.IsTrue(resources.TrySpend(affordable));
            Assert.AreEqual(5, resources.GetInt(Coins));
            Assert.AreEqual(0, resources.GetInt(Gems));
        }

        [Test]
        public void Cost_SumsTheSameResource()
        {
            var resources = Create();

            var cost = new[] { new GameResourceAmount(Coins, 6), new GameResourceAmount(Coins, 6) };

            Assert.IsFalse(resources.Has(cost));
            Assert.IsFalse(resources.TrySpend(cost));
            Assert.AreEqual(10, resources.GetInt(Coins));
        }

        [Test]
        public void Changed_IsRaisedOnlyWhenTheAmountMoves()
        {
            var resources = Create();
            var changes = new List<GameResourceChange>();
            resources.Changed += changes.Add;
            int resourceEvents = 0;
            resources.Get(Coins).Changed += _ => resourceEvents++;

            resources.Add(Coins, 5);
            resources.Add(Coins, 0);
            resources.TrySpend(Coins, 100);

            Assert.AreEqual(1, changes.Count);
            Assert.AreEqual(1, resourceEvents);
            Assert.AreEqual(5, changes[0].Delta);
            Assert.AreEqual(Coins, changes[0].Id.Value);
        }

        [Test]
        public void Amounts_SurviveSaveAndLoad()
        {
            var resources = Create();
            resources.Add(Coins, 5);
            resources.Add(Water, 1.25);
            Assert.IsTrue(resources.IsDirty);

            resources.Save();
            Assert.IsFalse(resources.IsDirty);

            var loaded = Create();
            Assert.AreEqual(15, loaded.GetInt(Coins));
            Assert.AreEqual(1.25, loaded.GetAmount(Water));
        }

        [Test]
        public void ResourceMissingFromConfig_KeepsItsSavedAmount()
        {
            var resources = Create();
            resources.Add(Gems, 3);
            resources.Save();

            _config.Configure(new[] { new GameResourceDefinition(Coins, GameResourceValueType.Int) });
            Create().Save();

            _config.Configure(new[]
            {
                new GameResourceDefinition(Coins, GameResourceValueType.Int),
                new GameResourceDefinition(Gems, GameResourceValueType.Int, max: 5)
            });
            Assert.AreEqual(3, Create().GetInt(Gems));
        }

        [Test]
        public void DuplicateId_IsSkipped()
        {
            _config.Configure(new[]
            {
                new GameResourceDefinition(Coins, GameResourceValueType.Int, initialAmount: 1),
                new GameResourceDefinition(Coins, GameResourceValueType.Int, initialAmount: 2)
            });

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("used twice"));
            var resources = Create();

            Assert.AreEqual(1, resources.All.Count);
            Assert.AreEqual(1, resources.GetInt(Coins));
        }

        [Test]
        public void ResetAll_RestoresInitialAmounts()
        {
            var resources = Create();
            resources.Add(Coins, 40);

            resources.ResetAll();

            Assert.AreEqual(10, resources.GetInt(Coins));
            Assert.AreEqual(10, Create().GetInt(Coins));
        }

        [Test]
        public void GeneratedIds_ListEveryResource()
        {
            string source = _config.GenerateIdsSource();

            StringAssert.Contains("public const string Coins = \"Coins\";", source);
            StringAssert.Contains("public const string Water = \"Water\";", source);
            StringAssert.Contains("public const string Gems = \"Gems\";", source);
        }

        // As the game starts it: built, then loaded at boot.
        private GameResourcesService Create()
        {
            var service = new GameResourcesService(_config, _saveManager);
            service.BootInitialize();
            return service;
        }

        private sealed class MemoryStorage : IDataStorage
        {
            private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();

            public void Save(string key, byte[] data) => _files[key] = data;

            public byte[] Load(string key) => _files.TryGetValue(key, out byte[] data) ? data : null;

            public void Delete(string key) => _files.Remove(key);
        }
    }
}
