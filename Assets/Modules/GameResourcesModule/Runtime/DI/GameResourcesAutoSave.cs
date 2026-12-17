using System;
using UnityEngine;
using Zenject;

namespace Game.GameResources
{
    /// <summary>
    /// Writes the resources after they change, at most once per <see cref="GameResourcesConfig.AutoSaveInterval"/>:
    /// a reward counted up can change them every frame. Saves at once when the game loses focus or quits — a mobile OS
    /// kills a game in the background without asking.
    /// </summary>
    internal sealed class GameResourcesAutoSave : IInitializable, ILateTickable, IDisposable
    {
        private readonly GameResourcesService _service;
        private readonly float _interval;
        private float _nextSaveTime;

        public GameResourcesAutoSave(GameResourcesService service, GameResourcesConfig config)
        {
            _service = service;
            _interval = config.AutoSaveInterval;
        }

        public void Initialize()
        {
            Application.focusChanged += OnFocusChanged;
            Application.quitting += SaveIfDirty;
        }

        public void LateTick()
        {
            if (!_service.IsDirty || Time.unscaledTime < _nextSaveTime)
                return;

            _service.Save();
            _nextSaveTime = Time.unscaledTime + _interval;
        }

        public void Dispose()
        {
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= SaveIfDirty;
            SaveIfDirty();
        }

        private void OnFocusChanged(bool hasFocus)
        {
            if (!hasFocus)
                SaveIfDirty();
        }

        private void SaveIfDirty()
        {
            if (_service.IsDirty)
                _service.Save();
        }
    }
}
