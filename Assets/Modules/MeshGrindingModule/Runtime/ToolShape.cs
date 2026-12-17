using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>
    /// The exact shape of a grinding tool, taken from its mesh: what of the ground solid is inside it, and where its
    /// surface cuts. In world units, not turned or moved: the tool may do both at any time.
    /// </summary>
    public sealed class ToolShape : IDisposable
    {
        private const int DistanceCells = 40;

        private MeshTriangles _triangles;
        private View _view;

        /// <param name="scale">World scale of the tool; changing it later takes a new shape.</param>
        public ToolShape(Mesh mesh, Vector3 scale)
        {
            _triangles = MeshTriangles.Read(mesh, scale, float3.zero, 1f, Allocator.Persistent);
            var bvh = new TriangleBvh(_triangles.Positions, Allocator.Persistent);

            float3 size = bvh.Max - bvh.Min;
            float cell = math.max(math.cmax(size) / DistanceCells, 1e-6f);
            int3 dimensions = (int3)math.ceil(size / cell) + 1;

            _view = new View
            {
                Bvh = bvh,
                Cell = cell,
                Dimensions = dimensions,
                Distances = new NativeArray<float>(
                    dimensions.x * dimensions.y * dimensions.z,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
            };

            new BakeDistancesJob
            {
                Bvh = bvh,
                Origin = bvh.Min,
                Cell = cell,
                Dimensions = dimensions,
                Distances = _view.Distances,
            }.Schedule(_view.Distances.Length, 64).Complete();
        }

        internal View Data => _view;

        public void Dispose()
        {
            _view.Bvh.Dispose();
            _view.Distances.Dispose();
            _triangles.Dispose();
        }

        /// <summary>What the jobs see of the tool.</summary>
        /// <remarks>
        /// The coarse grid of distances only saves time: a point further from the surface than from the nearest grid
        /// node is on the same side as that node. The points close to the surface are tested against the mesh itself.
        /// </remarks>
        internal struct View
        {
            public TriangleBvh Bvh;
            [ReadOnly] public NativeArray<float> Distances;
            public int3 Dimensions;
            public float Cell;

            public bool Contains(float3 point)
            {
                if (math.any(point < Bvh.Min) || math.any(point > Bvh.Max))
                    return false;

                float distance = NearestNodeDistance(point, out float toNode);
                if (distance > toNode)
                    return false;

                return distance < -toNode || Bvh.Contains(point);
            }

            /// <summary>True only if no part of the tool is within the distance; false may also mean "not sure".</summary>
            public bool IsFurtherThan(float3 point, float distance)
            {
                if (math.distancesq(point, math.clamp(point, Bvh.Min, Bvh.Max)) > distance * distance)
                    return true;

                return NearestNodeDistance(point, out float toNode) - toNode > distance;
            }

            private float NearestNodeDistance(float3 point, out float toNode)
            {
                int3 node = math.clamp((int3)math.round((point - Bvh.Min) / Cell), 0, Dimensions - 1);
                toNode = math.distance(point, Bvh.Min + (float3)node * Cell);
                return Distances[node.x + Dimensions.x * (node.y + Dimensions.y * node.z)];
            }
        }

        [BurstCompile]
        private struct BakeDistancesJob : IJobParallelFor
        {
            public TriangleBvh Bvh;
            public float3 Origin;
            public float Cell;
            public int3 Dimensions;
            [WriteOnly] public NativeArray<float> Distances;

            public void Execute(int index)
            {
                var node = new int3(
                    index % Dimensions.x,
                    index / Dimensions.x % Dimensions.y,
                    index / (Dimensions.x * Dimensions.y));
                Distances[index] = Bvh.SignedDistance(Origin + (float3)node * Cell);
            }
        }
    }
}
