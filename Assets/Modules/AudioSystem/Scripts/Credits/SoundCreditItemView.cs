using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Audio.Credits
{
    /// <summary>One row of the <see cref="SoundCreditsList"/>: a sound, who made it and under which license.</summary>
    public class SoundCreditItemView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _soundName;
        [SerializeField] private TextMeshProUGUI _author;
        [SerializeField] private TextMeshProUGUI _license;

        [Tooltip("Opens the credit's author page. Hidden when the credit has no link.")]
        [SerializeField] private Button _openLicenseButton;

        [Header("Formats")]
        [Tooltip("{0} is replaced with the value from the sound's credit.")]
        [SerializeField] private string _soundNameFormat = "{0}";
        [SerializeField] private string _authorFormat = "{0}";
        [SerializeField] private string _licenseFormat = "{0}";

        private string _url;

        private void Awake()
        {
            _openLicenseButton.onClick.AddListener(OpenUrl);
        }

        public void Bind(SoundCredit credit)
        {
            _soundName.text = string.Format(_soundNameFormat, credit.SoundName);
            _author.text = string.Format(_authorFormat, credit.Author);
            _license.text = string.Format(_licenseFormat, credit.License);

            _url = credit.AuthorUrl;
            _openLicenseButton.gameObject.SetActive(!string.IsNullOrWhiteSpace(_url));
        }

        private void OpenUrl()
        {
            Application.OpenURL(_url);
        }
    }
}
