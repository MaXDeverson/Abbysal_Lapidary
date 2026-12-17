namespace Game.Audio
{
    /// <summary>
    /// What to do when a sound is asked for while it is already playing its maximum number of instances.
    /// </summary>
    public enum SoundLimitPolicy
    {
        /// <summary>
        /// Drop the new request and leave what is already playing alone. Right for layered one-shots — a fourth
        /// simultaneous footstep adds nothing but mud.
        /// </summary>
        SkipNew = 0,

        /// <summary>
        /// Stop the instance that started earliest and play the new one in its place. Right for sounds where the
        /// latest event is the one that matters — a re-triggered alarm, a weapon that must always answer the press.
        /// </summary>
        StealOldest = 1,
    }
}
