using Game.MeshGrinding;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.GemRendering
{
    /// <summary>
    /// Shows the inner walls of this object to the Game/Gem shader of its material, so that light bounces inside the stone
    /// the way its own shape makes it. Follows a <see cref="GrindableMesh"/> on the same object as it is ground.
    /// </summary>
    /// <remarks>
    /// The walls are drawn into a small cube map from the centre of the stone: their normals and distances. It is drawn
    /// again only when the shape changes. A wall that another one hides from the centre is not seen: the stone may be
    /// rough, but not hollow. Read/Write of the mesh is only needed to find the centre of a lopsided stone exactly.
    /// </remarks>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GemInterior : MonoBehaviour
    {
        private const string PassName = "GemInterior";
        private const int FaceCount = 6;

        private static readonly int InteriorId = Shader.PropertyToID("_GemInterior");
        private static readonly int CentreId = Shader.PropertyToID("_GemInteriorCentre");
        private static readonly int FaceId = Shader.PropertyToID("_GemInteriorFace");

        [Tooltip("Pixels along a side of the cube map. More makes the edges of the inner facets cleaner.")]
        [SerializeField, Range(32, 512)] private int _resolution = 256;

        private MeshFilter _meshFilter;
        private MeshRenderer _renderer;
        private GrindableMesh _grindable;
        private RenderTexture _interior;
        private CommandBuffer _commands;
        private MaterialPropertyBlock _properties;

        private Mesh _drawnMesh;
        private Vector3 _drawnScale;
        private int _drawnMaterial;
        private bool _isDirty;

        /// <summary>Draws the walls again in this frame: call it after changing the mesh from code.</summary>
        public void Refresh()
        {
            _isDirty = true;
        }

        private void OnEnable()
        {
            _meshFilter = GetComponent<MeshFilter>();
            _renderer = GetComponent<MeshRenderer>();
            _commands = new CommandBuffer { name = PassName };
            _properties = new MaterialPropertyBlock();

            if (TryGetComponent(out _grindable))
                _grindable.Ground += Refresh;

            Draw();
        }

        private void OnDisable()
        {
            if (_grindable != null)
                _grindable.Ground -= Refresh;

            _commands.Release();
            _renderer.SetPropertyBlock(null);
            ReleaseInterior();
        }

        private void OnValidate()
        {
            _isDirty = true;
        }

        private void LateUpdate()
        {
            bool isStale = _isDirty
                           || _drawnMesh != _meshFilter.sharedMesh
                           || _drawnScale != transform.lossyScale
                           || _drawnMaterial != GetMaterialState()
                           || (_interior != null && !_interior.IsCreated());
            if (isStale)
                Draw();
        }

        private void Draw()
        {
            _isDirty = false;
            _drawnMesh = _meshFilter.sharedMesh;
            _drawnScale = transform.lossyScale;
            _drawnMaterial = GetMaterialState();

            Material material = _renderer.sharedMaterial;
            int pass = material != null ? material.FindPass(PassName) : -1;
            if (pass < 0 || _drawnMesh == null || _drawnMesh.vertexCount == 0)
            {
                _renderer.SetPropertyBlock(null);
                return;
            }

            CreateInterior();

            Vector4 centre = FindCentre(_drawnMesh, _drawnScale);
            _properties.Clear();
            _properties.SetVector(CentreId, centre);

            Matrix4x4 matrix = transform.localToWorldMatrix;
            _commands.Clear();
#if UNITY_EDITOR
            // A shader still being compiled would be drawn as a placeholder, and that is what would stay in the texture.
            UnityEditor.ShaderUtil.SetAsyncCompilation(_commands, false);
#endif
            for (int face = 0; face < FaceCount; face++)
            {
                _commands.SetRenderTarget(_interior, 0, (CubemapFace)face);
                _commands.ClearRenderTarget(true, true, Color.clear);
                _commands.SetGlobalInteger(FaceId, face);
                for (int i = 0; i < _drawnMesh.subMeshCount; i++)
                    _commands.DrawMesh(_drawnMesh, matrix, material, i, pass, _properties);
            }
            _commands.GenerateMips(_interior);

#if UNITY_EDITOR
            UnityEditor.ShaderUtil.RestoreAsyncCompilation(_commands);
#endif
            Graphics.ExecuteCommandBuffer(_commands);

            _properties.SetTexture(InteriorId, _interior);
            _renderer.SetPropertyBlock(_properties);
        }

        private void CreateInterior()
        {
            if (_interior != null && _interior.width == _resolution)
            {
                _interior.Create();
                return;
            }

            ReleaseInterior();
            _interior = new RenderTexture(_resolution, _resolution, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = PassName,
                dimension = TextureDimension.Cube,
                filterMode = FilterMode.Trilinear,
                useMipMap = true,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _interior.Create();
        }

        private void ReleaseInterior()
        {
            if (_interior == null)
                return;

            _interior.Release();
            if (Application.isPlaying)
                Destroy(_interior);
            else
                DestroyImmediate(_interior);
            _interior = null;
        }

        /// <summary>The size and the strength of the inner facets are in the walls too: in the editor they are followed.</summary>
        private int GetMaterialState()
        {
            Material material = _renderer.sharedMaterial;
            if (material == null)
                return 0;

#if UNITY_EDITOR
            return material.ComputeCRC();
#else
            return material.GetInstanceID();
#endif
        }

        private static Vector4 FindCentre(Mesh mesh, Vector3 scale)
        {
            float3 size = math.abs(scale);
            if (!mesh.isReadable)
            {
                float3 extents = (float3)mesh.bounds.extents * size;
                return new float4((float3)mesh.bounds.center * size, math.length(extents));
            }

            using Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(mesh);
            using var result = new NativeReference<float4>(Allocator.TempJob);
            new MeshExtentJob { Mesh = data[0], Scale = size, Result = result }.Run();
            return result.Value;
        }
    }
}
