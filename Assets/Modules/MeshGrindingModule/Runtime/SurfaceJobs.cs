using System.Runtime.InteropServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Game.MeshGrinding
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct SurfaceVertex
    {
        public float3 Position;
        public float3 Normal;
        public float2 Uv;
    }

    internal struct LayerBounds
    {
        public float3 Min;
        public float3 Max;
    }

    /// <summary>The twelve edges of a cell: four along each axis.</summary>
    internal static class CellEdges
    {
        public const int Count = 12;

        /// <param name="corner">The lower end of the edge, from the lowest corner of the cell.</param>
        public static void Get(int edge, out int axis, out int3 corner)
        {
            axis = edge / 4;
            corner = default;
            corner[(axis + 1) % 3] = edge & 1;
            corner[(axis + 2) % 3] = (edge >> 1) & 1;
        }
    }

    /// <summary>
    /// Puts one vertex in every cell the surface goes through, where the planes of its crossings meet (dual contouring):
    /// on a face it is on the face, on an edge or a corner exactly on it, so the cuts stay sharp. Counts the quads too.
    /// </summary>
    [BurstCompile]
    internal struct PlaceVerticesJob : IJobFor
    {
        // Holds the vertex in the middle of its crossings along the directions their planes say nothing about.
        private const float PullToMiddle = 0.002f;

        // How far out of its cell a vertex may go, in cells: held strictly inside, it would miss an edge that passes just by.
        private const float Overreach = 0.5f;

        public int3 Dimensions;
        [ReadOnly] public NativeArray<byte> Solid;
        [ReadOnly] public NativeArray<SurfaceCrossing> Crossings;

        /// <summary>By the lowest node of the cell; not set where the surface does not go through it.</summary>
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<float3> CellVertices;
        [WriteOnly] public NativeArray<int> QuadCounts;

        public void Execute(int z)
        {
            int3 strides = SolidGrid.Strides(Dimensions);
            int quads = 0;

            int node = z * strides.z;
            for (int y = 0; y < Dimensions.y; y++)
            for (int x = 0; x < Dimensions.x; x++, node++)
            {
                byte solid = Solid[node];
                bool3 hasNext = new int3(x, y, z) + 1 < Dimensions;
                if (hasNext.x && Solid[node + strides.x] != solid) quads++;
                if (hasNext.y && Solid[node + strides.y] != solid) quads++;
                if (hasNext.z && Solid[node + strides.z] != solid) quads++;

                if (!math.all(hasNext))
                    continue;

                int sum = solid + Solid[node + strides.x]
                          + Solid[node + strides.y] + Solid[node + strides.x + strides.y]
                          + Solid[node + strides.z] + Solid[node + strides.x + strides.z]
                          + Solid[node + strides.y + strides.z] + Solid[node + strides.x + strides.y + strides.z];
                if (sum != 0 && sum != 8)
                    CellVertices[node] = new float3(x, y, z) + FindVertex(node, strides);
            }

            QuadCounts[z] = quads;
        }

        private float3 FindVertex(int cell, int3 strides)
        {
            var points = new FixedList512Bytes<float3x2>();
            float3 middle = default;
            for (int edge = 0; edge < CellEdges.Count; edge++)
            {
                CellEdges.Get(edge, out int axis, out int3 corner);
                int node = cell + math.dot(corner, strides);
                if (Solid[node] == Solid[node + strides[axis]])
                    continue;

                SurfaceCrossing crossing = Crossings[node * 3 + axis];
                float3 point = corner;
                point[axis] = crossing.Position;
                points.Add(new float3x2(point, crossing.Normal));
                middle += point;
            }

            middle /= points.Length;

            // The point with the least squared distance to all the planes.
            float3x3 a = float3x3.Scale(PullToMiddle);
            float3 b = default;
            for (int i = 0; i < points.Length; i++)
            {
                float3 normal = points[i].c1;
                a += new float3x3(normal * normal.x, normal * normal.y, normal * normal.z);
                b += normal * math.dot(normal, points[i].c0 - middle);
            }

            return math.clamp(middle + math.mul(math.inverse(a), b), -Overreach, 1f + Overreach);
        }
    }

    /// <summary>Builds the quads of the mesh: one around every crossing, between the vertices of the four cells there.</summary>
    [BurstCompile]
    internal struct BuildQuadsJob : IJobFor
    {
        public int3 Dimensions;
        [ReadOnly] public NativeArray<byte> Solid;
        [ReadOnly] public NativeArray<SurfaceCrossing> Crossings;
        [ReadOnly] public NativeArray<float3> CellVertices;
        [ReadOnly] public NativeArray<int> FirstQuads;

        /// <summary>In cells, like everything in the grid.</summary>
        public MeshTriangles Source;

        public float3 GridOrigin;
        public float CellSize;
        public float3 Scale;
        public float CosSmoothAngle;
        public float CutUvScale;

        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<SurfaceVertex> Vertices;

        // The two buffers of one mesh share a safety handle, so the job system takes them for the same array.
        [WriteOnly, NativeDisableParallelForRestriction, NativeDisableContainerSafetyRestriction]
        public NativeArray<uint> Indices;

        [WriteOnly] public NativeArray<LayerBounds> Bounds;

        public void Execute(int z)
        {
            int3 strides = SolidGrid.Strides(Dimensions);
            int quad = FirstQuads[z];
            var bounds = new LayerBounds { Min = float.MaxValue, Max = float.MinValue };

            int node = z * strides.z;
            for (int y = 0; y < Dimensions.y; y++)
            for (int x = 0; x < Dimensions.x; x++, node++)
            {
                byte solid = Solid[node];
                bool3 hasNext = new int3(x, y, z) + 1 < Dimensions;
                for (int axis = 0; axis < 3; axis++)
                {
                    if (hasNext[axis] && Solid[node + strides[axis]] != solid)
                        Build(quad++, node, axis, solid != 0, strides, ref bounds);
                }
            }

            Bounds[z] = bounds;
        }

        private void Build(int quad, int node, int axis, bool isLowerSolid, int3 strides, ref LayerBounds bounds)
        {
            SurfaceCrossing crossing = Crossings[node * 3 + axis];
            float3 normal = crossing.Normal;

            // The four cells around the edge, counter-clockwise about the way the surface faces.
            int strideU = strides[(axis + 1) % 3];
            int strideV = strides[(axis + 2) % 3];
            int4 cells = isLowerSolid
                ? new int4(node, node - strideU, node - strideU - strideV, node - strideV)
                : new int4(node, node - strideV, node - strideU - strideV, node - strideU);

            var corners = new float3x4(
                CellVertices[cells.x], CellVertices[cells.y], CellVertices[cells.z], CellVertices[cells.w]);

            // Split along the crease, if one goes through the quad: the halves then face the way the surface does.
            float splitAt0 = math.min(
                Facing(corners.c0, corners.c1, corners.c2, normal), Facing(corners.c0, corners.c2, corners.c3, normal));
            float splitAt1 = math.min(
                Facing(corners.c1, corners.c2, corners.c3, normal), Facing(corners.c1, corners.c3, corners.c0, normal));
            uint shift = splitAt1 > splitAt0 ? 1u : 0u;

            for (int i = 0; i < 4; i++)
            {
                float3 position = (GridOrigin + corners[i] * CellSize) / Scale;
                bounds.Min = math.min(bounds.Min, position);
                bounds.Max = math.max(bounds.Max, position);

                var vertex = new SurfaceVertex { Position = position };
                if (crossing.Triangle >= 0)
                    ReadSource(crossing.Triangle, corners[i], normal, ref vertex);
                else
                    ShadeCut(cells[i], corners[i], normal, strides, ref vertex);
                Vertices[quad * 4 + i] = vertex;
            }

            // A mirrored object turns the triangles inside out; they are stored turned the other way.
            bool isMirrored = Scale.x * Scale.y * Scale.z < 0f;
            uint first = (uint)quad * 4;
            uint second = isMirrored ? 2u : 1u;
            uint third = isMirrored ? 1u : 2u;
            int index = quad * 6;
            Indices[index] = first + shift;
            Indices[index + 1] = first + (shift + second) % 4;
            Indices[index + 2] = first + (shift + third) % 4;
            Indices[index + 3] = first + shift;
            Indices[index + 4] = first + (shift + second + 1) % 4;
            Indices[index + 5] = first + (shift + third + 1) % 4;
        }

        private static float Facing(float3 a, float3 b, float3 c, float3 normal)
        {
            return math.dot(math.normalizesafe(math.cross(b - a, c - a), normal), normal);
        }

        /// <summary>What is left of the source surface keeps its normals and UVs.</summary>
        private void ReadSource(int triangle, float3 position, float3 faceNormal, ref SurfaceVertex vertex)
        {
            int corner = triangle * 3;
            float3 a = Source.Positions[corner];
            float3 ab = Source.Positions[corner + 1] - a;
            float3 ac = Source.Positions[corner + 2] - a;
            float3 cross = math.cross(ab, ac);
            float3 offset = position - a;
            float area = math.max(math.lengthsq(cross), 1e-30f);

            float3 weights;
            weights.y = math.dot(math.cross(offset, ac), cross) / area;
            weights.z = math.dot(math.cross(ab, offset), cross) / area;
            weights.x = 1f - weights.y - weights.z;
            weights = math.saturate(weights);
            weights /= math.max(math.csum(weights), 1e-6f);

            float3 normal = Source.Normals[corner] * weights.x
                            + Source.Normals[corner + 1] * weights.y
                            + Source.Normals[corner + 2] * weights.z;
            vertex.Normal = math.normalizesafe(normal, ToLocalNormal(faceNormal));
            vertex.Uv = Source.Uvs[corner] * weights.x
                        + Source.Uvs[corner + 1] * weights.y
                        + Source.Uvs[corner + 2] * weights.z;
        }

        /// <summary>
        /// A cut is shaded smooth where it bends gently and sharp at its edges; its UVs are projected from the side it faces.
        /// </summary>
        private void ShadeCut(int cell, float3 position, float3 faceNormal, int3 strides, ref SurfaceVertex vertex)
        {
            float3 sum = default;
            for (int edge = 0; edge < CellEdges.Count; edge++)
            {
                CellEdges.Get(edge, out int axis, out int3 corner);
                int node = cell + math.dot(corner, strides);
                if (Solid[node] == Solid[node + strides[axis]])
                    continue;

                SurfaceCrossing crossing = Crossings[node * 3 + axis];
                if (crossing.Triangle >= 0)
                    continue;

                float3 normal = crossing.Normal;
                if (math.dot(normal, faceNormal) >= CosSmoothAngle)
                    sum += normal;
            }

            vertex.Normal = ToLocalNormal(math.normalizesafe(sum, faceNormal));

            float3 facing = math.abs(faceNormal);
            float3 uv = position * CutUvScale;
            vertex.Uv = facing.x >= facing.y && facing.x >= facing.z ? uv.zy : facing.y >= facing.z ? uv.xz : uv.xy;
        }

        private float3 ToLocalNormal(float3 normal)
        {
            return math.normalize(normal * Scale);
        }
    }
}
