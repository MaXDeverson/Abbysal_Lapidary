using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>
    /// Holds a solid back while a tool grinds it: it only goes on as fast as the tool takes the material away, so that a
    /// wide face sinks in slower than a sharp corner. Where the tool does not cut, the solid moves freely.
    /// </summary>
    public sealed class GrindingResistance
    {
        private const int MaxFreeSteps = 24;
        private const int MaxSteps = 32;

        // In cells: how far a solid that moves freely may go into the tool before it is noticed.
        private const float FreeStep = 0.5f;

        // Seconds: what a hard hit took at once is waited for, but not so long that it feels stuck.
        private const float MaxDebt = 0.25f;

        // Part of the frame that is not worth one more step.
        private const float SmallestTime = 0.1f;

        private GrindingContact _contact;
        private bool _isTouching;
        private float _volumePerDistance;
        private float _debt;

        /// <summary>World units per second the solid moves through the tool at most, however little there is to grind.</summary>
        public float MaxSpeed { get; set; } = 0.02f;

        /// <summary>Volume the tool takes away in a second at most.</summary>
        public float VolumePerSecond { get; set; } = float.PositiveInfinity;

        /// <summary>The solid is not pushed in this frame.</summary>
        public void Rest(float deltaTime)
        {
            _debt = Mathf.Max(0f, _debt - deltaTime);
        }

        public void Reset()
        {
            _isTouching = false;
            _volumePerDistance = 0f;
            _debt = 0f;
        }

        /// <summary>Moves the solid to the pose, or as far towards it as it gets in this time. The tool is not held back.</summary>
        /// <param name="solidTo">Comes back as the pose the solid has got to.</param>
        /// <param name="contact">Where it was ground; only set if it was.</param>
        /// <returns>False if the tool did not touch the solid and it is as it was.</returns>
        public bool Grind(
            GrindingSolid solid,
            ToolShape tool,
            Pose solidFrom,
            ref Pose solidTo,
            Pose toolFrom,
            Pose toolTo,
            float deltaTime,
            out GrindingContact contact)
        {
            contact = default;

            if (_isTouching && IsMovingAway(solidFrom, solidTo))
                Reset();

            float distance = solid.Travel(solidFrom, solidTo, solidTo.position);
            float freeStep = Mathf.Max(solid.CellSize * FreeStep, distance / MaxFreeSteps);
            float time = deltaTime - _debt;
            float travelled = 0f;
            bool changed = false;

            Pose pose = solidFrom;
            Pose toolPose = toolFrom;
            for (int i = 0; i < MaxSteps && travelled < distance && time > deltaTime * SmallestTime; i++)
            {
                float step = Mathf.Min(_isTouching ? time * GetSpeed() : freeStep, distance - travelled);
                travelled += step;

                // The last step is exact, so that nothing is left of it for the next frame.
                float t = distance - travelled > distance * 1e-4f ? travelled / distance : 1f;
                if (t >= 1f)
                    travelled = distance;

                Pose nextPose = GrindingSolid.Interpolate(solidFrom, solidTo, t);
                Pose nextToolPose = GrindingSolid.Interpolate(toolFrom, toolTo, t);
                _isTouching = solid.Grind(tool, pose, nextPose, toolPose, nextToolPose);
                pose = nextPose;
                toolPose = nextToolPose;

                if (!_isTouching)
                    continue;

                changed = true;
                Add(ref contact, solid.Contact);
                _contact = solid.Contact;
                _volumePerDistance = _contact.Volume / step;
                time -= Mathf.Max(step / MaxSpeed, _contact.Volume / VolumePerSecond);
            }

            _debt = Mathf.Clamp(-time, 0f, MaxDebt);

            // The rest of the way of the tool; also the only step if nothing but the tool moves.
            if ((distance <= 0f || !toolPose.Equals(toolTo)) && solid.Grind(tool, pose, pose, toolPose, toolTo))
            {
                changed = true;
                Add(ref contact, solid.Contact);
            }

            if (distance > 0f)
                solidTo = pose;
            return changed;
        }

        private float GetSpeed()
        {
            return _volumePerDistance > 0f
                ? Mathf.Min(MaxSpeed, VolumePerSecond / _volumePerDistance)
                : MaxSpeed;
        }

        private bool IsMovingAway(Pose from, Pose to)
        {
            Vector3 local = Quaternion.Inverse(from.rotation) * (_contact.Point - from.position);
            Vector3 moved = to.position + to.rotation * local;
            return Vector3.Dot(moved - _contact.Point, _contact.Normal) <= 0f;
        }

        private static void Add(ref GrindingContact total, GrindingContact next)
        {
            if (next.Volume <= 0f)
                return;

            next.Volume += total.Volume;
            total = next;
        }
    }
}
