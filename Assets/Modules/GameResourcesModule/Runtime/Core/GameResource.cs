using System;
using System.Globalization;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.GameResources
{
    /// <summary>
    /// How much of one resource the player has. Never below 0, never above the definition's max; an integer resource
    /// stays whole — every amount passed in is rounded to whole units first.
    /// </summary>
    public sealed class GameResource
    {
        // 0.1 + 0.2 is 0.30000000000000004 in doubles: without a tolerance a price of 0.3 could not be paid with it.
        private const double Tolerance = 1e-6;

        private readonly Action<GameResourceChange> _onChanged;

        internal GameResource(GameResourceDefinition definition, Action<GameResourceChange> onChanged)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            _onChanged = onChanged;
            Amount = definition.InitialAmount;
        }

        /// <summary>Raised after every change that really moved the amount.</summary>
        public event Action<GameResourceChange> Changed;

        public GameResourceDefinition Definition { get; }

        public GameResourceId Id => Definition.Id;

        public bool IsInteger => Definition.IsInteger;

        [ShowInInspector, PreviewField(40), TableColumnWidth(50, false)]
        public Sprite Icon => Definition.Icon;

        [ShowInInspector, TableColumnWidth(140)]
        public string Name => Definition.DisplayName;

        [ShowInInspector]
        public double Amount { get; private set; }

        /// <summary>The amount in whole units: as it is for an integer resource, floored for a float one.</summary>
        public int IntAmount => Amount >= int.MaxValue ? int.MaxValue : (int)Math.Floor(Amount + Tolerance);

        public float FloatAmount => (float)Amount;

        public double Max => Definition.Max;

        public bool IsFull => Amount >= Max;

        public bool Has(double amount)
        {
            return Amount + Tolerance >= Definition.NormalizeAmount(CheckAmount(amount));
        }

        /// <returns>How much was really added: less than asked when the resource hit its max.</returns>
        public double Add(double amount)
        {
            double before = Amount;
            SetAmount(Amount + Definition.NormalizeAmount(CheckAmount(amount)));
            return Amount - before;
        }

        /// <summary>Takes the amount if there is enough of it; otherwise takes nothing.</summary>
        public bool TrySpend(double amount)
        {
            if (!Has(amount))
                return false;

            SetAmount(Amount - Definition.NormalizeAmount(amount));
            return true;
        }

        /// <summary>Sets the amount, kept between 0 and the max.</summary>
        public void Set(double amount)
        {
            if (double.IsNaN(amount))
                throw new ArgumentOutOfRangeException(nameof(amount), "The amount cannot be NaN.");

            SetAmount(Definition.NormalizeAmount(amount));
        }

        /// <summary>The amount as the UI shows it: "12" for an integer resource, "12.5" for a float one.</summary>
        public string Format()
        {
            return IsInteger
                ? IntAmount.ToString(CultureInfo.InvariantCulture)
                : Amount.ToString("0.##", CultureInfo.InvariantCulture);
        }

        public override string ToString()
        {
            return $"{Id} = {Format()}";
        }

        /// <summary>Puts a saved amount back without raising events: nobody is listening yet.</summary>
        internal void Restore(double amount)
        {
            Amount = Definition.Clamp(Definition.NormalizeAmount(amount));
        }

        private void SetAmount(double amount)
        {
            double newAmount = Definition.Clamp(amount);
            // Spending a float resource down to its last 1e-7 leaves dust that shows as 0 but blocks nothing.
            if (newAmount < Tolerance)
                newAmount = 0;

            double oldAmount = Amount;
            if (newAmount == oldAmount)
                return;

            Amount = newAmount;
            var change = new GameResourceChange(this, oldAmount, newAmount);
            Changed?.Invoke(change);
            _onChanged?.Invoke(change);
        }

        private static double CheckAmount(double amount)
        {
            if (double.IsNaN(amount) || double.IsInfinity(amount) || amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount), amount,
                    "The amount must be a finite number, 0 or more. Spend with TrySpend, not with a negative Add.");

            return amount;
        }
    }
}
