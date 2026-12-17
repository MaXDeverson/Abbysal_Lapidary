using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Actions
{
    /// <summary>Highlights a scene target (resolved by id) for as long as the step is active.</summary>
    [Serializable]
    public sealed class HighlightButtonAction : TutorialAction
    {
        [LabelText("Target Id")]
        [SerializeField]
        private string _targetId;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);
            context.UI.Highlight(_targetId);
            Complete();
        }

        public override void Stop(ITutorialContext ctx)
        {
            ctx.UI.ClearHighlight(_targetId);
            base.Stop(ctx);
        }
    }
}
