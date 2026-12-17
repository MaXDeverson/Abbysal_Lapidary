using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Game.MeshGrinding
{
    /// <summary>
    /// Finds the centre of mass of what is in the grid. Each coordinate comes from the lines of nodes along its own axis,
    /// measured from crossing to crossing: along the others a face would only be known to the nearest node.
    /// </summary>
    [BurstCompile]
    internal struct FindCentreJob : IJob
    {
        public int3 Dimensions;
        [ReadOnly] public NativeArray<byte> Solid;
        [ReadOnly] public NativeArray<SurfaceCrossing> Crossings;

        /// <summary>The centre (xyz), in cells, and 1 (w); all zero if nothing is left.</summary>
        [WriteOnly] public NativeReference<float4> Result;

        public void Execute()
        {
            int3 strides = SolidGrid.Strides(Dimensions);
            double3 volume = default;
            double3 moment = default;

            int node = 0;
            for (int z = 0; z < Dimensions.z; z++)
            for (int y = 0; y < Dimensions.y; y++)
            for (int x = 0; x < Dimensions.x; x++, node++)
            {
                var position = new int3(x, y, z);
                for (int axis = 0; axis < 3; axis++)
                {
                    if (position[axis] + 1 >= Dimensions[axis] || Solid[node] == Solid[node + strides[axis]])
                        continue;

                    // Every line starts and ends outside the solid: all up to a way out, less all up to a way in.
                    double crossing = position[axis] + Crossings[node * 3 + axis].Position;
                    double length = Solid[node] != 0 ? crossing : -crossing;
                    volume[axis] += length;
                    moment[axis] += length * crossing * 0.5;
                }
            }

            Result.Value = math.all(volume > 0d) ? new float4((float3)(moment / volume), 1f) : default;
        }
    }
}
