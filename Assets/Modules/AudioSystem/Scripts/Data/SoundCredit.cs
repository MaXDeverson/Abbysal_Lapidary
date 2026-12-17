using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.Audio
{
    /// <summary>
    /// Who made a piece of third-party material a <see cref="SoundDefinition"/> is built from — a freesound
    /// download, a bought pack, a track — and under which license the game may use it. The credits screen shows one
    /// row per credit.
    /// </summary>
    /// <remarks>
    /// Everything here is written the way the source's own page gives it, not the way the project renamed the clip:
    /// the credit exists so that a player, or the author, can find the original.
    /// </remarks>
    [Serializable]
    public class SoundCredit
    {
        private const string FreesoundPeopleUrl = "https://freesound.org/people/";

        [Tooltip("The title on the source's page, which is rarely the clip's name in the project.")]
        [SerializeField] private string _soundName;

        [SerializeField] private string _author;

        [Tooltip("Written exactly as the sound's page names it. The dropdown holds the common freesound ones.")]
        [SerializeField, ValueDropdown(nameof(LicenseOptions), AppendNextDrawer = true)]
        [InfoBox("NonCommercial license: the sound can not be used in a game that makes money (ads, purchases).",
            InfoMessageType.Warning, nameof(IsNonCommercial))]
        private string _license = "Creative Commons 0";

        [Tooltip("Opened by the row's Open License button. Leave empty to hide the button.")]
        [SerializeField, InlineButton(nameof(FillFreesoundUrl), "Freesound")]
        private string _authorUrl;

        public string SoundName => _soundName;
        public string Author => _author;
        public string License => _license;
        public string AuthorUrl => _authorUrl;

        /// <summary>A row that was added but never filled in; there is nothing to show for it.</summary>
        public bool IsEmpty => string.IsNullOrWhiteSpace(_soundName) && string.IsNullOrWhiteSpace(_author);

        private string Label => string.IsNullOrEmpty(_soundName) ? "<no name>" : $"{_soundName} — {_author}";

        private bool IsNonCommercial =>
            _license != null && _license.IndexOf("NonCommercial", StringComparison.OrdinalIgnoreCase) >= 0;

        private void FillFreesoundUrl()
        {
            if (!string.IsNullOrWhiteSpace(_author))
                _authorUrl = FreesoundPeopleUrl + Uri.EscapeDataString(_author.Trim()) + "/";
        }

        private static IEnumerable<string> LicenseOptions() => new[]
        {
            "Creative Commons 0",
            "Attribution 4.0",
            "Attribution 3.0",
            "Attribution NonCommercial 4.0",
        };
    }
}
