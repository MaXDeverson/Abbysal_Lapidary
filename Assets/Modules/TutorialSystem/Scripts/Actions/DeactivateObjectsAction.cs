using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Actions
{
    /// <summary>
    /// Disables every scene object registered under <see cref="_objectsId"/> in the
    /// <see cref="TutorialObjectGroupManager"/>. Optionally re-enables them again when the step stops.
    /// </summary>
    [Serializable]
    public sealed class DeactivateObjectsAction : TutorialAction
    {
        [LabelText("Objects Id")]
        [SerializeField]
        private string _objectsId;

        [LabelText("Re-activate On Stop")]
        [Tooltip("Enables the objects again when the step stops this action. Leave off to disable them permanently.")]
        [SerializeField]
        private bool _reactivateOnStop;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);
            context.ObjectGroups?.Deactivate(_objectsId);
            Complete();
        }

        public override void Stop(ITutorialContext ctx)
        {
            if (_reactivateOnStop)
                ctx.ObjectGroups?.Activate(_objectsId);

            base.Stop(ctx);
        }
    }
}
