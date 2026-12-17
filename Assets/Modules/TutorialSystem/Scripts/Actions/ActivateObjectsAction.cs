using System;
using Sirenix.OdinInspector;
using UnityEngine;

namespace Game.TutorialSystem.Actions
{
    /// <summary>
    /// Enables every scene object registered under <see cref="_objectsId"/> in the
    /// <see cref="TutorialObjectGroupManager"/>. Optionally disables them again when the step stops.
    /// </summary>
    [Serializable]
    public sealed class ActivateObjectsAction : TutorialAction
    {
        [LabelText("Objects Id")]
        [SerializeField]
        private string _objectsId;

        [LabelText("Deactivate On Stop")]
        [Tooltip("Disables the objects again when the step stops this action. Leave off to keep them enabled permanently.")]
        [SerializeField]
        private bool _deactivateOnStop;

        public override void Play(ITutorialContext context)
        {
            base.Play(context);
            context.ObjectGroups?.Activate(_objectsId);
            Complete();
        }

        public override void Stop(ITutorialContext ctx)
        {
            if (_deactivateOnStop)
                ctx.ObjectGroups?.Deactivate(_objectsId);

            base.Stop(ctx);
        }
    }
}
