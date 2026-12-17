using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Ads
{
    /// <summary>
    /// Stands in for the ad network while the player has no internet: a white banner strip with a countdown and, when
    /// the countdown runs out, a full screen "Please check internet connection" notice whose OK button works only after a
    /// few seconds. Rewarded ads are never available.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Lives on <c>Prefabs/OfflineAdsProvider</c>, created by the <see cref="SwitchableAdsProvider"/> under the
    /// <c>ProjectContext</c> the first time the connection is lost. The timers run on unscaled time.
    /// </para>
    /// <para>
    /// The notice comes from the banner countdown, not from the manager's rules: it is shown on its own while the banner is
    /// on screen, and the countdown starts over once OK is pressed. A notice the manager asked for
    /// (<see cref="ShowInterstitial"/>) is the same screen. It covers the whole screen and takes every tap; it does not
    /// pause the game itself — pausing for ads is the manager's call (AdsConfig Pause Game).
    /// </para>
    /// </remarks>
    internal sealed class OfflineAdsProvider : MonoBehaviour, IAdsProvider
    {
        // Filled by GetWorldCorners: bottom left, top left, top right, bottom right.
        private static readonly Vector3[] Corners = new Vector3[4];

        [Header("Timer")]
        [SerializeField]
        [Min(1f)]
        [Tooltip("Seconds the banner counts down before the notice comes up.")]
        private float _bannerSeconds = 30f;

        [SerializeField]
        [Min(0f)]
        [Tooltip("Seconds the OK button of the notice stays disabled.")]
        private float _okDelaySeconds = 5f;

        [Header("View")]
        [SerializeField]
        [Tooltip("The white banner strip. Off until the manager shows it.")]
        private GameObject _banner;

        [SerializeField]
        [Tooltip("Seconds left on the banner, in its top right corner.")]
        private TMP_Text _bannerTimer;

        [SerializeField]
        [Tooltip("The full screen notice. Off until it is shown.")]
        private GameObject _fullscreen;

        [SerializeField]
        [Tooltip("Closes the notice; disabled for the first seconds.")]
        private Button _okButton;

        [SerializeField]
        [Tooltip("The OK button's label: 'OK (5s)' while it waits, 'OK' after.")]
        private TMP_Text _okLabel;

        private bool _bannerOnScreen;
        private float _bannerLeft;
        private bool _noticeUp;
        private float _okLeft;

        // The manager's callback while it asked for the notice; null for one the banner countdown started.
        private Action<AdStatus> _onClosed;

        // Never raised: the game's own offline screens earn nothing.
        public event Action<AdRevenue> AdPaid
        {
            add { }
            remove { }
        }

        public event Action BannerImpression
        {
            add { }
            remove { }
        }

        public string Network
        {
            get { return "offline"; }
        }

        /// <summary>Whether the full screen notice is on screen.</summary>
        internal bool IsNoticeUp
        {
            get { return _noticeUp; }
        }

        /// <summary>Seconds left on the banner countdown.</summary>
        internal float BannerSecondsLeft
        {
            get { return _bannerLeft; }
        }

        public bool IsAdAvailable(AdType type)
        {
            // Rewarded does not work offline; the notice and the strip are always there to show. A game that opens on
            // the "check your connection" notice is not a loading ad, so there is none.
            return type != AdType.Rewarded && type != AdType.LoadingAd;
        }

        public void Initialize()
        {
        }

        public void ShowBanner()
        {
            _bannerOnScreen = true;
            _bannerLeft = _bannerSeconds;
            SetActive(_banner, true);
            RefreshBannerTimer();
        }

        public void HideBanner()
        {
            _bannerOnScreen = false;
            SetActive(_banner, false);
        }

        public Rect BannerScreenArea
        {
            get
            {
                if (_banner == null || !_banner.activeInHierarchy)
                {
                    return Rect.zero;
                }

                // The strip is on a Screen Space Overlay canvas, where world space is screen pixels.
                ((RectTransform)_banner.transform).GetWorldCorners(Corners);
                return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
            }
        }

        public void ShowInterstitial(Action<AdStatus> onClosed)
        {
            if (_noticeUp || !isActiveAndEnabled)
            {
                onClosed(AdStatus.Failed);
                return;
            }

            _onClosed = onClosed;
            ShowNotice();
        }

        public void ShowRewarded(Action<AdStatus> onClosed)
        {
            onClosed(AdStatus.NotReady);
        }

        public void ShowLoadingAd(Action<AdStatus> onClosed)
        {
            onClosed(AdStatus.NotReady);
        }

        private void Awake()
        {
            // The prefab may have been saved with a panel left on while it was being edited.
            SetActive(_banner, false);
            SetActive(_fullscreen, false);
            _bannerLeft = _bannerSeconds;

            if (_okButton != null)
            {
                _okButton.onClick.AddListener(OnOkClicked);
            }
        }

        private void OnEnable()
        {
            // A notice cut short by switching this object off must not come back with it.
            if (!_noticeUp)
            {
                SetActive(_fullscreen, false);
            }
        }

        private void OnDestroy()
        {
            if (_okButton != null)
            {
                _okButton.onClick.RemoveListener(OnOkClicked);
            }
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;

            if (_noticeUp)
            {
                UpdateOk(delta);
                return;
            }

            if (!_bannerOnScreen)
            {
                return;
            }

            _bannerLeft -= delta;
            RefreshBannerTimer();
            if (_bannerLeft <= 0f)
            {
                ShowNotice();
            }
        }

        private void OnDisable()
        {
            if (_noticeUp)
            {
                // Hidden with the GameObject switching off; the panel itself is left for Awake/ShowNotice to set.
                CloseNotice(AdStatus.Failed, false);
            }
        }

        private void ShowNotice()
        {
            _noticeUp = true;
            _okLeft = _okDelaySeconds;

            SetActive(_fullscreen, true);
            if (_okButton != null)
            {
                _okButton.interactable = _okLeft <= 0f;
            }

            RefreshOkLabel();
        }

        private void UpdateOk(float delta)
        {
            if (_okLeft <= 0f)
            {
                return;
            }

            _okLeft = Mathf.Max(0f, _okLeft - delta);
            if (_okLeft <= 0f && _okButton != null)
            {
                _okButton.interactable = true;
            }

            RefreshOkLabel();
        }

        private void OnOkClicked()
        {
            if (_noticeUp && _okLeft <= 0f)
            {
                CloseNotice(AdStatus.Completed, true);
            }
        }

        private void CloseNotice(AdStatus status, bool hidePanel)
        {
            _noticeUp = false;
            _bannerLeft = _bannerSeconds;
            RefreshBannerTimer();
            if (hidePanel)
            {
                SetActive(_fullscreen, false);
            }

            Action<AdStatus> onClosed = _onClosed;
            _onClosed = null;
            if (onClosed != null)
            {
                onClosed(status);
            }
        }

        private void RefreshBannerTimer()
        {
            if (_bannerTimer != null)
            {
                _bannerTimer.text = Mathf.CeilToInt(Mathf.Max(0f, _bannerLeft)).ToString(CultureInfo.InvariantCulture);
            }
        }

        private void RefreshOkLabel()
        {
            if (_okLabel != null)
            {
                _okLabel.text = _okLeft > 0f
                    ? "OK (" + Mathf.CeilToInt(_okLeft).ToString(CultureInfo.InvariantCulture) + "s)"
                    : "OK";
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
