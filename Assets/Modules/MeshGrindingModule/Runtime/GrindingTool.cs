using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>
    /// Makes the mesh of this object a tool that grinds a <see cref="GrindableMesh"/>. The object may move and turn while
    /// the game runs; its mesh and scale are read once.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class GrindingTool : MonoBehaviour
    {
        private ToolShape _shape;

        /// <summary>Made the first time it is asked for.</summary>
        public ToolShape Shape =>
            _shape ??= new ToolShape(GetComponent<MeshFilter>().sharedMesh, transform.lossyScale);

        private void OnDestroy()
        {
            _shape?.Dispose();
            _shape = null;
        }
    }
}
