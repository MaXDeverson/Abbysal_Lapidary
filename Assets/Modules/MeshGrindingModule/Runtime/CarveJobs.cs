using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Game.MeshGrinding
{
    // Each Execute of the jobs here takes one layer of the grid (one Z) and writes only to the nodes of that layer, which
    // is what makes the disabled parallel restrictions safe.

    /// <summary>Finds which nodes of the grid are inside the source mesh.</summary>
    [BurstCompile]
    internal struct FillSolidJob : IJobFor
    {
        public TriangleBvh Mesh;
        public int3 Dimensions;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<byte> Solid;

        public void Execute(int z)
        {
            int node = z * Dimensions.x * Dimensions.y;
            for (int y = 0; y < Dimensions.y; y++)
            for (int x = 0; x < Dimensions.x; x++, node++)
                Solid[node] = Mesh.Contains(new float3(x, y, z)) ? (byte)1 : (byte)0;
        }
    }

    /// <summary>Finds where the surface of the source mesh crosses the grid.</summary>
    [BurstCompile]
    internal struct FindCrossingsJob : IJobFor
    {
        public TriangleBvh Mesh;
        public int3 Dimensions;
        [ReadOnly] public NativeArray<byte> Solid;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<SurfaceCrossing> Crossings;

        public void Execute(int z)
        {
            int3 strides = SolidGrid.Strides(Dimensions);
            int node = z * strides.z;
            for (int y = 0; y < Dimensions.y; y++)
            for (int x = 0; x < Dimensions.x; x++, node++)
            {
                var position = new int3(x, y, z);
                for (int axis = 0; axis < 3; axis++)
                    Crossings[node * 3 + axis] = Find(position, node, axis, strides[axis]);
            }
        }

        private SurfaceCrossing Find(int3 position, int node, int axis, int stride)
        {
            if (position[axis] + 1 >= Dimensions[axis] || Solid[node] == Solid[node + stride])
                return SurfaceCrossing.None;

            bool isLowerSolid = Solid[node] != 0;
            float3 start = position;
            float3 direction = default;
            direction[axis] = isLowerSolid ? 1f : -1f;
            if (!isLowerSolid)
                start[axis] += 1f;

            // No hit only where the mesh has a hole: the surface is closed half way then.
            if (!Mesh.Raycast(start, direction, out float t, out int triangle, out float3 normal))
            {
                t = 0.5f;
                normal = direction;
            }

            return new SurfaceCrossing
            {
                Position = isLowerSolid ? t : 1f - t,
                Triangle = triangle,
                Normal = math.dot(normal, direction) < 0f ? -normal : normal,
            };
        }
    }

    /// <summary>Takes the nodes inside the tool out of the solid.</summary>
    [BurstCompile]
    internal struct RemoveSolidJob : IJobFor
    {
        public ToolShape.View Tool;
        public float3 GridOriginInTool;
        public float3x3 GridAxesInTool;

        public int3 Dimensions;
        public int3 From;
        public int3 To;
        [NativeDisableParallelForRestriction] public NativeArray<byte> Solid;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<byte> ChangedLayers;

        public void Execute(int index)
        {
            int z = From.z + index;
            int3 strides = SolidGrid.Strides(Dimensions);
            bool changed = false;

            for (int y = From.y; y <= To.y; y++)
            {
                int row = y * strides.y + z * strides.z;
                for (int x = From.x; x <= To.x; x++)
                {
                    if (Solid[row + x] == 0)
                        continue;

                    if (!Tool.Contains(GridOriginInTool + math.mul(GridAxesInTool, new float3(x, y, z))))
                        continue;

                    Solid[row + x] = 0;
                    changed = true;
                }
            }

            if (changed)
                ChangedLayers[z] = 1;
        }
    }

    /// <summary>Sums over the surface points a tool has moved, weighted with the volume that went with each. In cells.</summary>
    internal struct CutSum
    {
        public float Volume;
        public float3 Points;
        public float3 Normals;
        public float SquaredLengths;

        public void Add(float volume, float3 point, float3 normal)
        {
            Volume += volume;
            Points += point * volume;
            Normals += normal * volume;
            SquaredLengths += math.lengthsq(point) * volume;
        }

        public void Add(in CutSum other)
        {
            Volume += other.Volume;
            Points += other.Points;
            Normals += other.Normals;
            SquaredLengths += other.SquaredLengths;
        }
    }

    /// <summary>Moves the surface of the solid to the surface of the tool wherever the tool cuts in deeper.</summary>
    [BurstCompile]
    internal struct CutCrossingsJob : IJobFor
    {
        // In cells; a tool that stays where it is must not count as a change over and over.
        private const float SmallestCut = 1e-3f;

        public ToolShape.View Tool;
        public float3 GridOriginInTool;
        public float3x3 GridAxesInTool;
        public float CellSize;

        public int3 Dimensions;
        public int3 From;
        public int3 To;
        [ReadOnly] public NativeArray<byte> Solid;
        [NativeDisableParallelForRestriction] public NativeArray<SurfaceCrossing> Crossings;
        [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<byte> ChangedLayers;
        [NativeDisableParallelForRestriction] public NativeArray<CutSum> Cuts;

        public void Execute(int index)
        {
            int z = From.z + index;
            int3 strides = SolidGrid.Strides(Dimensions);
            bool changed = false;
            CutSum cuts = Cuts[z];

            for (int y = From.y; y <= To.y; y++)
            {
                int row = y * strides.y + z * strides.z;
                for (int x = From.x; x <= To.x; x++)
                {
                    var position = new int3(x, y, z);
                    int node = row + x;
                    byte solid = Solid[node];
                    for (int axis = 0; axis < 3; axis++)
                    {
                        if (position[axis] + 1 < Dimensions[axis] && Solid[node + strides[axis]] != solid)
                            changed |= Cut(position, node * 3 + axis, axis, solid != 0, ref cuts);
                    }
                }
            }

            if (!changed)
                return;

            ChangedLayers[z] = 1;
            Cuts[z] = cuts;
        }

        private bool Cut(int3 position, int index, int axis, bool isLowerSolid, ref CutSum cuts)
        {
            SurfaceCrossing crossing = Crossings[index];

            // How much is left of the solid on this edge.
            float left = 1f;

            float3 start = position;
            if (!isLowerSolid)
                start[axis] += 1f;
            float3 startInTool = GridOriginInTool + math.mul(GridAxesInTool, start);
            if (crossing.Exists && Tool.IsFurtherThan(startInTool, CellSize))
                return false;

            float3 directionInTool = isLowerSolid ? GridAxesInTool[axis] : -GridAxesInTool[axis];
            bool isHit = Tool.Bvh.Raycast(startInTool, directionInTool, out float t, out _, out float3 normalInTool);

            if (crossing.Exists)
            {
                left = isLowerSolid ? crossing.Position : 1f - crossing.Position;
                if (!isHit || t > left - SmallestCut)
                    return false;
            }
            else if (!isHit)
            {
                // The far node has just been found inside the tool, so its surface is in between; rounding lost it at
                // the very end.
                t = 1f;
                normalInTool = directionInTool;
            }

            if (math.dot(normalInTool, directionInTool) < 0f)
                normalInTool = -normalInTool;

            crossing.Position = isLowerSolid ? t : 1f - t;
            crossing.Triangle = SurfaceCrossing.CutTriangle;
            crossing.Normal = math.normalize(math.mul(math.transpose(GridAxesInTool), normalInTool));
            Crossings[index] = crossing;

            // The more a face is turned from this axis, the fewer of its points are on it and the longer the cut is along
            // it: a cosine for each, and the three axes together give the volume at any angle.
            float3 normal = crossing.Normal;
            float3 point = position;
            point[axis] += crossing.Position;
            cuts.Add(math.max(0f, left - t) * normal[axis] * normal[axis], point, normal);
            return true;
        }
    }
}
