using System.Collections.Generic;
using UnityEngine;

namespace Game.TutorialSystem
{
    /// <summary>Simple <see cref="ITutorialProgressStorage"/> backed by <see cref="PlayerPrefs"/>. Default fallback when no other storage is injected.</summary>
    public class PlayerPrefsTutorialStorage : ITutorialProgressStorage
    {
        private const string CompletedStepsKey = "TutorialSystem.CompletedSteps";
        private const string LastActiveStepKey = "TutorialSystem.LastActiveStep";
        private const char Separator = ';';

        private readonly HashSet<string> _completedStepIds = new();
        private string _lastActiveStepId = string.Empty;
        private bool _isLoaded;

        /// <inheritdoc />
        public bool IsStepCompleted(string stepId)
        {
            EnsureLoaded();
            return _completedStepIds.Contains(stepId);
        }

        /// <inheritdoc />
        public void MarkStepCompleted(string stepId)
        {
            EnsureLoaded();
            _completedStepIds.Add(stepId);
            _lastActiveStepId = stepId;
        }

        /// <inheritdoc />
        public void MarkStepIncomplete(string stepId)
        {
            EnsureLoaded();
            _completedStepIds.Remove(stepId);

            if (_lastActiveStepId == stepId)
                _lastActiveStepId = string.Empty;
        }

        /// <inheritdoc />
        public string GetLastActiveStepId()
        {
            EnsureLoaded();
            return _lastActiveStepId;
        }

        /// <inheritdoc />
        public void Save()
        {
            PlayerPrefs.SetString(CompletedStepsKey, string.Join(Separator, _completedStepIds));
            PlayerPrefs.SetString(LastActiveStepKey, _lastActiveStepId ?? string.Empty);
            PlayerPrefs.Save();
        }

        /// <inheritdoc />
        public void Load()
        {
            _completedStepIds.Clear();

            var raw = PlayerPrefs.GetString(CompletedStepsKey, string.Empty);
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (var id in raw.Split(Separator))
                {
                    if (!string.IsNullOrEmpty(id))
                        _completedStepIds.Add(id);
                }
            }

            _lastActiveStepId = PlayerPrefs.GetString(LastActiveStepKey, string.Empty);
            _isLoaded = true;
        }

        private void EnsureLoaded()
        {
            if (!_isLoaded)
                Load();
        }
    }
}
