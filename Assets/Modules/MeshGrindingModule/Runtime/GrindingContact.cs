using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>Where a tool has just cut into a solid, and how much it took. In world space.</summary>
    public struct GrindingContact
    {
        /// <summary>The middle of the cut, on the surface between the two.</summary>
        public Vector3 Point;

        /// <summary>Out of the solid, into the tool.</summary>
        public Vector3 Normal;

        /// <summary>How wide the cut is: that of a disc, if it were one.</summary>
        public float Radius;

        /// <summary>How much of the solid is gone.</summary>
        public float Volume;
    }
}
