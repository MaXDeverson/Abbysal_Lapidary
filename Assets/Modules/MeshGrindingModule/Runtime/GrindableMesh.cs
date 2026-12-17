using System;
using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>
    /// Makes the mesh of this object a solid that the <see cref="Tool"/> grinds: wherever the two overlap, the object loses
    /// what is inside the tool and gets the tool's shape there. Works on a mesh of its own, the asset stays as it is.
    /// </summary>
    /// <remarks>
    /// Runs in LateUpdate, after everything that moves the object or the tool in this frame. The scale is read once, and
    /// the mesh becomes a single submesh, drawn with the first material.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter))]
    public sealed class GrindableMesh : MonoBehaviour
    {
        [SerializeField] private GrindingTool _tool;

        [Tooltip("Cells along the longest side of the mesh. More keeps smaller details and costs more time and memory.")]
        [SerializeField, Range(GrindingSolid.MinResolution, GrindingSolid.MaxResolution)] private int _resolution = 64;

        [Tooltip("Edges of a cut up to this angle, in degrees, are shaded smooth.")]
        [SerializeField, Range(0f, 90f)] private float _smoothAngle = 20f;

        [Tooltip("World size of one repeat of the material's texture on a cut.")]
        [SerializeField, Min(0.0001f)] private float _cutTextureSize = 0.1f;

        private GrindingSolid _solid;
        private Mesh _mesh;
        private Pose _pose;
        private Pose _toolPose;
        private GrindingTool _lastTool;

        /// <summary>The tool has just taken something away and the mesh has a new shape.</summary>
        public event Action Ground;

        /// <summary>What grinds the object; null for nothing.</summary>
        public GrindingTool Tool
        {
            get => _tool;
            set => _tool = value;
        }

        private void Awake()
        {
            var meshFilter = GetComponent<MeshFilter>();
            Mesh source = meshFilter.sharedMesh;

            _solid = new GrindingSolid(source, transform.lossyScale, _resolution)
            {
                SmoothAngle = _smoothAngle,
                CutTextureSize = _cutTextureSize,
            };

            _mesh = new Mesh { name = source.name + " (ground)" };
            _mesh.MarkDynamic();
            _solid.WriteTo(_mesh);
            meshFilter.sharedMesh = _mesh;
        }

        private void Start()
        {
            // Read while the scene loads rather than at the first touch.
            if (_tool != null)
                _ = _tool.Shape;
        }

        private void OnDisable()
        {
            // Where the two were before says nothing about how they came to where they are when it goes on.
            _lastTool = null;
        }

        private void OnDestroy()
        {
            _solid?.Dispose();
            Destroy(_mesh);
        }

        private void LateUpdate()
        {
            if (_tool == null || !_tool.isActiveAndEnabled)
            {
                _lastTool = null;
                return;
            }

            Pose pose = GetPose(transform);
            Pose toolPose = GetPose(_tool.transform);
            if (_lastTool != _tool)
            {
                _lastTool = _tool;
                _pose = pose;
                _toolPose = toolPose;
            }
            else if (pose == _pose && toolPose == _toolPose)
            {
                return;
            }

            if (_solid.Grind(_tool.Shape, _pose, pose, _toolPose, toolPose))
            {
                _solid.WriteTo(_mesh);
                Ground?.Invoke();
            }

            _pose = pose;
            _toolPose = toolPose;
        }

        private static Pose GetPose(Transform target)
        {
            target.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            return new Pose(position, rotation);
        }
    }
}
