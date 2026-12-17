using System;
using DG.Tweening;
using Game.Audio;

namespace Game.TutorialSystem
{
    /// <summary>
    /// Something the player must do themselves: click, move, reach a location. Concrete tasks subscribe to a
    /// gameplay event through <see cref="ITutorialContext"/> in <see cref="ITutorialUnit.Play"/>, call the
    /// protected <c>Complete()</c> once the condition is met, and unsubscribe in <see cref="ITutorialUnit.Stop"/>.
    /// </summary>
    [Serializable]
    public abstract class TutorialTask : TutorialUnitBase
    {
        /// <summary>Pause between a task completing and its chime, so the chime lands a beat after the action that
        /// satisfied it rather than stacking right on top of it.</summary>
        private const float CompletedSoundDelay = 0.5f;

        /// <summary>Short human-readable label used by <see cref="TutorialUI"/> to list what the player still needs to do.</summary>
        public abstract string Description { get; }

        private IAudioService _audio;

        /// <summary>The task is plain serialized data with no MonoBehaviour, so the wait runs on a tween rather than
        /// a coroutine — unscaled so a paused game still lets it through.</summary>
        private Tween _completedSoundTween;

        /// <summary>
        /// Hooked here rather than in every concrete task, so the completion chime is never one a new task forgets
        /// to add. Every concrete task calls this first, so <see cref="_audio"/> is set before anything else in
        /// its own override can complete the task.
        /// </summary>
        public override void Play(ITutorialContext context)
        {
            base.Play(context);

            _audio = context.Audio;
            OnCompleted += PlayCompletedSound;
        }

        /// <summary>Torn down with the task so a reused instance never plays the chime twice for one completion,
        /// and so a task stopped mid-delay never plays it after it is gone.</summary>
        public override void Stop(ITutorialContext ctx)
        {
            OnCompleted -= PlayCompletedSound;
            _completedSoundTween?.Kill();
            _completedSoundTween = null;

            base.Stop(ctx);
        }

        private void PlayCompletedSound()
        {
            _completedSoundTween?.Kill();
            _completedSoundTween = DOVirtual.DelayedCall(CompletedSoundDelay, PlayCompletedSoundNow, ignoreTimeScale: true);
        }

        private void PlayCompletedSoundNow()
        {
            _completedSoundTween = null;
            _audio?.Play(SoundId.UiTaskCompleted);
        }
    }
}
