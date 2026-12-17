using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Tasks
{
    /// <summary>Completes once the player has clicked the target button a set number of times.</summary>
    [Serializable]
    public sealed class ClickButtonNTimesTask : TutorialTask
    {
        [LabelText("Target Id")]
        [SerializeField]
        private string _targetId;

        [LabelText("Required Clicks"), MinValue(1)]
        [SerializeField]
        private int _requiredClicks = 3;

        [ShowInInspector, ReadOnly, LabelText("Progress")]
        private int _currentClicks;

        private Action _onClicked;

        public override string Description => $"Click the button ({_currentClicks}/{_requiredClicks})";

        public override void Play(ITutorialContext context)
        {
            base.Play(context);
            _currentClicks = 0;
            _onClicked = HandleClicked;
            context.UI.SubscribeClick(_targetId, _onClicked);
        }

        public override void Stop(ITutorialContext ctx)
        {
            if (_onClicked != null)
            {
                ctx.UI.UnsubscribeClick(_targetId, _onClicked);
                _onClicked = null;
            }

            base.Stop(ctx);
        }

        private void HandleClicked()
        {
            _currentClicks++;

            if (_currentClicks >= _requiredClicks)
                Complete();
            else
                RaiseProgressChanged();
        }
    }
}
