using System;
using System.Collections.Generic;
using Game.SaveSystem;

namespace Game.GameResources
{
    /// <summary>
    /// The saved amounts, by id. A list and not a dictionary: <c>JsonUtility</c> does not save dictionaries.
    /// The game registers it with <see cref="SaveManager.Register{T}"/> at boot.
    /// </summary>
    public class GameResourcesData : ISavableData
    {
        public List<GameResourceSaveEntry> Resources = new List<GameResourceSaveEntry>();
    }

    [Serializable]
    public class GameResourceSaveEntry
    {
        public string Id;
        public double Amount;
    }
}
