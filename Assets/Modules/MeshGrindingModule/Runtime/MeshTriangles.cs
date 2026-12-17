using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.MeshGrinding
{
    /// <summary>The triangles of a mesh as plain arrays the jobs can read: three entries per triangle in each.</summary>
    internal struct MeshTriangles : IDisposable
    {
        /// <summary>Corner positions, in the space the mesh was read into.</summary>
        [ReadOnly] public NativeArray<float3> Positions;

        /// <summary>Corner normals as the mesh has them, in its own local space. Zero where it has none.</summary>
        [ReadOnly] public NativeArray<float3> Normals;

        /// <summary>First UV channel. Zero where the mesh has none.</summary>
        [ReadOnly] public NativeArray<float2> Uvs;

        public int Count => Positions.Length / 3;

        /// <summary>Reads every triangle submesh; positions become <c>(position * scale - origin) * unit</c>.</summary>
        public static MeshTriangles Read(Mesh mesh, float3 scale, float3 origin, float unit, Allocator allocator)
        {
            if (!mesh.isReadable)
                throw new InvalidOperationException(
                    $"Mesh '{mesh.name}' cannot be read: enable Read/Write in its import settings.");

            using Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData data = dataArray[0];

            int vertexCount = data.vertexCount;
            using var vertices = new NativeArray<Vector3>(vertexCount, Allocator.Temp);
            using var normals = new NativeArray<Vector3>(vertexCount, Allocator.Temp);
            using var uvs = new NativeArray<Vector2>(vertexCount, Allocator.Temp);
            data.GetVertices(vertices);
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal))
                data.GetNormals(normals);
            if (mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0))
                data.GetUVs(0, uvs);

            int indexCount = 0;
            for (int i = 0; i < data.subMeshCount; i++)
            {
                if (data.GetSubMesh(i).topology == MeshTopology.Triangles)
                    indexCount += data.GetSubMesh(i).indexCount;
            }

            if (indexCount == 0)
                throw new InvalidOperationException($"Mesh '{mesh.name}' has no triangles.");

            var result = new MeshTriangles
            {
                Positions = new NativeArray<float3>(indexCount, allocator, NativeArrayOptions.UninitializedMemory),
                Normals = new NativeArray<float3>(indexCount, allocator, NativeArrayOptions.UninitializedMemory),
                Uvs = new NativeArray<float2>(indexCount, allocator, NativeArrayOptions.UninitializedMemory),
            };

            int corner = 0;
            for (int i = 0; i < data.subMeshCount; i++)
            {
                UnityEngine.Rendering.SubMeshDescriptor subMesh = data.GetSubMesh(i);
                if (subMesh.topology != MeshTopology.Triangles)
                    continue;

                using var indices = new NativeArray<int>(subMesh.indexCount, Allocator.Temp);
                data.GetIndices(indices, i);
                foreach (int index in indices)
                {
                    result.Positions[corner] = ((float3)vertices[index] * scale - origin) * unit;
                    result.Normals[corner] = normals[index];
                    result.Uvs[corner] = uvs[index];
                    corner++;
                }
            }

            return result;
        }

        public void Dispose()
        {
            Positions.Dispose();
            Normals.Dispose();
            Uvs.Dispose();
        }
    }
}
