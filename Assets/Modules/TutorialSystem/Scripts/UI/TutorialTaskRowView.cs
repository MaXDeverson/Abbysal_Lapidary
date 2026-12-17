using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.TutorialSystem
{
    /// <summary>Single row in <see cref="TutorialUI"/>'s task list: a label plus a completion checkmark.</summary>
    public class TutorialTaskRowView : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI _label;
        [SerializeField] private GameObject _checkmark;
        [SerializeField] private Image _checkmarkBackground;

        [Header("Checkmark animation")]
        [SerializeField] private float _checkmarkAnimationDuration = 0.35f;
        [SerializeField] private float _checkmarkScale = 1f;
        [SerializeField] private Ease _checkmarkEase = Ease.OutBack;

        [Header("Completion punch")]
        [Tooltip("How much the whole row swells as its checkmark pops in: 0.1 is a tenth of its size. 0 keeps it still.")]
        [SerializeField, Min(0f)] private float _completedPunch = 0.12f;
        [SerializeField, Min(0f)] private float _completedPunchDuration = 0.4f;

        [Header("Completion color")]
        [SerializeField] private Color _completedColor = new Color(0.29f, 0.79f, 0.36f, 1f);
        [SerializeField] private float _colorAnimationDuration = 0.25f;

        [Header("Spawn animation")]
        [SerializeField] private float _spawnAnimationDuration = 0.3f;
        [SerializeField] private float _spawnFromScale = 0.6f;
        [SerializeField] private Ease _spawnEase = Ease.OutBack;

        [Header("Despawn animation")]
        [SerializeField] private float _despawnAnimationDuration = 0.2f;
        [SerializeField] private Ease _despawnEase = Ease.InBack;

        private Tween _completionTween;
        private Tween _spawnTween;
        private CanvasGroup _canvasGroup;
        private Color _labelDefaultColor = Color.white;
        private Color _checkmarkBackgroundDefaultColor = Color.white;
        private bool _defaultColorsCached;
        private bool _completed;

        private void Awake()
        {
            CacheDefaultColors();
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        private void OnDestroy()
        {
            KillCompletionTween();
            KillSpawnTween();
        }

        /// <summary>Sets the row's description text.</summary>
        public void SetLabel(string text)
        {
            if (_label != null)
                _label.text = text;
        }

        /// <summary>
        /// Toggles the completion checkmark. When <paramref name="animate"/> is true and the row just became
        /// completed, the checkmark pops in with a scale tween while the label and checkmark background fade to
        /// green; pass false to apply the state instantly (e.g. when the list is rebuilt for a step that already
        /// has completed tasks).
        /// </summary>
        public void SetCompleted(bool completed, bool animate = true)
        {
            if (_checkmark == null)
                return;

            // Progress updates re-apply the state of every row, so only react to actual changes — otherwise the
            // tween would restart on each update and never finish.
            if (_completed == completed && _checkmark.activeSelf == completed)
                return;

            CacheDefaultColors();
            _completed = completed;
            KillCompletionTween();

            if (!completed)
            {
                _checkmark.SetActive(false);
                ApplyColorsInstant(false);
                return;
            }

            _checkmark.SetActive(true);

            if (!animate || _checkmarkAnimationDuration <= 0f)
            {
                _checkmark.transform.localScale = Vector3.one * _checkmarkScale;
                ApplyColorsInstant(true);
                return;
            }

            _checkmark.transform.localScale = Vector3.zero;

            Sequence sequence = DOTween.Sequence().SetUpdate(true);
            sequence.Join(_checkmark.transform
                .DOScale(Vector3.one * _checkmarkScale, _checkmarkAnimationDuration)
                .SetEase(_checkmarkEase));

            // Swells around the scale the row has and settles back to it.
            if (_completedPunch > 0f && _completedPunchDuration > 0f)
                sequence.Join(transform.DOPunchScale(Vector3.one * _completedPunch, _completedPunchDuration, 6, 0.6f));

            if (_colorAnimationDuration > 0f)
            {
                if (_label != null)
                    sequence.Join(ColorTo(_label, _completedColor, _colorAnimationDuration));
                if (_checkmarkBackground != null)
                    sequence.Join(ColorTo(_checkmarkBackground, _completedColor, _colorAnimationDuration));
            }
            else
            {
                ApplyColorsInstant(true);
            }

            _completionTween = sequence;
        }

        /// <summary>
        /// Pops the row in when it is first added to the list: it scales up from <see cref="_spawnFromScale"/> while
        /// fading from transparent to opaque. Pass a <paramref name="delay"/> to stagger several rows so the list
        /// cascades in instead of appearing at once. Only scale and alpha are animated (not position), since the
        /// container's <c>VerticalLayoutGroup</c> drives anchored position and would fight a movement tween.
        /// </summary>
        public void PlaySpawnAnimation(float delay = 0f)
        {
            KillSpawnTween();

            if (_spawnAnimationDuration <= 0f)
                return;

            Vector3 targetScale = transform.localScale;

            transform.localScale = targetScale * _spawnFromScale;
            if (_canvasGroup != null)
                _canvasGroup.alpha = 0f;

            Sequence sequence = DOTween.Sequence().SetUpdate(true);
            sequence.AppendInterval(delay);
            sequence.Append(transform.DOScale(targetScale, _spawnAnimationDuration).SetEase(_spawnEase));
            if (_canvasGroup != null)
                sequence.Join(FadeTo(_canvasGroup, 1f, _spawnAnimationDuration).SetEase(Ease.OutQuad));

            _spawnTween = sequence;
        }

        /// <summary>
        /// Reverse of <see cref="PlaySpawnAnimation"/>: the row scales down to <see cref="_spawnFromScale"/> and fades
        /// out. Returns the tween so the caller can wait for every row to finish before disabling the panel root, and
        /// honours the same staggered <paramref name="delay"/>. Returns <c>null</c> when the duration is zero, meaning
        /// the caller should treat the hide as instant.
        /// </summary>
        public Tween PlayDespawnAnimation(float delay = 0f)
        {
            KillSpawnTween();

            if (_despawnAnimationDuration <= 0f)
                return null;

            Sequence sequence = DOTween.Sequence().SetUpdate(true);
            sequence.AppendInterval(delay);
            sequence.Append(transform.DOScale(transform.localScale * _spawnFromScale, _despawnAnimationDuration)
                .SetEase(_despawnEase));
            if (_canvasGroup != null)
                sequence.Join(FadeTo(_canvasGroup, 0f, _despawnAnimationDuration).SetEase(Ease.InQuad));

            _spawnTween = sequence;
            return sequence;
        }

        private void KillSpawnTween()
        {
            _spawnTween?.Kill();
            _spawnTween = null;
        }

        private void CacheDefaultColors()
        {
            if (_defaultColorsCached)
                return;

            if (_label != null)
                _labelDefaultColor = _label.color;
            if (_checkmarkBackground != null)
                _checkmarkBackgroundDefaultColor = _checkmarkBackground.color;

            _defaultColorsCached = true;
        }

        private void ApplyColorsInstant(bool completed)
        {
            if (_label != null)
                _label.color = completed ? _completedColor : _labelDefaultColor;
            if (_checkmarkBackground != null)
                _checkmarkBackground.color = completed ? _completedColor : _checkmarkBackgroundDefaultColor;
        }

        private void KillCompletionTween()
        {
            _completionTween?.Kill();
            _completionTween = null;
        }

        // DOTween's UI shortcuts (DOColor, DOFade) live in DOTweenModuleUI under Plugins, i.e. in
        // Assembly-CSharp-firstpass, which an asmdef cannot reference — so the same tweens are built by hand.
        private static Tween ColorTo(Graphic graphic, Color target, float duration) =>
            DOTween.To(() => graphic.color, value => graphic.color = value, target, duration).SetTarget(graphic);

        private static Tween FadeTo(CanvasGroup group, float target, float duration) =>
            DOTween.To(() => group.alpha, value => group.alpha = value, target, duration).SetTarget(group);
    }
}
