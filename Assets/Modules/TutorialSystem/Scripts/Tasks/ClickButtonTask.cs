using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Tasks
{
    /// <summary>Completes as soon as the player clicks the target button.</summary>
    [Serializable]
    public sealed class ClickButtonTask : TutorialTask
    {
        [LabelText("Target Id")]
        [SerializeField]
        private string _targetId;

        [LabelText("Description")]
        [SerializeField]
        private string _description = "Click the button";

        private Action _onClicked;

        public override string Description => _description;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);
            _onClicked = Complete;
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
    }
}
