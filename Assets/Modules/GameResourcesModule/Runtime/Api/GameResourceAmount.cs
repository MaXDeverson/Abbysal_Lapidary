using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.GameResources
{
    /// <summary>
    /// An amount of one resource: a price, a reward. Serializable, so other configs keep costs as lists of these:
    /// <c>[SerializeField] private List&lt;GameResourceAmount&gt; _cost;</c>
    /// </summary>
    [Serializable]
    public struct GameResourceAmount
    {
        [HorizontalGroup, HideLabel]
        [SerializeField] private GameResourceId _id;

        [HorizontalGroup(90), HideLabel, MinValue(0)]
        [SerializeField] private double _amount;

        public GameResourceAmount(GameResourceId id, double amount)
        {
            _id = id;
            _amount = amount;
        }

        public GameResourceId Id => _id;

        public double Amount => _amount;

        public override string ToString()
        {
            return $"{_amount} {_id}";
        }
    }
}
