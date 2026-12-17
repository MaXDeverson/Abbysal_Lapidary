using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Game.GemRendering
{
    /// <summary>Finds the centre of mass of a closed mesh and how far from it the surface goes.</summary>
    [BurstCompile]
    internal struct MeshExtentJob : IJob
    {
        [ReadOnly] public Mesh.MeshData Mesh;
        public float3 Scale;

        /// <summary>The centre (xyz) and the distance to the furthest vertex (w), both with the scale applied.</summary>
        [WriteOnly] public NativeReference<float4> Result;

        public void Execute()
        {
            var vertices = new NativeArray<Vector3>(Mesh.vertexCount, Allocator.Temp);
            Mesh.GetVertices(vertices);

            float3 min = float.MaxValue;
            float3 max = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                min = math.min(min, vertices[i]);
                max = math.max(max, vertices[i]);
            }

            // From the middle of the box: the volumes are then of the same order and do not cancel each other out.
            float3 middle = (min + max) * 0.5f;
            float volume = 0f;
            float3 moment = default;
            for (int i = 0; i < Mesh.subMeshCount; i++)
            {
                if (Mesh.GetSubMesh(i).topology != MeshTopology.Triangles)
                    continue;

                var indices = new NativeArray<int>(Mesh.GetSubMesh(i).indexCount, Allocator.Temp);
                Mesh.GetIndices(indices, i);
                for (int j = 0; j < indices.Length; j += 3)
                {
                    float3 a = (float3)vertices[indices[j]] - middle;
                    float3 b = (float3)vertices[indices[j + 1]] - middle;
                    float3 c = (float3)vertices[indices[j + 2]] - middle;
                    float part = math.dot(a, math.cross(b, c));
                    volume += part;
                    moment += (a + b + c) * (part * 0.25f);
                }
            }

            float3 size = max - min;
            float3 centre = middle;
            if (math.abs(volume) > 1e-4f * size.x * size.y * size.z)
                centre = math.clamp(middle + moment / volume, min, max);

            float radiusSquared = 0f;
            for (int i = 0; i < vertices.Length; i++)
                radiusSquared = math.max(radiusSquared, math.lengthsq(((float3)vertices[i] - centre) * Scale));

            Result.Value = new float4(centre * Scale, math.sqrt(radiusSquared));
        }
    }
}
