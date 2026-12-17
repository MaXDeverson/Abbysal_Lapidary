using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Actions
{
    /// <summary>
    /// Shows the tutorial arrow (<see cref="ITutorialArrowTip"/>) over what the step asks the player to use, or where to
    /// go, for as long as the step's task is not done. Several targets can be given, in order of preference: the arrow
    /// points at the first one available — the NEXT button while the player is at the bench, the bench itself while
    /// the player walks.
    /// </summary>
    /// <remarks>
    /// The arrow goes away the moment the step's last task is done (<see cref="TutorialAction.OnStepCompleted"/>), not
    /// when the next step takes over after its delay, and comes back if that task is undone.
    /// </remarks>
    [Serializable]
    public sealed class ShowArrowTipAction : TutorialAction
    {
        [LabelText("Arrow Id")]
        [Tooltip("The tutorial id of the TutorialArrowTip in the scene.")]
        [SerializeField]
        private string _arrowId = "arrow_tip";

        [LabelText("Target Ids")]
        [Tooltip("Tutorial ids of TutorialArrowTargets, in order of preference: the arrow points at the first one available.")]
        [SerializeField, ListDrawerSettings(ShowIndexLabels = true)]
        private List<string> _targetIds = new();

        private ITutorialArrowTip _arrow;
        // Made on first use: Odin builds a deserialized action without running its constructor or field initialisers.
        private List<ITutorialArrowTarget> _targets;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);

            _targets ??= new List<ITutorialArrowTarget>();
            _targets.Clear();
            _arrow = null;
            if (context.Entities != null && context.Entities.TryResolve(_arrowId, out _arrow))
            {
                foreach (string id in _targetIds)
                {
                    if (context.Entities.TryResolve(id, out ITutorialArrowTarget target))
                        _targets.Add(target);
                    else
                        Debug.LogWarning($"[ShowArrowTipAction] No arrow target with the tutorial id '{id}' in the scene.");
                }

                _arrow.Show(this, _targets);
            }
            else
            {
                Debug.LogWarning($"[ShowArrowTipAction] No arrow with the tutorial id '{_arrowId}' in the scene.");
            }

            // Guidance only: the step waits for its tasks, never for this.
            Complete();
        }

        public override void OnStepCompleted(ITutorialContext ctx)
        {
            _arrow?.Hide(this);
        }

        public override void OnStepUncompleted(ITutorialContext ctx)
        {
            if (_targets != null)
                _arrow?.Show(this, _targets);
        }

        public override void Stop(ITutorialContext ctx)
        {
            _arrow?.Hide(this);
            _arrow = null;
            base.Stop(ctx);
        }
    }
}
