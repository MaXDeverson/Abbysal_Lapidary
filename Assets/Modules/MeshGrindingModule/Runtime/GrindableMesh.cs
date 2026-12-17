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
    /// The tool resists: an object that is pushed into it faster than it can be ground is put back to where it has got to.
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

        [Header("Resistance")]
        [Tooltip("Seconds it takes the tool to grind the whole object away, however hard it is pushed: the hardness of the " +
                 "material. A wide face sinks in slower than a corner. 0 for no resistance at all.")]
        [SerializeField, Min(0f)] private float _grindTime = 16f;

        [Tooltip("How fast the object goes through the tool at most, in world units per second, even with a thin corner.")]
        [SerializeField, Min(0.0001f)] private float _maxGrindSpeed = 0.02f;

        private readonly GrindingResistance _resistance = new GrindingResistance();

        private GrindingSolid _solid;
        private Mesh _mesh;
        private Pose _pose;
        private Pose _toolPose;
        private GrindingTool _lastTool;

        /// <summary>The tool has just taken something away and the mesh has a new shape.</summary>
        public event Action Ground;

        /// <summary>What the tool has cut in this frame; read it when <see cref="Ground"/> is raised.</summary>
        public GrindingContact Contact { get; private set; }

        /// <summary>What grinds the object; null for nothing.</summary>
        public GrindingTool Tool
        {
            get => _tool;
            set => _tool = value;
        }

        /// <summary>
        /// The point, in local space, the object is turned around by whoever moves it: it stays there when the tool holds
        /// the object back half way through a turn. Can be set once the object is awake.
        /// </summary>
        public Vector3 Pivot
        {
            get => _solid.Pivot;
            set => _solid.Pivot = value;
        }

        /// <summary>Finds the centre of mass of what is left of the object, in local space.</summary>
        /// <returns>False if it is all ground away.</returns>
        public bool TryFindCentre(out Vector3 centre)
        {
            return _solid.TryFindCentre(out centre);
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
            _resistance.Reset();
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
            else if (pose.Equals(_pose) && toolPose.Equals(_toolPose))
            {
                _resistance.Rest(Time.deltaTime);
                return;
            }

            if (Grind(ref pose, toolPose, out GrindingContact contact))
            {
                Contact = contact;
                _solid.WriteTo(_mesh);
                Ground?.Invoke();
            }

            _pose = pose;
            _toolPose = toolPose;
        }

        /// <param name="pose">Where the object wants to be; comes back as where the tool lets it.</param>
        private bool Grind(ref Pose pose, Pose toolPose, out GrindingContact contact)
        {
            if (_grindTime <= 0f)
            {
                bool isGround = _solid.Grind(_tool.Shape, _pose, pose, _toolPose, toolPose);
                contact = _solid.Contact;
                return isGround;
            }

            _resistance.MaxSpeed = _maxGrindSpeed;
            _resistance.VolumePerSecond = _solid.InitialVolume / _grindTime;

            Pose wanted = pose;
            bool changed = _resistance.Grind(
                _solid, _tool.Shape, _pose, ref pose, _toolPose, toolPose, Time.deltaTime, out contact);
            if (!pose.Equals(wanted))
                transform.SetPositionAndRotation(pose.position, pose.rotation);
            return changed;
        }

        private static Pose GetPose(Transform target)
        {
            target.GetPositionAndRotation(out Vector3 position, out Quaternion rotation);
            return new Pose(position, rotation);
        }
    }
}
