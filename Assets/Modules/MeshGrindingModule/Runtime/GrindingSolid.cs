using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.MeshGrinding
{
    /// <summary>
    /// A solid made from a mesh, that tools cut into: solid minus tool, for any two meshes. <see cref="Grind"/> takes away
    /// what a moving tool goes through, <see cref="WriteTo"/> makes the mesh of what is left. Both run in Burst jobs on all
    /// cores and return when they are done.
    /// </summary>
    public sealed class GrindingSolid : IDisposable
    {
        public const int MinResolution = 16;
        public const int MaxResolution = 160;

        private const int MaxSteps = 24;

        private const MeshUpdateFlags UpdateFlags =
            MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        private static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        };

        private readonly float3 _scale;
        private readonly float3 _origin;
        private readonly float _cellSize;

        // The box of the source mesh, scaled.
        private readonly float3 _min;
        private readonly float3 _max;

        // Scaled too; the radius is from the pivot to the furthest corner of the box.
        private float3 _pivot;
        private float _radius;

        private MeshTriangles _source;
        private SolidGrid _grid;
        private NativeArray<byte> _changedLayers;
        private NativeArray<CutSum> _cuts;
        private NativeArray<float3> _cellVertices;
        private NativeArray<int> _quadCounts;
        private NativeArray<LayerBounds> _layerBounds;

        /// <param name="scale">World scale of the object the mesh is on.</param>
        /// <param name="resolution">Cells along the longest side of the mesh.</param>
        public GrindingSolid(Mesh mesh, Vector3 scale, int resolution)
        {
            resolution = math.clamp(resolution, MinResolution, MaxResolution);
            _scale = scale;

            float3 a = (float3)mesh.bounds.min * _scale;
            float3 b = (float3)mesh.bounds.max * _scale;
            _min = math.min(a, b);
            _max = math.max(a, b);
            float3 size = _max - _min;
            _cellSize = math.max(math.cmax(size) / resolution, 1e-6f);

            // Not a whole number of cells: the flat sides of a mesh are then never exactly on the nodes of the grid.
            const float margin = 1.618f;
            _origin = _min - margin * _cellSize;
            Pivot = Vector3.zero;
            int3 dimensions = (int3)math.ceil(size / _cellSize + margin) + 2;

            _source = MeshTriangles.Read(mesh, _scale, _origin, 1f / _cellSize, Allocator.Persistent);
            _grid = new SolidGrid(dimensions, Allocator.Persistent);
            _changedLayers = new NativeArray<byte>(dimensions.z, Allocator.Persistent);
            _cuts = new NativeArray<CutSum>(dimensions.z, Allocator.Persistent);
            _cellVertices = new NativeArray<float3>(_grid.NodeCount, Allocator.Persistent);
            _quadCounts = new NativeArray<int>(dimensions.z, Allocator.Persistent);
            _layerBounds = new NativeArray<LayerBounds>(dimensions.z, Allocator.Persistent);

            using var bvh = new TriangleBvh(_source.Positions, Allocator.TempJob);
            JobHandle fill = new FillSolidJob { Mesh = bvh, Dimensions = dimensions, Solid = _grid.Solid }
                .ScheduleParallel(dimensions.z, 1, default);
            new FindCrossingsJob
            {
                Mesh = bvh,
                Dimensions = dimensions,
                Solid = _grid.Solid,
                Crossings = _grid.Crossings,
            }.ScheduleParallel(dimensions.z, 1, fill).Complete();

            int solidNodes = 0;
            foreach (byte node in _grid.Solid)
                solidNodes += node;
            InitialVolume = solidNodes * _cellSize * _cellSize * _cellSize;
        }

        /// <summary>Angle between two parts of a cut, in degrees, up to which the edge between them is shaded smooth.</summary>
        public float SmoothAngle { get; set; } = 20f;

        /// <summary>World size of one repeat of the texture on a cut.</summary>
        public float CutTextureSize { get; set; } = 0.1f;

        /// <summary>World volume of the solid before anything was ground off it.</summary>
        public float InitialVolume { get; }

        /// <summary>What the last <see cref="Grind"/> has cut; only says something if that returned true.</summary>
        public GrindingContact Contact { get; private set; }

        /// <summary>
        /// The point the solid turns around between two poses, in the local space of the source mesh: it goes straight from
        /// one to the other while the rest turns about it. The origin of the mesh by default.
        /// </summary>
        public Vector3 Pivot
        {
            get => _pivot / _scale;
            set
            {
                _pivot = (float3)value * _scale;
                _radius = math.length(math.max(math.abs(_min - _pivot), math.abs(_max - _pivot)));
            }
        }

        internal float CellSize => _cellSize;

        public void Dispose()
        {
            _source.Dispose();
            _grid.Dispose();
            _changedLayers.Dispose();
            _cuts.Dispose();
            _cellVertices.Dispose();
            _quadCounts.Dispose();
            _layerBounds.Dispose();
        }

        /// <summary>Finds the centre of mass of what is left, in the local space of the source mesh.</summary>
        /// <returns>False if nothing is left.</returns>
        public bool TryFindCentre(out Vector3 centre)
        {
            using var result = new NativeReference<float4>(Allocator.TempJob);
            new FindCentreJob
            {
                Dimensions = _grid.Dimensions,
                Solid = _grid.Solid,
                Crossings = _grid.Crossings,
                Result = result,
            }.Run();

            float4 found = result.Value;
            centre = (_origin + found.xyz * _cellSize) / _scale;
            return found.w > 0f;
        }

        /// <summary>
        /// Takes away everything the tool goes through while the solid and the tool move from one pose to another: in steps
        /// of about a cell, so that a fast move does not jump over anything.
        /// </summary>
        /// <returns>False if the tool did not touch the solid and it is as it was.</returns>
        public bool Grind(ToolShape tool, Pose solidFrom, Pose solidTo, Pose toolFrom, Pose toolTo)
        {
            float distance = Travel(solidFrom, solidTo) + TravelOfTool(toolFrom, toolTo, solidTo);
            int steps = math.clamp((int)math.ceil(distance / _cellSize), 1, MaxSteps);

            JobHandle handle = default;
            for (int step = 1; step <= steps; step++)
            {
                float t = (float)step / steps;
                Pose solidPose = Interpolate(solidFrom, solidTo, t);
                Pose toolPose = InterpolateTool(toolFrom, toolTo, t);
                handle = ScheduleStep(tool.Data, solidPose, toolPose, handle);
            }

            handle.Complete();

            bool changed = false;
            CutSum cuts = default;
            for (int i = 0; i < _changedLayers.Length; i++)
            {
                changed |= _changedLayers[i] != 0;
                cuts.Add(_cuts[i]);
                _changedLayers[i] = 0;
                _cuts[i] = default;
            }

            if (changed)
                Contact = ToContact(cuts, solidTo);

            return changed;
        }

        /// <summary>Replaces the contents of the mesh with the surface of the solid, in the local space of the source mesh.</summary>
        public void WriteTo(Mesh mesh)
        {
            int3 dimensions = _grid.Dimensions;
            new PlaceVerticesJob
            {
                Dimensions = dimensions,
                Solid = _grid.Solid,
                Crossings = _grid.Crossings,
                CellVertices = _cellVertices,
                QuadCounts = _quadCounts,
            }.ScheduleParallel(dimensions.z, 1, default).Complete();

            // From here on each layer has the number of its first quad.
            int quads = 0;
            for (int z = 0; z < dimensions.z; z++)
            {
                int count = _quadCounts[z];
                _quadCounts[z] = quads;
                quads += count;
            }

            if (quads == 0)
            {
                mesh.Clear();
                return;
            }

            Mesh.MeshDataArray dataArray = Mesh.AllocateWritableMeshData(1);
            Mesh.MeshData data = dataArray[0];
            data.SetVertexBufferParams(quads * 4, VertexLayout);
            data.SetIndexBufferParams(quads * 6, IndexFormat.UInt32);

            new BuildQuadsJob
            {
                Dimensions = dimensions,
                Solid = _grid.Solid,
                Crossings = _grid.Crossings,
                CellVertices = _cellVertices,
                FirstQuads = _quadCounts,
                Source = _source,
                GridOrigin = _origin,
                CellSize = _cellSize,
                Scale = _scale,
                CosSmoothAngle = math.cos(math.radians(SmoothAngle)),
                CutUvScale = _cellSize / math.max(CutTextureSize, 1e-6f),
                Vertices = data.GetVertexData<SurfaceVertex>(),
                Indices = data.GetIndexData<uint>(),
                Bounds = _layerBounds,
            }.ScheduleParallel(dimensions.z, 1, default).Complete();

            float3 min = float.MaxValue;
            float3 max = float.MinValue;
            foreach (LayerBounds layer in _layerBounds)
            {
                min = math.min(min, layer.Min);
                max = math.max(max, layer.Max);
            }

            var bounds = new Bounds();
            bounds.SetMinMax(min, max);

            data.subMeshCount = 1;
            data.SetSubMesh(
                0,
                new SubMeshDescriptor(0, quads * 6) { bounds = bounds, vertexCount = quads * 4 },
                UpdateFlags);
            Mesh.ApplyAndDisposeWritableMeshData(dataArray, mesh, UpdateFlags);
            mesh.bounds = bounds;
        }

        private JobHandle ScheduleStep(in ToolShape.View tool, Pose solid, Pose toolPose, JobHandle dependency)
        {
            quaternion worldToTool = math.inverse((quaternion)toolPose.rotation);
            var rotation = new float3x3(math.mul(worldToTool, solid.rotation));
            float3 translation = math.rotate(worldToTool, (float3)solid.position - (float3)toolPose.position);
            float3 gridOriginInTool = translation + math.mul(rotation, _origin);

            // The box of the tool, as the grid sees it.
            float3x3 toGrid = math.transpose(rotation);
            float3 centre = math.mul(toGrid, (tool.Bvh.Min + tool.Bvh.Max) * 0.5f - gridOriginInTool) / _cellSize;
            float3 half = (tool.Bvh.Max - tool.Bvh.Min) * 0.5f / _cellSize;
            float3 extents = math.abs(toGrid.c0) * half.x + math.abs(toGrid.c1) * half.y + math.abs(toGrid.c2) * half.z;

            float3 last = _grid.Dimensions - 1;
            float3 boxMin = centre - extents;
            float3 boxMax = centre + extents;
            if (math.any(boxMax < 0f) || math.any(boxMin > last))
                return dependency;

            // With the neighbours: the tool also cuts the edges that only start outside its box.
            var from = (int3)math.clamp(math.floor(boxMin) - 1f, 0f, last);
            var to = (int3)math.clamp(math.ceil(boxMax) + 1f, 0f, last);
            int layers = to.z - from.z + 1;
            float3x3 gridAxesInTool = rotation * _cellSize;

            JobHandle remove = new RemoveSolidJob
            {
                Tool = tool,
                GridOriginInTool = gridOriginInTool,
                GridAxesInTool = gridAxesInTool,
                Dimensions = _grid.Dimensions,
                From = from,
                To = to,
                Solid = _grid.Solid,
                ChangedLayers = _changedLayers,
            }.ScheduleParallel(layers, 1, dependency);

            return new CutCrossingsJob
            {
                Tool = tool,
                GridOriginInTool = gridOriginInTool,
                GridAxesInTool = gridAxesInTool,
                CellSize = _cellSize,
                Dimensions = _grid.Dimensions,
                From = from,
                To = to,
                Solid = _grid.Solid,
                Crossings = _grid.Crossings,
                ChangedLayers = _changedLayers,
                Cuts = _cuts,
            }.ScheduleParallel(layers, 1, remove);
        }

        private GrindingContact ToContact(in CutSum cuts, Pose solid)
        {
            if (cuts.Volume <= 0f)
                return new GrindingContact { Point = solid.position, Normal = Vector3.down };

            float3 point = cuts.Points / cuts.Volume;

            // On average the points of a disc are at 1 / sqrt(2) of its radius from the middle.
            float spread = math.max(0f, cuts.SquaredLengths / cuts.Volume - math.lengthsq(point));
            return new GrindingContact
            {
                Point = solid.position + solid.rotation * (Vector3)(_origin + point * _cellSize),
                Normal = solid.rotation * (Vector3)math.normalizesafe(cuts.Normals, math.down()),
                Radius = math.sqrt(2f * spread) * _cellSize,
                Volume = cuts.Volume * _cellSize * _cellSize * _cellSize,
            };
        }

        /// <summary>The longest way any point of the solid goes.</summary>
        internal float Travel(Pose from, Pose to)
        {
            return Vector3.Distance(GetPivot(from), GetPivot(to)) + Angle(from.rotation, to.rotation) * _radius;
        }

        /// <summary>The solid on its way from one pose to another, turning around its <see cref="Pivot"/>.</summary>
        internal Pose Interpolate(Pose from, Pose to, float t)
        {
            // Without the rounding of the pivot: whoever moves the solid compares the poses.
            if (t >= 1f)
                return to;

            Quaternion rotation = Quaternion.Slerp(from.rotation, to.rotation, t);
            Vector3 pivot = Vector3.Lerp(GetPivot(from), GetPivot(to), t);
            return new Pose(pivot - rotation * (Vector3)_pivot, rotation);
        }

        private Vector3 GetPivot(Pose pose)
        {
            return pose.position + pose.rotation * (Vector3)_pivot;
        }

        /// <summary>The longest way any point of the solid goes, seen from the tool.</summary>
        private float TravelOfTool(Pose from, Pose to, Pose solid)
        {
            float reach = Vector3.Distance(to.position, GetPivot(solid)) + _radius;
            return Vector3.Distance(from.position, to.position) + Angle(from.rotation, to.rotation) * reach;
        }

        /// <summary>In radians. Quaternion.Angle gives zero for the small turns of a single frame.</summary>
        private static float Angle(quaternion from, quaternion to)
        {
            float sine = math.length(math.mul(math.conjugate(from), to).value.xyz);
            return 2f * math.asin(math.min(sine, 1f));
        }

        internal static Pose InterpolateTool(Pose from, Pose to, float t)
        {
            return new Pose(
                Vector3.Lerp(from.position, to.position, t),
                Quaternion.Slerp(from.rotation, to.rotation, t));
        }
    }
}
