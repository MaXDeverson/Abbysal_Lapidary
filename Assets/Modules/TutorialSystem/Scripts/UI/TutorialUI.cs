using System.Collections.Generic;
using DG.Tweening;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Presentation layer for a running tutorial. Subscribes to <see cref="TutorialManager"/> events only — the
    /// manager holds no reference back to this class, so several alternative views (this one, a minimal HUD
    /// hint, an accessibility view, ...) can all listen to the same manager without any logic changes.
    /// </summary>
    public class TutorialUI : MonoBehaviour
    {
        [Title("References")]
        [SerializeField, Required] private TutorialManager _manager;
        [SerializeField] private GameObject _root;
        [SerializeField] private TextMeshProUGUI _stepTitleText;
        [SerializeField] private TextMeshProUGUI _progressText;
        [SerializeField] private Transform _taskListContainer;
        [SerializeField] private TutorialTaskRowView _taskRowPrefab;

        [Tooltip("Optional. Where the tutorial is at: the number of the step shown and how many there are.")]
        [SerializeField] private TextMeshProUGUI _stepCounterText;

        [Tooltip("Text of the step counter: {0} is the number of the step shown, from 1, {1} how many steps there are.")]
        [SerializeField] private string _stepCounterFormat = "TASK {0}/{1}";

        [Title("Spawn animation")]
        [SerializeField] private float _rowSpawnStagger = 0.08f;

        private readonly List<TutorialTaskRowView> _spawnedRows = new();
        private Sequence _hideSequence;
        private TutorialStepBase _pendingContentStep;

        private void OnEnable()
        {
            if (_manager == null)
            {
                Debug.LogWarning("[TutorialUI] Manager reference is not set.");
                return;
            }

            _manager.OnStepStarted += HandleStepStarted;
            _manager.OnStepContentStarted += HandleStepContentStarted;
            _manager.OnProgressUpdated += HandleProgressUpdated;
            _manager.OnTutorialCompleted += HandleTutorialCompleted;

            SetVisible(false);
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            KillHideSequence();

            if (_manager == null)
                return;

            _manager.OnStepStarted -= HandleStepStarted;
            _manager.OnStepContentStarted -= HandleStepContentStarted;
            _manager.OnProgressUpdated -= HandleProgressUpdated;
            _manager.OnTutorialCompleted -= HandleTutorialCompleted;
        }

        /// <summary>
        /// Clears the board for the incoming step. The tasks themselves are only listed on
        /// <see cref="HandleStepContentStarted"/>, since a step may hold them back behind a delay, and a list shown
        /// before that would advertise tasks that are not live yet.
        /// </summary>
        private void HandleStepStarted(TutorialStepBase step)
        {
            // Drop any content queued behind a previous transition — this new step supersedes it.
            _pendingContentStep = null;

            // Animate the previous step's rows out before the root goes dark, then clear them once the tween ends.
            AnimateHide();
        }

        private void HandleStepContentStarted(TutorialStepBase step)
        {
            // The step's content event fires in the same frame as OnStepStarted for a regular step, i.e. while the
            // outgoing rows are still animating out. Showing the new rows now would overlap the two animations and
            // flash the next task in mid-close, so queue the content and let AnimateHide reveal it once the closing
            // animation has fully played.
            if (_hideSequence != null && _hideSequence.IsActive())
            {
                _pendingContentStep = step;
                return;
            }

            ShowStepContent(step);
        }

        private void ShowStepContent(TutorialStepBase step)
        {
            // A step with no tasks has nothing to list, so the
            // panel stays hidden instead of flashing an empty "0/0" board.
            SetVisible(step.Tasks.Count > 0);

            if (_stepTitleText != null)
                _stepTitleText.text = step.Id;

            if (_stepCounterText != null)
            {
                // Shown while the panel is, so it never counts a step whose content has not started yet.
                var index = _manager.CurrentStepIndex;
                _stepCounterText.text = index >= 0
                    ? string.Format(_stepCounterFormat, index + 1, _manager.StepCount)
                    : string.Empty;
            }

            RebuildTaskRows(step);
        }

        private void HandleProgressUpdated(TutorialStepBase step, int completed, int total)
        {
            // While the panel is closing its rows belong to the outgoing step and are fading out; re-applying the
            // incoming step's progress onto them would toggle checkmarks mid-fade. The queued content will render
            // them fresh once the close finishes.
            if (_hideSequence != null && _hideSequence.IsActive())
                return;

            if (_progressText != null)
                _progressText.text = $"{completed}/{total}";

            for (var i = 0; i < _spawnedRows.Count && i < step.Tasks.Count; i++)
            {
                _spawnedRows[i].SetLabel(step.Tasks[i].Description);
                _spawnedRows[i].SetCompleted(step.Tasks[i].State == TutorialUnitState.Completed);
            }
        }

        private void HandleTutorialCompleted() => AnimateHide();

        /// <summary>
        /// Plays every spawned row's despawn animation and only disables the panel root once the last one finishes,
        /// so the closing animation is always seen in full. Falls back to an instant hide when there is nothing on
        /// screen or the rows animate instantly (zero duration).
        /// </summary>
        private void AnimateHide()
        {
            KillHideSequence();

            if (_root == null || !_root.activeSelf || _spawnedRows.Count == 0)
            {
                SetVisible(false);
                ClearTaskRows();
                FlushPendingContent();
                return;
            }

            Sequence sequence = DOTween.Sequence().SetUpdate(true);
            var joined = 0;

            for (var i = 0; i < _spawnedRows.Count; i++)
            {
                var row = _spawnedRows[i];
                if (row == null)
                    continue;

                var tween = row.PlayDespawnAnimation(delay: i * _rowSpawnStagger);
                if (tween != null)
                {
                    sequence.Join(tween);
                    joined++;
                }
            }

            if (joined == 0)
            {
                sequence.Kill();
                SetVisible(false);
                ClearTaskRows();
                FlushPendingContent();
                return;
            }

            sequence.OnComplete(() =>
            {
                _hideSequence = null;
                SetVisible(false);
                ClearTaskRows();
                FlushPendingContent();
            });

            _hideSequence = sequence;
        }

        /// <summary>Shows the step whose content event arrived while the panel was mid-close, if any.</summary>
        private void FlushPendingContent()
        {
            if (_pendingContentStep == null)
                return;

            var step = _pendingContentStep;
            _pendingContentStep = null;
            ShowStepContent(step);
        }

        private void KillHideSequence()
        {
            _hideSequence?.Kill();
            _hideSequence = null;
        }

        private void RebuildTaskRows(TutorialStepBase step)
        {
            ClearTaskRows();

            if (_taskRowPrefab == null || _taskListContainer == null)
                return;

            for (var i = 0; i < step.Tasks.Count; i++)
            {
                var task = step.Tasks[i];
                var row = Instantiate(_taskRowPrefab, _taskListContainer);
                row.SetLabel(task.Description);
                row.SetCompleted(task.State == TutorialUnitState.Completed, animate: false);
                row.PlaySpawnAnimation(delay: i * _rowSpawnStagger);
                _spawnedRows.Add(row);
            }
        }

        private void ClearTaskRows()
        {
            foreach (var row in _spawnedRows)
                if (row != null) Destroy(row.gameObject);

            _spawnedRows.Clear();
        }

        private void SetVisible(bool visible)
        {
            if (_root != null)
                _root.SetActive(visible);
        }
    }
}
