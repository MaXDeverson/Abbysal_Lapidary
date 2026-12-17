using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Audio.Credits
{
    /// <summary>
    /// The sound part of a credits screen. Walks every <see cref="SoundsGroup"/> the <see cref="AudioSystemConfig"/>
    /// loads and spawns one <see cref="SoundCreditItemView"/> per credit of every <see cref="SoundDefinition"/> marked
    /// as containing copyrighted material. Opened again, the scroll starts from the top.
    /// </summary>
    /// <remarks>
    /// Rows follow the order of the banks in the config, then the order of the sounds inside each bank. A source
    /// credited on several sounds — one recording cut into two sounds, say — is listed once. The banks come from the
    /// config itself, so a sound the game can play is never left out of the credits.
    /// </remarks>
    public class SoundCreditsList : MonoBehaviour
    {
        [Tooltip("The config whose sound groups are credited.")]
        [SerializeField] private AudioSystemConfig _config;

        [SerializeField] private SoundCreditItemView _itemPrefab;

        [Tooltip("Where the rows are spawned. Everything inside it is replaced by the rows, so rows left there to " +
                 "preview the layout are fine.")]
        [SerializeField] private Transform _container;

        [Tooltip("Optional. Shown only when there is at least one sound credit: the heading above the rows, say.")]
        [SerializeField] private GameObject _section;

        [Tooltip("Optional. Scrolled back to the top every time the list is shown.")]
        [SerializeField] private ScrollRect _scrollRect;

        private bool _isBuilt;

        private void OnEnable()
        {
            if (!_isBuilt)
                Build();

            ScrollToTop();
        }

        private void Build()
        {
            _isBuilt = true;

            // Rows left in the prefab to preview the layout are not real credits.
            for (int i = _container.childCount - 1; i >= 0; i--)
                Destroy(_container.GetChild(i).gameObject);

            int count = 0;
            if (_config == null)
                Debug.LogError("[SoundCreditsList] No audio config is assigned, so there is nobody to credit.", this);
            else
                count = SpawnRows();

            if (_section != null)
                _section.SetActive(count > 0);
        }

        private int SpawnRows()
        {
            var listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SoundsGroup group in _config.Groups)
            {
                if (group == null)
                    continue;

                foreach (SoundDefinition definition in group.Sounds)
                {
                    if (definition == null || !definition.ContainsCopyright)
                        continue;

                    foreach (SoundCredit credit in definition.Credits)
                    {
                        if (credit == null || credit.IsEmpty || !listed.Add(KeyOf(credit)))
                            continue;

                        Instantiate(_itemPrefab, _container).Bind(credit);
                    }
                }
            }

            return listed.Count;
        }

        // Every field takes part, so two copies of one credit that disagree (a license corrected on one sound only)
        // both stay on screen instead of one silently hiding the other.
        private static string KeyOf(SoundCredit credit) =>
            $"{credit.SoundName?.Trim()}\n{credit.Author?.Trim()}\n{credit.License?.Trim()}\n{credit.AuthorUrl?.Trim()}";

        private void ScrollToTop()
        {
            if (_scrollRect == null)
                return;

            // The rows may have just been spawned: the content has to take their size before it is scrolled.
            LayoutRebuilder.ForceRebuildLayoutImmediate(_scrollRect.content);
            _scrollRect.StopMovement();
            _scrollRect.verticalNormalizedPosition = 1f;
        }
    }
}
