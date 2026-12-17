using System;
using Unity.Collections;
using Unity.Mathematics;

namespace Game.MeshGrinding
{
    /// <summary>Where the surface of the solid crosses the line between two neighbouring nodes of the grid.</summary>
    internal struct SurfaceCrossing
    {
        public const int CutTriangle = -1;

        /// <summary>From the lower node (0) to the upper one (1); negative while nothing crosses it.</summary>
        public float Position;

        /// <summary>The triangle of the source mesh the surface is from, or <see cref="CutTriangle"/> if a tool made it.</summary>
        public int Triangle;

        private short _normalX;
        private short _normalY;

        public static SurfaceCrossing None => new SurfaceCrossing { Position = -1f, Triangle = CutTriangle };

        public bool Exists => Position >= 0f;

        /// <summary>Out of the solid. Kept in four bytes, octahedron-mapped.</summary>
        public float3 Normal
        {
            get
            {
                float2 f = new float2(_normalX, _normalY) / short.MaxValue;
                var n = new float3(f, 1f - math.abs(f.x) - math.abs(f.y));
                float2 fold = math.saturate(-n.z);
                n.xy += math.select(fold, -fold, n.xy >= 0f);
                return math.normalize(n);
            }
            set
            {
                float3 n = value / math.csum(math.abs(value));
                if (n.z < 0f)
                    n.xy = (1f - math.abs(n.yx)) * math.select(new float2(-1f), new float2(1f), n.xy >= 0f);

                float2 packed = math.round(math.clamp(n.xy, -1f, 1f) * short.MaxValue);
                _normalX = (short)packed.x;
                _normalY = (short)packed.y;
            }
        }
    }

    /// <summary>
    /// The solid being ground: which nodes of a regular grid are in it and, between every two neighbours on different
    /// sides, where exactly its surface is and which way it faces. Coordinates are in cells: node (x, y, z) is at (x, y, z).
    /// </summary>
    internal struct SolidGrid : IDisposable
    {
        public int3 Dimensions;

        /// <summary>1 for a node in the solid.</summary>
        public NativeArray<byte> Solid;

        /// <summary>Three for every node: towards the next one along X, Y and Z.</summary>
        public NativeArray<SurfaceCrossing> Crossings;

        public SolidGrid(int3 dimensions, Allocator allocator)
        {
            int count = dimensions.x * dimensions.y * dimensions.z;
            Dimensions = dimensions;
            Solid = new NativeArray<byte>(count, allocator);
            Crossings = new NativeArray<SurfaceCrossing>(count * 3, allocator, NativeArrayOptions.UninitializedMemory);
        }

        public int NodeCount => Solid.Length;

        /// <summary>How far apart in the arrays the neighbours along each axis are.</summary>
        public static int3 Strides(int3 dimensions)
        {
            return new int3(1, dimensions.x, dimensions.x * dimensions.y);
        }

        public void Dispose()
        {
            Solid.Dispose();
            Crossings.Dispose();
        }
    }
}
