using System;
using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Actions
{
    /// <summary>
    /// Shows the tutorial hand (<see cref="ITutorialHandPointer"/>) tapping the control the step asks the player to
    /// press, for as long as the step's task is not done. Several targets can be given, in order of preference: the hand
    /// taps the first one available — the upgrade button while the upgrade window is open, the HUD button that opens the
    /// window while it is closed.
    /// </summary>
    /// <remarks>
    /// The hand goes away the moment the step's last task is done (<see cref="TutorialAction.OnStepCompleted"/>), not
    /// when the next step takes over after its delay, and comes back if that task is undone.
    /// </remarks>
    [Serializable]
    public sealed class ShowHandPointerAction : TutorialAction
    {
        [LabelText("Hand Id")]
        [Tooltip("The tutorial id of the TutorialHandPointer in the scene.")]
        [SerializeField]
        private string _handId = "hand_pointer";

        [LabelText("Target Ids")]
        [Tooltip("Tutorial ids of hand targets (TutorialHandTarget or another ITutorialHandTarget), in order of " +
                 "preference: the hand taps the first one available.")]
        [SerializeField, ListDrawerSettings(ShowIndexLabels = true)]
        private List<string> _targetIds = new();

        private ITutorialHandPointer _hand;
        // Made on first use: Odin builds a deserialized action without running its constructor or field initialisers.
        private List<ITutorialHandTarget> _targets;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);

            _targets ??= new List<ITutorialHandTarget>();
            _targets.Clear();
            _hand = null;
            if (context.Entities != null && context.Entities.TryResolve(_handId, out _hand))
            {
                foreach (string id in _targetIds)
                {
                    if (context.Entities.TryResolve(id, out ITutorialHandTarget target))
                        _targets.Add(target);
                    else
                        Debug.LogWarning($"[ShowHandPointerAction] No hand target with the tutorial id '{id}' in the scene.");
                }

                _hand.Show(this, _targets);
            }
            else
            {
                Debug.LogWarning($"[ShowHandPointerAction] No hand with the tutorial id '{_handId}' in the scene.");
            }

            // Guidance only: the step waits for its tasks, never for this.
            Complete();
        }

        public override void OnStepCompleted(ITutorialContext ctx)
        {
            _hand?.Hide(this);
        }

        public override void OnStepUncompleted(ITutorialContext ctx)
        {
            if (_targets != null)
                _hand?.Show(this, _targets);
        }

        public override void Stop(ITutorialContext ctx)
        {
            _hand?.Hide(this);
            _hand = null;
            base.Stop(ctx);
        }
    }
}
