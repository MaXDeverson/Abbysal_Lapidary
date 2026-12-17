using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.GameResources
{
    /// <summary>
    /// What a resource is: its id, kind of number, icon, prefab and limits. One entry of
    /// <see cref="GameResourcesConfig"/>; the amount the player has lives in <see cref="GameResource"/>, never here.
    /// </summary>
    [Serializable]
    public sealed class GameResourceDefinition
    {
        private const string Row = "Row";
        private const string Fields = Row + "/Fields";

        [HorizontalGroup(Row, 70), PreviewField(70, ObjectFieldAlignment.Left), HideLabel]
        [Tooltip("The picture of the resource for the UI (an Image).")]
        [SerializeField] private Sprite _icon;

        [VerticalGroup(Fields), LabelWidth(100)]
        [Tooltip("The key saves and code use. Letters, digits and _, starting with a letter. Renaming it loses every " +
                 "player's amount of the resource.")]
        [ValidateInput(nameof(IsValidId), "Letters, digits and _, starting with a letter.")]
        [SerializeField] private string _id;

        [VerticalGroup(Fields), LabelWidth(100)]
        [Tooltip("What the UI calls the resource. Empty: the id.")]
        [SerializeField] private string _displayName;

        [VerticalGroup(Fields), LabelWidth(100), EnumToggleButtons]
        [OnValueChanged(nameof(Normalize))]
        [SerializeField] private GameResourceValueType _valueType = GameResourceValueType.Int;

        [VerticalGroup(Fields), LabelWidth(100), AssetsOnly]
        [Tooltip("What the resource looks like in the world: a pickup, a pile, a flying coin.")]
        [SerializeField] private GameObject _prefab;

        [VerticalGroup(Fields), LabelWidth(100), MinValue(0)]
        [Tooltip("The amount a new player starts with.")]
        [OnValueChanged(nameof(Normalize))]
        [SerializeField] private double _initialAmount;

        [VerticalGroup(Fields), LabelWidth(100), ToggleLeft]
        [Tooltip("The amount never goes above Max: whatever is added past it is lost.")]
        [OnValueChanged(nameof(Normalize))]
        [SerializeField] private bool _hasMax;

        [VerticalGroup(Fields), LabelWidth(100), ShowIf(nameof(_hasMax)), MinValue(0)]
        [OnValueChanged(nameof(Normalize))]
        [SerializeField] private double _max = 100;

        public GameResourceDefinition()
        {
        }

        internal GameResourceDefinition(string id, GameResourceValueType valueType, double initialAmount = 0,
            double? max = null)
        {
            _id = id;
            _valueType = valueType;
            _initialAmount = initialAmount;
            _hasMax = max.HasValue;
            _max = max ?? 0;
            Normalize();
        }

        public GameResourceId Id => new GameResourceId(_id);

        public string DisplayName => string.IsNullOrWhiteSpace(_displayName) ? _id : _displayName;

        public GameResourceValueType ValueType => _valueType;

        public bool IsInteger => _valueType == GameResourceValueType.Int;

        public Sprite Icon => _icon;

        public GameObject Prefab => _prefab;

        public double InitialAmount => Clamp(NormalizeAmount(_initialAmount));

        public bool HasMax => _hasMax;

        /// <summary>The highest amount; <see cref="double.PositiveInfinity"/> when there is no limit.</summary>
        public double Max => _hasMax ? _max : double.PositiveInfinity;

        /// <summary>Rounds the amount to whole units for an integer resource; leaves it as it is for a float one.</summary>
        public double NormalizeAmount(double amount)
        {
            return IsInteger ? Math.Round(amount, MidpointRounding.AwayFromZero) : amount;
        }

        /// <summary>Keeps the amount between 0 and <see cref="Max"/>.</summary>
        public double Clamp(double amount)
        {
            if (double.IsNaN(amount) || amount < 0)
                return 0;

            return amount > Max ? Max : amount;
        }

        public override string ToString()
        {
            return DisplayName;
        }

        internal static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || !char.IsLetter(id[0]))
                return false;

            foreach (char c in id)
            {
                if (!char.IsLetterOrDigit(c) && c != '_')
                    return false;
            }

            return true;
        }

        private void Normalize()
        {
            if (IsInteger)
            {
                // A whole-unit resource with a max of 2.5 or a start of 0.5 would stop being whole.
                _initialAmount = Math.Round(_initialAmount, MidpointRounding.AwayFromZero);
                _max = Math.Floor(_max);
            }

            if (_hasMax && _initialAmount > _max)
                _initialAmount = _max;
        }
    }
}
